using DutySetter.Domain.Validation;

namespace DutySetter.Engine.Sequential;

public static class DateLockedSeats
{
    internal static bool IntroducesConflict(IRule rule,RosterCell cell,PartialRoster before,PartialRoster after,EvaluationContext ctx)
    {
        var candidate=new Candidate(cell.Date,cell.WorkerId!,cell.ShiftTypeId!,cell.TrackId);
        var denied=rule.CanAssign(after,candidate,ctx);
        if(denied.Allowed)return false;
        var baseline=rule.CanAssign(before,candidate,ctx);
        return baseline.Allowed||baseline.RuleId!=denied.RuleId;
    }

    internal static bool Blocks(RosterCell candidate,IReadOnlyList<RosterCell> assigned,IReadOnlyList<RosterCell> locks,
        IReadOnlyList<IRule> rules,EvaluationContext ctx)
    {
        if(locks.Count==0)return false;
        // Cross-worker restrictions can use same-day locks. Rest and time limits
        // also compare the worker's own earlier or later locked assignments.
        var related=locks.Where(cell=>cell.Date==candidate.Date||cell.WorkerId==candidate.WorkerId).ToArray();
        if(related.Length==0)return false;
        if(related.Any(cell=>cell.Date<=candidate.Date))
        {
            var unlocked=new PartialRoster(assigned.Where(cell=>!cell.IsDateLocked));
            var all=new PartialRoster(assigned);
            if(rules.Any(rule=>IntroducesConflict(rule,candidate,unlocked,all,ctx)))return true;
        }
        foreach(var later in related.Where(cell=>cell.Date>candidate.Date))
        {
            var preceding=assigned.Concat(related.Where(cell=>cell.Date>candidate.Date&&cell.Date<=later.Date&&cell!=later));
            var baseline=new PartialRoster(preceding);
            var withCandidate=new PartialRoster(baseline.Cells.Append(candidate));
            if(rules.Any(rule=>IntroducesConflict(rule,later,baseline,withCandidate,ctx)))return true;
        }
        return false;
    }

    public static IReadOnlyList<ValidationIssue> Validate(EvaluationContext ctx,IReadOnlyList<RosterCell> cells)
    {
        if(cells.Count==0)return [];
        var settings=ctx.Settings;
        var issues=new List<ValidationIssue>();
        var demand=EngineContext.Demand(ctx).Slots.ToLookup(slot=>(slot.Date,slot.TrackId,slot.ShiftTypeId));
        foreach(var group in cells.GroupBy(cell=>(cell.Date,cell.TrackId,cell.ShiftTypeId)))
        {
            var (date,track,shift)=group.Key;
            var members=group.Select(cell=>cell.WorkerId).ToHashSet();
            var units=SharedSeats.Group(group,settings);
            bool changedPair=units.Any(unit=>unit.Count==1&&unit[0].WorkerId is { } worker&&
                SharedSeats.Partner(settings,date,worker) is not null);
            bool unknown=group.Any(cell=>!cell.IsDateLocked||cell.State!=CellState.Shift||
                settings.Workers.All(worker=>worker.Id!=cell.WorkerId));
            int seats=shift is null?0:demand[(date,track,shift)].Count();
            if(!unknown&&!changedPair&&members.Count==group.Count()&&units.Count<=seats)continue;
            var type=settings.ShiftTypes.FirstOrDefault(value=>value.Id==shift);
            var names=WorkerLabels.For(settings.Workers);
            var people=string.Join(" · ",members.Select(id=>id is not null?names.GetValueOrDefault(id)??"이전 담당자":"이전 담당자"));
            issues.Add(new("DateLocks",DisplayNames.Date(date),
                $"{DisplayNames.Date(date)} {DisplayNames.Shift(type)} · {people}의 확정 칸을 새 근무 설정에 연결할 수 없습니다. 이 칸을 확인한 뒤 다시 만들기를 눌러 주세요."));
        }
        return issues;
    }
}
