namespace DutySetter.Domain.Rules;

public sealed class DayBalanceRule(RuleConfig config) : RuleBase(config)
{
    protected override bool Active(EvaluationContext ctx) => base.Active(ctx) && ctx.Settings.Carry == CarryMode.Equalize;
    protected override bool IsGlobal => true;
    public override Decision CanAssign(PartialRoster prefix, Candidate cand, EvaluationContext ctx) => new(true, null, null);
    protected override IEnumerable<Violation> EvaluateCore(RosterView roster, EvaluationContext ctx)
    {
        foreach (var group in ctx.FairnessGroups)
        {
            var values = FairnessMetrics.Calculate(roster, ctx, group, true).Select(m => m.TotalShifts +
                (ctx.Settings.CorrectLeaveDaysNextMonth ? 0 : ctx.Ledger.FirstOrDefault(l => l.GroupId == group.GroupId)?.Baselines.FirstOrDefault(b => b.WorkerId == m.WorkerId)?.LeaveCredit ?? 0)).ToArray();
            if (values.Length > 1 && values.Max() - values.Min() > ((DayBalanceParams)Config.Params).Tolerance)
                yield return Violation([], $"[{group.GroupId}] 누적 배정 균형 편차 {values.Max() - values.Min()}입니다.", ctx.Days.Select(d => d.Date), FairnessGroupBuilder.ComparableMembers(group, ctx));
        }
    }
}
