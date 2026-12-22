namespace DutySetter.Engine.Sequential;

public static class FixedWeekdays
{
    public static (IReadOnlyList<IReadOnlyList<string>> Units,int Seats) RotationSeats(Settings settings,ResolvedDay day,
        PatternTrack track,string shift,int demand,IReadOnlyList<RosterCell> locks)
    {
        var ctx=new EvaluationContext(EngineContext.Month(day.Date),settings,new HashSet<DateOnly>(),[day],null,[],[],[]);
        var held=locks.Where(cell=>cell.IsDateLocked).ToArray();
        var assigned=held.Where(cell=>cell.Date<=day.Date).ToList();
        var ordered=QueueExpander.InShiftOrder(settings,settings.Tracks,EngineContext.EmptyPositions());
        var plans=ReserveDay(day,ordered,assigned,ctx,held);
        var plan=plans.TryGetValue(track.Id,out var saved)?saved:Reserve(track,day,shift,demand,assigned,ctx,held);
        if(plan.OpenSeats==0)return([],0);
        var excluded=plan.Workers.Concat(plan.ReplacementTargets).ToHashSet(StringComparer.Ordinal);
        var slot=new DemandSlot(day.Date,track.Id,shift,0);
        var eligible=EngineContext.Members(settings,slot).Where(worker=>!excluded.Contains(worker.Id)&&EngineContext.Available(settings,worker,slot))
            .Select(worker=>worker.Id).ToHashSet(StringComparer.Ordinal);
        var units=SharedSeats.Units(settings,day.Date,track.Form==TrackForm.Queue?track.QueueWorkerIds:track.PatternWorkerIds);
        var rules=held.Length==0?[]:settings.Rules.Where(rule=>rule.Enabled&&rule.Severity==Severity.Required)
            .Select(RosterEvaluator.CreateRule).Prepend(new StructuralChecks()).ToArray();
        var fixedElsewhere=assigned.Where(cell=>cell.IsFixedWeekday&&cell.TrackId!=track.Id).ToArray();
        var prefix=new PartialRoster(fixedElsewhere);
        var structural=new StructuralChecks();
        return (units.Where(unit=>unit.All(id=>eligible.Contains(id)&&!DateLockedSeats.Blocks(
            EngineContext.Cell(slot,id),assigned,held,rules,ctx)&&
            (!fixedElsewhere.Any(cell=>cell.WorkerId==id)||
             structural.CanAssign(prefix,new Candidate(day.Date,id,shift,track.Id),ctx).Allowed))).ToArray(),plan.OpenSeats);
    }

    internal static Dictionary<string,FixedDay> ReserveDay(ResolvedDay day,IEnumerable<PatternTrack> tracks,
        List<RosterCell> cells,EvaluationContext ctx,IReadOnlyList<RosterCell> locks)
    {
        var plans=new Dictionary<string,FixedDay>(StringComparer.Ordinal);
        foreach(var track in tracks.Where(track=>track.Form==TrackForm.Queue))
            if(day.Tracks.FirstOrDefault(resolved=>resolved.TrackId==track.Id) is { } resolved)
                plans[track.Id]=Reserve(track,day,track.QueueShiftTypeId!,resolved.Demand.Sum(demand=>demand.Required),cells,ctx,locks);
        return plans;
    }

    internal static FixedDay Reserve(PatternTrack track, ResolvedDay day, string shift,int demand, List<RosterCell> cells,
        EvaluationContext ctx,IReadOnlyList<RosterCell> locks)
    {
        var date=day.Date;
        var settings=ctx.Settings;
        var held=SharedSeats.Group(cells.Where(cell=>cell.IsDateLocked&&cell.Date==date&&cell.TrackId==track.Id&&cell.ShiftTypeId==shift),settings);
        var assigned=held.SelectMany(unit=>unit).Select(cell=>cell.WorkerId!).ToList();
        int open=Math.Max(0,demand-held.Count);
        if(open==0)return new(assigned,[],0);
        var fixedWorkers=FixedWeekdayRules.ForDay(settings,track.Id,date,day.ActualClass).Select(rule=>rule.WorkerId).ToArray();
        var units=SharedSeats.Units(settings,date,fixedWorkers)
            .Where(unit=>!unit.Any(assigned.Contains)).ToArray();
        if(units.Length==0)return new(assigned,[],open);

        // A held replacement already covers its intended fixed seat. Older
        // drafts can lack this link, so reserve viable fixed units before giving
        // any leftover capacity to an absent fixed worker's replacement.
        var covered=held.Select(unit=>unit.Select(cell=>cell.FixedReplacementFor)
            .FirstOrDefault(id=>id is not null)).OfType<string>().ToHashSet(StringComparer.Ordinal);
        var replacements=new List<IReadOnlyList<string>>();
        var rules=settings.Rules.Where(r=>r.Enabled&&r.Severity==Severity.Required).Select(RosterEvaluator.CreateRule)
            .Prepend(new StructuralChecks()).ToArray();
        foreach(var unit in units)
        {
            if(open==0)break;
            if(unit.Any(covered.Contains))continue;
            var additions=unit.Select(id=>new RosterCell(date,id,shift,track.Id,CellState.Shift,CellOrigin.Generated)
                {IsFixedWeekday=true}).ToArray();
            var prefix=cells.ToList();
            bool allowed=true;
            foreach(var cell in additions)
            {
                var candidate=new Candidate(date,cell.WorkerId!,shift,track.Id);
                var roster=new PartialRoster(prefix);
                if(!track.QueueWorkerIds.Contains(candidate.WorkerId)||
                    settings.Workers.FirstOrDefault(worker=>worker.Id==candidate.WorkerId) is not { } worker||
                    !EngineContext.EligibleForShift(settings,worker,date,shift)||worker.UnavailableDates.Contains(date)||
                    rules.Any(rule=>!rule.CanAssign(roster,candidate,ctx).Allowed)||
                    DateLockedSeats.Blocks(cell,prefix,locks,rules,ctx)){allowed=false;break;}
                prefix.Add(cell);
            }
            if(!allowed){replacements.Add(unit);continue;}
            cells.AddRange(additions);assigned.AddRange(unit);open--;
        }
        return new(assigned,replacements.Take(open).ToArray(),open,
            units.Where(unit=>unit.Any(covered.Contains)).SelectMany(unit=>unit).ToArray());
    }
}

internal sealed record FixedDay(IReadOnlyList<string> Workers,IReadOnlyList<IReadOnlyList<string>> Replacements,
    int OpenSeats,IReadOnlyList<string>? Covered=null)
{
    public IEnumerable<string> ReplacementTargets=>Replacements.SelectMany(unit=>unit).Concat(Covered??[]);
    public string? ReplacementAt(int index)=>index<Replacements.Count?Replacements[index][0]:null;
}
