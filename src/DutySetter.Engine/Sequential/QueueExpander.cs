namespace DutySetter.Engine.Sequential;

internal sealed class QueueExpander(StartPositions positions,IReadOnlyList<RosterCell> dateLocks)
{
    private readonly Dictionary<string,string> next=new(positions.QueueNext,StringComparer.Ordinal);
    private readonly Dictionary<string,List<DeferredTurn>> deferred=positions.QueueDeferred
        .ToDictionary(pair=>pair.Key,pair=>pair.Value.ToList(),StringComparer.Ordinal);
    internal List<TurnEvent> Events { get; }=[];
    internal List<Violation> Blocked { get; }=[];

    internal void Cleanup(PatternTrack track,DateOnly date,EvaluationContext ctx)
    {
        var keep=deferred.GetValueOrDefault(track.Id,[]);
        foreach(var turn in keep.ToArray())
        {
            var worker=ctx.Settings.Workers.FirstOrDefault(w=>w.Id==turn.WorkerId);
            if(track.LeaveTurnPolicy==LeaveTurnPolicy.LoseTurn&&turn.Reason==DeferredReason.Leave||
                !track.QueueWorkerIds.Contains(turn.WorkerId)||worker is null||worker.Archived||worker.EmploymentEnd<date)
            {
                keep.Remove(turn);
                Events.Add(new(date,track.Id,turn.WorkerId,TurnEventKind.Removed,"차례 정책·명단·보관·퇴사 변경으로 보류 제거")
                    {DeferredReason=turn.Reason});
            }
        }
        deferred[track.Id]=keep;
    }

    private void Defer(List<DeferredTurn> keep,PatternTrack track,DateOnly date,string worker,int index,DeferredReason reason)
    {
        if(keep.Any(turn=>turn.WorkerId==worker))return;
        keep.Add(new(worker,date,index){Reason=reason});
        Events.Add(new(date,track.Id,worker,TurnEventKind.Deferred,reason==DeferredReason.Weekday?"근무 불가 요일":"휴가·불가일")
            {DeferredReason=reason});
    }

