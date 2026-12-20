namespace DutySetter.Engine.Sequential;

public sealed class QueueExpander
{
    private readonly Dictionary<string, string> next;
    private readonly Dictionary<string, List<DeferredTurn>> deferred;
    public List<TurnEvent> Events { get; } = [];
    public List<Violation> Blocked { get; } = [];
    public QueueExpander(StartPositions positions)
    {
        next = new(positions.QueueNext, StringComparer.Ordinal);
        deferred = positions.QueueDeferred.ToDictionary(p => p.Key, p => p.Value.ToList(), StringComparer.Ordinal);
    }
    public void Cleanup(PatternTrack track, DateOnly date, EvaluationContext ctx)
    {
        var keep = deferred.GetValueOrDefault(track.Id, []);
        foreach (var turn in keep.ToArray())
        {
            var worker = ctx.Settings.Workers.FirstOrDefault(w => w.Id == turn.WorkerId);
            if (track.LeaveTurnPolicy == LeaveTurnPolicy.LoseTurn || !track.QueueWorkerIds.Contains(turn.WorkerId) || worker is null || worker.Archived || worker.EmploymentEnd < date)
            { keep.Remove(turn); Events.Add(new(date, track.Id, turn.WorkerId, TurnEventKind.Removed, "차례 정책·명단·보관·퇴사 변경으로 보류 제거")); }
        }
        deferred[track.Id] = keep;
    }
    public void Day(PatternTrack track, ResolvedDay day, ResolvedTrackDay resolved, List<RosterCell> cells, EvaluationContext ctx)
    {
        if(SharedSeats.Enabled(ctx.Settings)){SharedDay(track,day,resolved,cells,ctx);return;}
        if (track.QueueWorkerIds.Count == 0) return;
        var count = resolved.Demand.Sum(d => d.Required);
        if (count == 0) return;
        var ids = track.QueueWorkerIds;
        var shift = track.QueueShiftTypeId!;
        var pointer = next.GetValueOrDefault(track.Id, ids[0]);
        var start = Math.Max(0, ids.ToList().IndexOf(pointer));
        var keep = deferred.GetValueOrDefault(track.Id, []);
        bool mandatoryLeave = ctx.Settings.Rules.Any(r => r.Enabled && r.Kind == RuleKind.Unavailable && r.Severity == Severity.Required);
        bool returnFirst = mandatoryLeave && track.LeaveTurnPolicy == LeaveTurnPolicy.ReturnFirst;
        var chosen = new HashSet<string>(StringComparer.Ordinal);
        var assigned = 0;
        if (returnFirst)
        {
            foreach (var turn in DeferredTurns.Ordered(keep))
            {
                if (assigned >= count) break;
                var w = ctx.Settings.Workers.First(w => w.Id == turn.WorkerId);
                if (!EngineContext.EligibleForShift(ctx.Settings,w,day.Date,shift) || w.UnavailableDates.Contains(day.Date)) continue;
                var c = new RosterCell(day.Date, w.Id, shift, track.Id, CellState.Shift, CellOrigin.Generated, true);
                if (!EngineContext.CanAdd(cells, c, ctx)) { Blocked.AddRange(new StructuralChecks().Evaluate(new RosterView(cells.Append(c)), ctx)); continue; }
                cells.Add(c); chosen.Add(w.Id); assigned++; keep.Remove(turn);
                Events.Add(new(day.Date, track.Id, w.Id, TurnEventKind.Fulfilled, null));
            }
        }
        for (var scan = 0; scan < ids.Count && assigned < count; scan++)
        {
            int index = (start + scan) % ids.Count; var id = ids[index];
            if (chosen.Contains(id)) continue;
            var worker = ctx.Settings.Workers.First(w => w.Id == id);
            if (!EngineContext.EligibleForShift(ctx.Settings,worker,day.Date,shift)) continue;
            if (mandatoryLeave && worker.UnavailableDates.Contains(day.Date))
            {
                if (returnFirst && !keep.Any(t => t.WorkerId == id))
                { keep.Add(new(id, day.Date, index)); Events.Add(new(day.Date, track.Id, id, TurnEventKind.Deferred, "휴가·불가일")); }
                continue;
            }
            var c = new RosterCell(day.Date, id, shift, track.Id, CellState.Shift, CellOrigin.Generated);
            if (!EngineContext.CanAdd(cells, c, ctx))
            { Blocked.AddRange(new StructuralChecks().Evaluate(new RosterView(cells.Append(c)), ctx)); c = c with { WorkerId = null, State = CellState.Unfilled }; }
            cells.Add(c);
            chosen.Add(id); assigned++; pointer = ids[(index + 1) % ids.Count];
        }
        while (assigned++ < count) cells.Add(new(day.Date, null, shift, track.Id, CellState.Unfilled, CellOrigin.Generated));
        next[track.Id] = pointer; deferred[track.Id] = DeferredTurns.Ordered(keep).ToList();
    }
    private void SharedDay(PatternTrack track,ResolvedDay day,ResolvedTrackDay resolved,List<RosterCell> cells,EvaluationContext ctx)
    {
        var ids=track.QueueWorkerIds;if(ids.Count==0)return;
        var s=ctx.Settings;var date=day.Date;var shift=track.QueueShiftTypeId!;int needed=resolved.Demand.Sum(d=>d.Required);if(needed==0)return;
        var required=s.Rules.Where(r=>r.Enabled&&r.Severity==Severity.Required).Select(RosterEvaluator.CreateRule).ToArray();
        bool leave=required.Any(r=>r.Kind==RuleKind.Unavailable),auto=s.Mode==ScheduleMode.Fairness||s.AdjustmentEnabled;
        string Leader(string id){var other=SharedSeats.Partner(s,date,id);return other is not null&&ids.Contains(other)&&ids.ToList().IndexOf(other)<ids.ToList().IndexOf(id)?other:id;}
        var leaders=ids.Select(Leader).Distinct(StringComparer.Ordinal).ToArray();
        string[] Unit(string leader)=>SharedSeats.Partner(s,date,leader) is { } other?new[]{leader,other}:new[]{leader};
        var pointer=Leader(next.GetValueOrDefault(track.Id,ids[0]));int start=Math.Max(0,Array.IndexOf(leaders,pointer));
        var keep=deferred.GetValueOrDefault(track.Id,[]);var chosen=new HashSet<string>(StringComparer.Ordinal);int assigned=0;
        bool Eligible(string[] unit)=>unit.All(id=>ids.Contains(id)&&s.Workers.FirstOrDefault(w=>w.Id==id) is { } worker&&
            EngineContext.EligibleForShift(s,worker,date,shift));
        bool OnLeave(string id)=>leave&&s.Workers.Any(worker=>worker.Id==id&&worker.UnavailableDates.Contains(date));
        bool Add(string leader,bool fulfillment)
        {
            var unit=Unit(leader);if(!Eligible(unit)||unit.Any(OnLeave))return false;
            var additions=unit.Select(id=>new RosterCell(date,id,shift,track.Id,CellState.Shift,CellOrigin.Generated,fulfillment&&keep.Any(d=>d.WorkerId==id))).ToArray();
            var trial=cells.ToList();foreach(var c in additions){var candidate=new Candidate(date,c.WorkerId!,shift,track.Id);var prefix=new PartialRoster(trial);if(!new StructuralChecks().CanAssign(prefix,candidate,ctx).Allowed||required.Any(r=>!r.CanAssign(prefix,candidate,ctx).Allowed))return false;trial.Add(c);}
            if(required.Where(r=>s.Rules.Any(config=>config.RuleId==r.RuleId&&config.Params is WorkRelationParams {SharedSlot:true})).Any(r=>r.Evaluate(new RosterView(trial),ctx).Any(v=>v.Dates.Contains(date)&&v.WorkerIds.Any(unit.Contains))))return false;
            cells.AddRange(additions);chosen.Add(leader);assigned++;
            foreach(var id in unit){if(keep.RemoveAll(d=>d.WorkerId==id)>0)Events.Add(new(date,track.Id,id,TurnEventKind.Fulfilled,null));}
            return true;
        }
        if(leave&&track.LeaveTurnPolicy==LeaveTurnPolicy.ReturnFirst)
            foreach(var turn in DeferredTurns.Ordered(keep).ToArray()){if(assigned>=needed)break;var leader=Leader(turn.WorkerId);if(!chosen.Contains(leader))Add(leader,true);}
        for(int scan=0;scan<leaders.Length&&assigned<needed;scan++)
        {
            int index=(start+scan)%leaders.Length;var leader=leaders[index];if(chosen.Contains(leader))continue;
            var unit=Unit(leader);
            if(!Eligible(unit))continue;
            if(unit.Any(OnLeave))
            {
                if(track.LeaveTurnPolicy==LeaveTurnPolicy.ReturnFirst)foreach(var id in unit.Where(OnLeave))if(!keep.Any(d=>d.WorkerId==id)){keep.Add(new(id,date,ids.ToList().IndexOf(leader)));Events.Add(new(date,track.Id,id,TurnEventKind.Deferred,"공동 자리 휴가·불가일"));}
                continue;
            }
            bool added=Add(leader,false);if(added||!auto){pointer=leaders[(index+1)%leaders.Length];if(!added){cells.Add(new(date,null,shift,track.Id,CellState.Unfilled,CellOrigin.Generated));chosen.Add(leader);assigned++;}}
        }
        while(assigned++<needed)cells.Add(new(date,null,shift,track.Id,CellState.Unfilled,CellOrigin.Generated));
        next[track.Id]=pointer;deferred[track.Id]=DeferredTurns.Ordered(keep).ToList();
    }
    public StartPositions Finish(StartPositions pattern) => pattern with
    {
        QueueNext = new SortedDictionary<string, string>(next, StringComparer.Ordinal),
        QueueDeferred = new SortedDictionary<string, IReadOnlyList<DeferredTurn>>(deferred.ToDictionary(p => p.Key, p => (IReadOnlyList<DeferredTurn>)DeferredTurns.Ordered(p.Value)), StringComparer.Ordinal)
    };
}
