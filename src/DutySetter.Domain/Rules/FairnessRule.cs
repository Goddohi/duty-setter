namespace DutySetter.Domain.Rules;

public sealed class FairnessRule(RuleConfig config) : RuleBase(config)
{
    protected override bool IsGlobal => true;
    public override Decision CanAssign(PartialRoster prefix, Candidate cand, EvaluationContext ctx) => new(true, null, null);
    protected override IEnumerable<Violation> EvaluateCore(RosterView roster, EvaluationContext ctx)
    {
        foreach (var group in ctx.FairnessGroups)
        {
            var metrics = FairnessMetrics.Calculate(roster, ctx, group, ctx.Settings.Carry == CarryMode.Equalize);
            if (metrics.Count < 2) continue;
            var f = ctx.Settings.Fairness;
            var checks = new List<(string Name, decimal Tolerance, decimal[] Values)>();
            if (f.Total.Enabled) checks.Add(("총 근무 횟수", f.Total.Tolerance, metrics.Select(m => (decimal)m.TotalShifts).ToArray()));
            if (f.WeekendHoliday.Enabled) checks.Add(("주말·공휴일", f.WeekendHoliday.Tolerance, metrics.Select(m => (decimal)m.WeekendHoliday).ToArray()));
            if (f.Hours.Enabled) checks.Add(("근무 시간", f.Hours.ToleranceMinutes / 60m, metrics.Select(m => m.Hours).ToArray()));
            if (f.PerShiftType.Enabled) foreach (var id in group.Demand.Select(d => d.ShiftTypeId).Distinct(StringComparer.Ordinal)) checks.Add(("유형별:" + id, f.PerShiftType.Tolerance, metrics.Select(m => (decimal)m.PerShift.GetValueOrDefault(id)).ToArray()));
            foreach (var check in checks.Where(c => c.Values.Max() - c.Values.Min() > c.Tolerance))
                yield return Violation([], $"[{group.GroupId}] {check.Name} 편차 {check.Values.Max() - check.Values.Min()} > {check.Tolerance}.", ctx.Days.Select(d => d.Date), metrics.Select(m => m.WorkerId));
        }
    }
}
