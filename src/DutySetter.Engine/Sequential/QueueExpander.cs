namespace DutySetter.Engine.Sequential;

internal sealed class QueueExpander
{
    private readonly IReadOnlyList<RosterCell> dateLocks;
    private readonly Dictionary<string,string> next;
    private readonly Dictionary<string,List<DeferredTurn>> deferred=new(StringComparer.Ordinal);
    private readonly Dictionary<string,PatternTrack[]> rotations;
    private readonly Dictionary<string,Worker> roster;
    internal List<TurnEvent> Events { get; }=[];
    internal List<Violation> Blocked { get; }=[];

    internal QueueExpander(StartPositions positions,IReadOnlyList<RosterCell> dateLocks,Settings settings)
    {
        this.dateLocks=dateLocks;
        next=new(positions.QueueNext,StringComparer.Ordinal);
        roster=settings.Workers.ToDictionary(worker=>worker.Id,StringComparer.Ordinal);
        var tracks=InShiftOrder(settings,settings.Tracks.Where(track=>track.Form==TrackForm.Queue),positions).ToArray();
        rotations=tracks.ToDictionary(track=>track.Id,track=>tracks.Where(track.SharesRotationWith).ToArray(),StringComparer.Ordinal);
        foreach(var track in tracks.Where(track=>positions.QueueDeferred.ContainsKey(track.Id)))deferred[track.Id]=[];
        var opening=tracks.SelectMany(track=>(positions.QueueDeferred.GetValueOrDefault(track.Id)??[]).Select(turn=>(track,turn)))
            .OrderBy(item=>item.turn.FirstSkippedDate);
        foreach(var (track,turn) in opening)Remember(track,turn);
    }

    internal static StartPositions NormalizeOpening(StartPositions positions,Settings settings)=>
        new QueueExpander(positions,[],settings).Finish(positions);

    private IEnumerable<(string TrackId,DeferredTurn Turn)> RotationTurns(PatternTrack track)=>
        rotations[track.Id].SelectMany(member=>deferred.GetValueOrDefault(member.Id,[]).Select(turn=>(member.Id,turn)));

    private bool Remember(PatternTrack track,DeferredTurn turn)
    {
        bool canTransfer=turn.Includes(DeferredReason.Shift)||
            roster.TryGetValue(turn.WorkerId,out var person)&&rotations[track.Id].Any(member=>
                member.QueueShiftTypeId is { } shift&&!person.CanWorkShift(shift));
        var existing=RotationTurns(track).FirstOrDefault(item=>item.Turn.WorkerId==turn.WorkerId&&
            (item.TrackId==track.Id||canTransfer||item.Turn.Includes(DeferredReason.Shift)||
             item.Turn.AdditionalTrackIds?.Contains(track.Id)==true||turn.AdditionalTrackIds?.Contains(item.TrackId)==true));
        if(existing.Turn is not null)
        {
            var combined=Enum.GetValues<DeferredReason>().Where(turn.Includes).Aggregate(existing.Turn,(saved,reason)=>saved.WithReason(reason));
            // Keep the original FIFO entry and every other track that actually skipped it.
            var additional=(combined.AdditionalTrackIds??[]).Append(track.Id).Concat(turn.AdditionalTrackIds??[])
                .Where(id=>id!=existing.TrackId).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
            combined=combined with {AdditionalTrackIds=additional.Length==0?null:additional};
            var list=deferred[existing.TrackId];
            list[list.IndexOf(existing.Turn)]=combined;
            return false;
        }
        if(!deferred.TryGetValue(track.Id,out var keep))deferred[track.Id]=keep=[];
        keep.Add(turn);
        return true;
    }

