namespace DutySetter.Domain.Rules;

public sealed class UnavailableRule(RuleConfig config) : RuleBase(config)
{
    protected override IEnumerable<Violation> EvaluateCore(RosterView roster, EvaluationContext ctx)
    {
        var workers = ctx.Settings.Workers.ToDictionary(w => w.Id, StringComparer.Ordinal);
        foreach (var cell in roster.Shifts)
            if (cell.WorkerId is { } id && workers.TryGetValue(id, out var worker) && worker.UnavailableDates.Contains(cell.Date))
                yield return Violation([cell], $"[{cell.Date}] {worker.Name}의 휴가·불가일에 근무가 배정되었습니다.");
    }
}
