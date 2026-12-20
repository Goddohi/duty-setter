namespace DutySetter.Domain.Rules;

public sealed class MinRestHoursRule(RuleConfig config) : RuleBase(config)
{
    protected override IEnumerable<Violation> EvaluateCore(RosterView roster, EvaluationContext ctx)
    {
        var minutes = ((MinRestParams)Config.Params).Minutes;
        foreach (var worker in RuleHistory.Timed(roster, ctx).GroupBy(x => x.Cell.WorkerId))
        {
            DateTime? maximumEnd = null;
            foreach (var item in worker)
            {
                if (maximumEnd is { } end && (item.Start - end).TotalMinutes < minutes && roster.Cells.Contains(item.Cell))
                    yield return Violation([item.Cell], $"[{item.Cell.Date}] 최소 휴식 {minutes}분 미만입니다. 간격 {(item.Start - end).TotalMinutes}분.");
                if (maximumEnd is null || item.End > maximumEnd) maximumEnd = item.End;
            }
        }
    }
}
