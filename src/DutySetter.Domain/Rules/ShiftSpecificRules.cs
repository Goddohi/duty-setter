namespace DutySetter.Domain.Rules;

public sealed class ShiftSpecificRules(RuleConfig config) : RuleBase(config)
{
    protected override IEnumerable<Violation> EvaluateCore(RosterView roster, EvaluationContext ctx)
    {
        var all = RuleHistory.Cells(roster, ctx).Select(x => x.Cell).Where(c => c.State == CellState.Shift).ToArray();
        switch (Config.Params)
        {
            case AllowedWorkersParams p:
                foreach (var c in roster.Shifts.Where(c => c.ShiftTypeId == p.ShiftTypeId && !p.WorkerIds.Contains(c.WorkerId!)))
                    yield return Violation([c], $"[{c.Date}] 해당 근무 유형의 가능자 목록에 없는 근무자입니다.");
                break;
            case ForbiddenNextParams p:
                foreach (var c in roster.Shifts.Where(c => c.ShiftTypeId == p.ToShiftTypeId))
                    if (all.Any(before => before.WorkerId == c.WorkerId && before.ShiftTypeId == p.FromShiftTypeId && before.Date.DayNumber + 1 == c.Date.DayNumber))
                        yield return Violation([c], $"[{c.Date}] 다음 날 금지 근무 순서입니다.");
                break;
            case ShiftMaxConsecutiveParams p:
                foreach (var worker in all.Where(c => c.ShiftTypeId == p.ShiftTypeId).GroupBy(c => c.WorkerId))
                    foreach (var run in RuleHistory.Runs(worker.Select(c => c.Date)))
                        if (run.Count > p.Days && roster.ForDate(run[p.Days]).Any(c => c.WorkerId == worker.Key && c.ShiftTypeId == p.ShiftTypeId))
                            yield return Violation(roster.ForDate(run[p.Days]).Where(c => c.WorkerId == worker.Key && c.ShiftTypeId == p.ShiftTypeId), $"[{run[p.Days]}] 유형별 연속 상한 {p.Days}일 초과입니다.");
                break;
            case RestAfterShiftParams p:
                foreach (var worker in all.Where(c => c.ShiftTypeId == p.ShiftTypeId).GroupBy(c => c.WorkerId))
                {
                    var ends = RuleHistory.Runs(worker.Select(c => c.Date)).Select(run => run[^1]).ToArray();
                    foreach (var c in roster.ForWorker(worker.Key!).Where(c => ends.Any(end => c.Date > end && c.Date.DayNumber - end.DayNumber <= p.RestDays)))
                        yield return Violation([c], $"[{c.Date}] 근무 구간 후 휴무 {p.RestDays}일이 필요합니다.");
                }
                break;
        }
    }
}
