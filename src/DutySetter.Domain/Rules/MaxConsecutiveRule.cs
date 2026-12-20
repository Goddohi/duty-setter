namespace DutySetter.Domain.Rules;

public sealed class MaxConsecutiveRule(RuleConfig config) : RuleBase(config)
{
    protected override IEnumerable<Violation> EvaluateCore(RosterView roster, EvaluationContext ctx)
    {
        var limit = ((MaxConsecutiveParams)Config.Params).Days;
        foreach (var group in RuleHistory.Cells(roster, ctx).Where(x => x.Cell.State == CellState.Shift).GroupBy(x => x.Cell.WorkerId))
            foreach (var run in RuleHistory.Runs(group.Select(x => x.Cell.Date)))
            {
                if (run.Count <= limit) continue;
                // One violation per continuous overlong run, on its first excess day.
                var date = run[limit];
                if (roster.ForDate(date).Any(c => c.WorkerId == group.Key))
                    yield return Violation(roster.ForDate(date).Where(c => c.WorkerId == group.Key), $"[{date}] 연속 근무가 {limit}일을 초과합니다.");
            }
    }
}