    internal void Day(PatternTrack track,ResolvedDay day,List<RosterCell> cells,EvaluationContext ctx,FixedDay fixedDay,
        IReadOnlyList<IReadOnlyList<RosterCell>>? recorded=null,
        Func<IReadOnlyList<RosterCell>,IReadOnlyList<string>,IReadOnlyList<RosterCell>?>? substitute=null)
    {
        var ids=track.QueueWorkerIds;
        if(ids.Count==0||fixedDay.OpenSeats==0)return;
        var s=ctx.Settings;
        var date=day.Date;
        var shift=track.QueueShiftTypeId!;
        var units=SharedSeats.Units(s,date,ids);
        var order=ids.Select((id,index)=>(id,index)).ToDictionary(item=>item.id,item=>item.index,StringComparer.Ordinal);
        var workers=s.Workers.Where(worker=>ids.Contains(worker.Id)).ToDictionary(worker=>worker.Id,StringComparer.Ordinal);
        var chosen=fixedDay.Workers.ToHashSet(StringComparer.Ordinal);
        var replacements=fixedDay.ReplacementTargets.ToHashSet(StringComparer.Ordinal);
        var required=s.Rules.Where(r=>r.Enabled&&r.Severity==Severity.Required).Select(RosterEvaluator.CreateRule).ToArray();
        var structural=new StructuralChecks();
        var lockRules=required.Prepend(structural).ToArray();
        var sharedRules=required.Where(rule=>s.Rules.Any(config=>config.RuleId==rule.RuleId&&
            config.Params is WorkRelationParams {SharedSlot:true})).ToArray();
        bool shared=SharedSeats.Enabled(s);
        bool auto=s.Mode==ScheduleMode.Fairness||s.AdjustmentEnabled;
        bool leave=required.Any(r=>r.Kind==RuleKind.Unavailable);
        bool returnFirst=leave&&track.LeaveTurnPolicy==LeaveTurnPolicy.ReturnFirst;
        var pointer=next.GetValueOrDefault(track.Id,ids[0]);
        int start=Math.Max(0,units.ToList().FindIndex(unit=>unit.Contains(pointer)));
        int assigned=0;
        var keep=deferred.GetValueOrDefault(track.Id,[]);
        var remaining=recorded?.ToList();

        bool Eligible(IReadOnlyList<string> unit,bool ignoreWeekday=false)=>unit.All(id=>
            workers.TryGetValue(id,out var worker)&&EngineContext.EligibleForShift(s,worker,date,shift,ignoreWeekday:ignoreWeekday));
        bool OnLeave(string id)=>leave&&workers[id].UnavailableDates.Contains(date);
        bool Reserved(IReadOnlyList<string> unit)=>unit.Any(chosen.Contains)||unit.Any(replacements.Contains);
        static bool Matches(IReadOnlyList<RosterCell> seat,IReadOnlyList<string> unit)=>
            seat.Count==unit.Count&&seat.All(cell=>unit.Contains(cell.WorkerId!));

        bool Assign(IReadOnlyList<string> unit,bool fulfillment)
        {
            var replacement=fixedDay.ReplacementAt(assigned);
            var saved=remaining?.FirstOrDefault(seat=>Matches(seat,unit));
            if(remaining is not null)
            {
                if(saved is not null)remaining.Remove(saved);
                else if(fulfillment&&substitute is not null)
                {
                    foreach(var seat in remaining.OrderByDescending(seat=>seat[0].State==CellState.Unfilled)
                            .ThenBy(seat=>seat.Any(cell=>keep.Any(turn=>turn.WorkerId==cell.WorkerId))).ToArray())
                    {
                        saved=substitute(seat,unit);
                        if(saved is null)continue;
                        remaining.Remove(seat);
                        break;
                    }
                }
                if(saved is null)return false;
            }
            else
            {
                var additions=unit.Select(id=>new RosterCell(date,id,shift,track.Id,CellState.Shift,CellOrigin.Generated)
                    {FixedReplacementFor=replacement}).ToArray();
                var trial=cells.ToList();
                bool allowed=true;
                foreach(var cell in additions)
                {
                    if(DateLockedSeats.Blocks(cell,trial,dateLocks,lockRules,ctx))return false;
                    var prefix=new PartialRoster(trial);
                    var candidate=new Candidate(date,cell.WorkerId!,shift,track.Id);
                    if(!structural.CanAssign(prefix,candidate,ctx).Allowed)
                    {
                        if(!shared||fulfillment)
                            Blocked.AddRange(structural.Evaluate(new RosterView(trial.Append(cell)),ctx));
                        allowed=false;break;
                    }
                    if((shared||fulfillment||replacement is not null)&&required.Any(rule=>!rule.CanAssign(prefix,candidate,ctx).Allowed))
                    {allowed=false;break;}
                    trial.Add(cell);
                }
                if(allowed&&sharedRules.Length>0)
                    allowed=!sharedRules.Any(rule=>rule.Evaluate(new RosterView(trial),ctx)
                        .Any(v=>v.Dates.Contains(date)&&v.WorkerIds.Any(unit.Contains)));
                if(allowed)saved=additions;
                else if(!fulfillment&&replacement is null&&(!shared||!auto))
                    saved=[new(date,null,shift,track.Id,CellState.Unfilled,CellOrigin.Generated)];
                if(saved is null)return false;
            }
            chosen.UnionWith(unit);
            assigned++;
            foreach(var cell in saved)
            {
                var debt=fulfillment?keep.FirstOrDefault(turn=>turn.WorkerId==cell.WorkerId&&
                    (turn.Reason!=DeferredReason.Leave||returnFirst)):null;
                if(debt is not null)
                {
                    keep.Remove(debt);
                    Events.Add(new(date,track.Id,debt.WorkerId,TurnEventKind.Fulfilled,null){DeferredReason=debt.Reason});
                }
                cells.Add(cell with {FulfillsDeferredTurn=debt is not null});
            }
            return true;
        }

        foreach(var turn in DeferredTurns.Ordered(keep))
        {
            if(assigned>=fixedDay.OpenSeats)break;
            if(turn.Reason==DeferredReason.Leave&&!returnFirst)continue;
            var unit=units.FirstOrDefault(unit=>unit.Contains(turn.WorkerId));
            if(unit is not null&&!Reserved(unit)&&
                (remaining?.Any(seat=>Matches(seat,unit))==true||Eligible(unit)&&!unit.Any(OnLeave)))
                Assign(unit,true);
        }
        for(int scan=0;scan<units.Count&&assigned<fixedDay.OpenSeats;scan++)
        {
            int index=(start+scan)%units.Count;
            var unit=units[index];
            if(Reserved(unit))continue;
            // A manual assignment is recorded work even when its eligibility
            // warning remains on the roster.
            if(remaining?.Any(seat=>Matches(seat,unit)&&seat.Any(cell=>cell.Origin==CellOrigin.Manual))==true)
            {
                if(Assign(unit,false))pointer=units[(index+1)%units.Count][0];
                continue;
            }
            if(!Eligible(unit,ignoreWeekday:true))continue;
            int queueIndex=order[unit[0]];
            if(!Eligible(unit))
            {
                Defer(keep,track,date,unit[0],queueIndex,DeferredReason.Weekday);
                continue;
            }
            if(unit.Any(OnLeave))
            {
                if(returnFirst)
                    foreach(var id in unit.Where(OnLeave))Defer(keep,track,date,id,queueIndex,DeferredReason.Leave);
                continue;
            }
            if(unit.Any(id=>keep.Any(turn=>turn.WorkerId==id&&turn.Reason==DeferredReason.Weekday)))continue;
            if(Assign(unit,false))pointer=units[(index+1)%units.Count][0];
        }
        if(recorded is null)
            while(assigned++<fixedDay.OpenSeats)cells.Add(new(date,null,shift,track.Id,CellState.Unfilled,CellOrigin.Generated));
        else
            foreach(var cell in remaining!.SelectMany(unit=>unit))cells.Add(cell with {FulfillsDeferredTurn=false});
        next[track.Id]=pointer;
        deferred[track.Id]=DeferredTurns.Ordered(keep).ToList();
    }