    internal void Cleanup(PatternTrack track,DateOnly date,EvaluationContext ctx)
    {
        var keep=deferred.GetValueOrDefault(track.Id,[]);
        foreach(var turn in keep.ToArray())
        {
            var worker=ctx.Settings.Workers.FirstOrDefault(w=>w.Id==turn.WorkerId);
            var retained=track.LeaveTurnPolicy==LeaveTurnPolicy.LoseTurn&&turn.Reason==DeferredReason.Leave?turn.WithoutLeave():turn;
            if(retained is null||!track.QueueWorkerIds.Contains(turn.WorkerId)||worker is null||worker.Archived||worker.EmploymentEnd<date)
            {
                keep.Remove(turn);
                Events.Add(new(date,track.Id,turn.WorkerId,TurnEventKind.Removed,"차례 정책·명단·보관·퇴사 변경으로 보류 제거")
                    {DeferredReason=turn.Reason});
            }
            else if(retained!=turn)keep[keep.IndexOf(turn)]=retained;
        }
        deferred[track.Id]=keep;
    }

    private void Defer(PatternTrack track,DateOnly date,string worker,int index,DeferredReason reason)
    {
        if(!Remember(track,new(worker,date,index){Reason=reason}))return;
        var description=reason switch {DeferredReason.Weekday=>"근무 불가 요일",DeferredReason.Shift=>"가능 근무 제한",_=>"휴가·불가일"};
        Events.Add(new(date,track.Id,worker,TurnEventKind.Deferred,description)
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
        var compatible=s.Tracks.Where(other=>other.Id!=track.Id&&track.SharesRotationWith(other)).ToArray();
        bool CanRepay(string source,DeferredTurn turn)=>turn.WithoutLeave() is not null||leave&&
            (source==track.Id?returnFirst:compatible.Any(other=>other.Id==source&&other.LeaveTurnPolicy==LeaveTurnPolicy.ReturnFirst));
        bool Transfers(PatternTrack source,DeferredTurn turn)
        {
            if(turn.AdditionalTrackIds?.Contains(track.Id)==true||turn.Includes(DeferredReason.Shift))return true;
            var partner=SharedSeats.Partner(s,date,turn.WorkerId);
            return source.QueueShiftTypeId is { } previous&&previous!=shift&&
                (workers.GetValueOrDefault(turn.WorkerId)?.CanWorkShift(previous)==false||
                 partner is not null&&workers.GetValueOrDefault(partner)?.CanWorkShift(previous)==false);
        }

        IEnumerable<(string TrackId,DeferredTurn Turn)> Pending() =>
            keep.Select(turn=>(TrackId:track.Id,Turn:turn)).Concat(compatible.SelectMany(other=>
                deferred.GetValueOrDefault(other.Id,[]).Where(turn=>Transfers(other,turn))
                    .Select(turn=>(TrackId:other.Id,Turn:turn))));
        IEnumerable<(string TrackId,DeferredTurn Turn)> Payable() => Pending().Where(item=>CanRepay(item.TrackId,item.Turn))
            .OrderBy(item=>item.Turn.FirstSkippedDate).ThenBy(item=>item.Turn.QueueIndexAtSkip)
            .ThenBy(item=>item.Turn.WorkerId,StringComparer.Ordinal).ThenBy(item=>item.TrackId,StringComparer.Ordinal);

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
                var debt=fulfillment?Payable().FirstOrDefault(item=>item.Turn.WorkerId==cell.WorkerId):default;
                if(debt.Turn is not null)
                {
                    deferred[debt.TrackId].Remove(debt.Turn);
                    Events.Add(new(date,debt.TrackId,debt.Turn.WorkerId,TurnEventKind.Fulfilled,null){DeferredReason=debt.Turn.Reason});
                }
                cells.Add(cell with {FulfillsDeferredTurn=debt.Turn is not null});
            }
            return true;
        }

