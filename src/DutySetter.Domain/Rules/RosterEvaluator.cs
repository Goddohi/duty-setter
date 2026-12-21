namespace DutySetter.Domain.Rules;

public static class RosterEvaluator
{
    public static IRule CreateRule(RuleConfig config) => config.Kind switch
    {
        RuleKind.DailyStaffing => new StaffingRule(config), RuleKind.Fairness => new FairnessRule(config),
        RuleKind.Unavailable => new UnavailableRule(config), RuleKind.MaxConsecutiveWork => new MaxConsecutiveRule(config),
        RuleKind.PatternOrder => new PatternOrderRule(config), RuleKind.PatternRunLength => new PatternRunLengthRule(config),
        RuleKind.ShiftSpecific => new ShiftSpecificRules(config), RuleKind.DayBalance => new DayBalanceRule(config),
        RuleKind.MinRestHours => new MinRestHoursRule(config), RuleKind.WorkRelation => new WorkRelationRule(config),
        RuleKind.FixedWeekday => new FixedWeekdayRule(config),
        _ => throw new ArgumentException("설정 가능한 규칙 종류가 아닙니다.", nameof(config))
    };
    public static EvaluationResult Evaluate(RosterView roster, EvaluationContext ctx)
    {
        var violations = ctx.Settings.Rules.OrderBy(r => r.RuleId, StringComparer.Ordinal).SelectMany(r => CreateRule(r).Evaluate(roster, ctx))
            .Concat(new StructuralChecks().Evaluate(roster, ctx)).OrderBy(v => v.RuleId, StringComparer.Ordinal).ThenBy(v => v.Dates.FirstOrDefault()).ThenBy(v => string.Join('|', v.WorkerIds), StringComparer.Ordinal).ToArray();
        var notes = new List<EvaluationNote>();
        foreach (var id in roster.Shifts.Select(c => c.ShiftTypeId).Distinct())
            if (ctx.Settings.ShiftTypes.FirstOrDefault(s => s.Id == id) is { Start: null } shift)
                notes.Add(new("MISSING_SHIFT_TIME", $"{shift.Name}: 시각 미입력: 중첩 검사 안 됨", null));
        var first = DayResolver.MonthStart(ctx.YearMonth);
        var horizon = ctx.Settings.Rules.Where(r => r.Enabled).Select(r => r.Params switch
        {
            RestAfterShiftParams p => p.RestDays + 1, MaxConsecutiveParams p => p.Days + 1,
            ShiftMaxConsecutiveParams p => p.Days + 1, MinRestParams p => (int)Math.Ceiling(p.Minutes / 1440.0) + 1,
            ForbiddenNextParams => 1, _ => 0
        }).DefaultIfEmpty(0).Max();
        var gaps = new List<HistoryGap>();
        if (horizon > 0)
        {
            var from = first.AddDays(-horizon);
            var months = Enumerable.Range(0, horizon).Select(i => first.AddDays(-i - 1).ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture)).Distinct();
            foreach (var month in months.Where(m => !ctx.History.Any(h => h.YearMonth == m)))
            {
                var missing = DayResolver.MonthStart(month);
                gaps.Add(new("HISTORY", missing > from ? missing : from, missing.AddMonths(1).AddDays(-1), "이전 근무 이력 부족: 경계 검사 일부 안 됨"));
            }
        }
        notes.AddRange(gaps.Select(g => new EvaluationNote("HISTORY_GAP", g.MessageKo, g.From)));
        return new(violations, notes, new(ctx.History.Select(h => h.YearMonth).Distinct().Order(StringComparer.Ordinal).ToArray(), gaps));
    }
}