    // Use actual assignments as the source of carry. During automatic generation
    // a newly payable turn can claim a regular seat when the full roster allows it.
    internal static Expansion Recalculate(IReadOnlyList<RosterCell> actual,EvaluationContext ctx,StartPositions ending,
        CancellationToken cancellationToken=default,bool prioritize=false)
    {
        var opening=ctx.StartPositions??EngineContext.EmptyPositions();
        var tracks=ctx.Settings.Tracks.Where(track=>track.Form==TrackForm.Queue).ToArray();
        if(tracks.Length==0)return new(actual,ending,[]);
        var queues=new QueueExpander(opening,actual.Where(cell=>cell.IsDateLocked).ToArray());
        var dates=actual.GroupBy(cell=>cell.Date).ToDictionary(day=>day.Key,day=>day.ToList());
        var queueIds=tracks.Select(track=>track.Id).ToHashSet(StringComparer.Ordinal);
        var fulfillments=new HashSet<(DateOnly Date,string? Track,string? Shift,string? Worker)>();
        foreach(var day in ctx.Days)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var cells=dates.GetValueOrDefault(day.Date,[]);
            foreach(var track in tracks)
            {
                queues.Cleanup(track,day.Date,ctx);
                var units=SharedSeats.Group(cells.Where(cell=>cell.TrackId==track.Id&&cell.ShiftTypeId==track.QueueShiftTypeId),ctx.Settings);
                // A deliberate blank has no turn. A generated vacancy still
                // records the workers who could not take the available seat.
                bool UsesQueue(IReadOnlyList<RosterCell> unit)=>unit.All(cell=>!cell.CountsAsFixed&&
                    (cell.State==CellState.Unfilled?cell.Origin!=CellOrigin.Manual:track.QueueWorkerIds.Contains(cell.WorkerId!)));
                var reserved=units.Where(unit=>!UsesQueue(unit)).SelectMany(unit=>unit).ToArray();
                var remaining=units.Where(UsesQueue).ToArray();
                var replacements=SharedSeats.Units(ctx.Settings,day.Date,remaining.Select(unit=>unit[0].FixedReplacementFor)
                    .OfType<string>().ToArray());
                var covered=SharedSeats.Units(ctx.Settings,day.Date,reserved.Select(cell=>cell.FixedReplacementFor)
                    .OfType<string>().ToArray()).SelectMany(unit=>unit).ToArray();
                var fixedDay=new FixedDay(reserved.Select(cell=>cell.WorkerId).OfType<string>().ToArray(),replacements,remaining.Length,covered);
                var replayed=new List<RosterCell>();
                queues.Day(track,day,replayed,ctx,fixedDay,remaining,prioritize?Replace:null);
                fulfillments.UnionWith(replayed.Where(cell=>cell.FulfillsDeferredTurn)
                    .Select(cell=>(cell.Date,cell.TrackId,cell.ShiftTypeId,cell.WorkerId)));

                RosterCell[]? Replace(IReadOnlyList<RosterCell> seat,IReadOnlyList<string> workers)
                {
                    if(seat.Any(cell=>cell.Origin==CellOrigin.Manual))return null;
                    var first=seat[0];
                    var candidates=workers.Select(id=>first with
                    {
                        WorkerId=id, State=CellState.Shift, Origin=CellOrigin.Adjusted, FulfillsDeferredTurn=false
                    }).ToArray();
                    var move=new RosterMove(seat.Select(cell=>new CellChange(cell,null))
                        .Concat(candidates.Select(cell=>new CellChange(null,cell))).ToArray());
                    if(!EngineContext.HardSafe(new RosterView(dates.Values.SelectMany(value=>value)),move,ctx))return null;
                    foreach(var cell in seat)cells.Remove(cell);
                    cells.AddRange(candidates);
                    return candidates;
                }
            }
        }
        var updated=(prioritize?dates.OrderBy(day=>day.Key).SelectMany(day=>day.Value):actual)
            .Select(cell=>cell.TrackId is { } id&&queueIds.Contains(id)?cell with
                {FulfillsDeferredTurn=fulfillments.Contains((cell.Date,cell.TrackId,cell.ShiftTypeId,cell.WorkerId))}:cell).ToArray();
        return new(updated,queues.Finish(ending),queues.Events);
    }

    internal StartPositions Finish(StartPositions pattern)=>pattern with
    {
        QueueNext=new SortedDictionary<string,string>(next,StringComparer.Ordinal),
        QueueDeferred=new SortedDictionary<string,IReadOnlyList<DeferredTurn>>(deferred
            .ToDictionary(pair=>pair.Key,pair=>(IReadOnlyList<DeferredTurn>)DeferredTurns.Ordered(pair.Value)),StringComparer.Ordinal)
    };
}