        foreach(var (_,turn) in Payable().ToArray())
        {
            if(assigned>=fixedDay.OpenSeats)break;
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
            int queueIndex=order[unit[0]];
            if(!Eligible(unit,ignoreWeekday:true))
            {
                var limited=unit.FirstOrDefault(id=>workers.TryGetValue(id,out var person)&&!person.CanWorkShift(shift));
                if(limited is not null&&unit.All(id=>workers.TryGetValue(id,out var person)&&!person.Archived&&EmploymentPeriod.Contains(person,date))&&
                    compatible.Any(other=>other.QueueShiftTypeId is { } alternative&&alternative!=shift&&
                        unit.All(id=>ShiftEligibility.Allows(s,workers[id],alternative))))
                    Defer(track,date,limited,queueIndex,DeferredReason.Shift);
                continue;
            }
            if(!Eligible(unit))
            {
                Defer(track,date,unit[0],queueIndex,DeferredReason.Weekday);
                continue;
            }
            if(unit.Any(OnLeave))
            {
                if(returnFirst)
                    foreach(var id in unit.Where(OnLeave))Defer(track,date,id,queueIndex,DeferredReason.Leave);
                continue;
            }
            if(Pending().Any(item=>item.Turn.WithoutLeave() is not null&&unit.Contains(item.Turn.WorkerId)))continue;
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
        CancellationToken cancellationToken=default,bool prioritize=false,bool projectCarry=true)
    {
        var opening=ctx.StartPositions??EngineContext.EmptyPositions();
        var tracks=ctx.Settings.Tracks.Where(track=>track.Form==TrackForm.Queue).ToArray();
        if(tracks.Length==0)return new(actual,ending,[]);
        var queues=new QueueExpander(opening,actual.Where(cell=>cell.IsDateLocked).ToArray(),ctx.Settings);
        var dates=actual.GroupBy(cell=>cell.Date).ToDictionary(day=>day.Key,day=>day.ToList());
        var queueIds=tracks.Select(track=>track.Id).ToHashSet(StringComparer.Ordinal);
        var fulfillments=new HashSet<(DateOnly Date,string? Track,string? Shift,string? Worker)>();
        foreach(var day in ctx.Days)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var cells=dates.GetValueOrDefault(day.Date,[]);
            foreach(var track in InShiftOrder(ctx.Settings,tracks,opening))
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
        return new(updated,queues.Finish(ending,projectCarry ? ctx : null),queues.Events);
    }

    internal static IEnumerable<PatternTrack> InShiftOrder(Settings settings,IEnumerable<PatternTrack> tracks,StartPositions opening) =>
        settings.Workers.Any(worker=>!worker.Archived&&worker.AvailableShiftTypeIds is not null)||
        opening.QueueDeferred.Values.Any(turns=>turns.Any(turn=>turn.Includes(DeferredReason.Shift)))
            ?tracks.OrderBy(track=>settings.ShiftTypes.FirstOrDefault(type=>type.Id==track.QueueShiftTypeId)?.Start)
            :tracks;

    internal StartPositions Finish(StartPositions pattern, EvaluationContext? completed = null)
    {
        var pointers = new SortedDictionary<string,string>(next, StringComparer.Ordinal);
        var pending = new SortedDictionary<string,IReadOnlyList<DeferredTurn>>(StringComparer.Ordinal);
        if (completed is not null)
        {
            var first = DayResolver.MonthStart(completed.YearMonth).AddMonths(1);
            foreach (var (id, turns) in deferred)
                pending[id] = DeferredTurns.ForMonth(turns, completed.Settings, first);
            foreach (var track in completed.Settings.Tracks.Where(t => t.Form == TrackForm.Queue))
            {
                if (!pointers.TryGetValue(track.Id, out var cursor)) continue;
                var eligible = EmploymentPeriod.QueueStart(completed.Settings, track, first, cursor);
                if (eligible is null) pointers.Remove(track.Id);
                else pointers[track.Id] = eligible;
            }
        }
        else
        {
            foreach (var (id, turns) in deferred) pending[id] = DeferredTurns.Ordered(turns);
        }
        return pattern with { QueueNext=pointers, QueueDeferred=pending };
    }
}
