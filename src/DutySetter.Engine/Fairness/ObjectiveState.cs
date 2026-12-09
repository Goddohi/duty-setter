namespace DutySetter.Engine.Fairness;

public sealed class MetricAccumulator
{
    private readonly Dictionary<string, decimal> values = new(StringComparer.Ordinal);
    private readonly SortedDictionary<decimal, int> histogram = [];
    public IReadOnlyDictionary<string, decimal> Values => values;
    public IReadOnlyDictionary<decimal, int> Histogram => histogram;
    public decimal Sum { get; private set; }
    public decimal Squares { get; private set; }
    public decimal Spread => histogram.Count == 0 ? 0 : histogram.Last().Key - histogram.First().Key;
    public decimal Variance => values.Count == 0 ? 0 : Squares - Sum * Sum / values.Count;
    public void Set(string id, decimal value)
    {
        if (values.TryGetValue(id, out var old))
        {
            Sum -= old; Squares -= old * old; if (--histogram[old] == 0) histogram.Remove(old);
        }
        values[id] = value; Sum += value; Squares += value * value; histogram[value] = histogram.GetValueOrDefault(value) + 1;
    }
}

public sealed class ObjectiveState
{
    private readonly EvaluationContext ctx;
    private readonly IRule[] rules;
    private readonly Dictionary<string, int> counts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, MetricAccumulator> metrics = new(StringComparer.Ordinal);
    public IReadOnlyDictionary<string, MetricAccumulator> Metrics => metrics;
    public IReadOnlyDictionary<string, int> ViolationCounts => counts;
    public RosterView Roster { get; private set; }
    public ObjectiveValue Value { get; private set; }
    public ObjectiveState(RosterView roster, EvaluationContext context)
    {
        ctx = context; Roster = roster;
        rules = context.Settings.Rules.Where(r => r.Enabled && r.Kind is not (RuleKind.Fairness or RuleKind.DayBalance)).OrderBy(r => r.RuleId, StringComparer.Ordinal).Select(RosterEvaluator.CreateRule).Append(new StructuralChecks()).ToArray();
        foreach (var rule in rules) foreach (var group in rule.Evaluate(roster, ctx).GroupBy(v => v.RuleId)) counts[group.Key] = group.Count();
        RefreshMetrics(null); Value = Score();
    }
    public void Apply(RosterMove move)
    {
        foreach (var rule in rules)
            foreach (var delta in rule.CheckMove(Roster, move, ctx).ByRuleId) counts[delta.Key] = counts.GetValueOrDefault(delta.Key) + delta.Value;
        Roster = Roster.Apply(move);
        RefreshMetrics(move.Changes.SelectMany(c => new[] { c.Before?.WorkerId, c.After?.WorkerId }).OfType<string>().ToHashSet(StringComparer.Ordinal));
        Value = Score();
    }
    private void RefreshMetrics(IReadOnlySet<string>? changed)
    {
        foreach (var g in ctx.FairnessGroups)
        {
            var ids = FairnessGroupBuilder.ComparableMembers(g, ctx);
            foreach (var id in ids.Where(id => changed is null || changed.Contains(id)))
            {
                var cells = Roster.ForWorker(id).Where(c => g.Demand.Any(d => d.TrackId == c.TrackId && d.ShiftTypeId == c.ShiftTypeId)).ToArray();
                var baseline = ctx.Settings.Carry == CarryMode.Equalize ? ctx.Ledger.FirstOrDefault(l => l.GroupId == g.GroupId)?.Baselines.FirstOrDefault(b => b.WorkerId == id) : null;
                void Set(string name, decimal value)
                { var key = g.GroupId + ":" + name; if (!metrics.TryGetValue(key, out var metric)) metrics[key] = metric = new(); metric.Set(id, value); }
                Set("total", cells.Length + (baseline?.TotalShifts ?? 0));
                Set("weekend", cells.Count(c => DayClassifier.Classify(c.Date, ctx.Holidays) != DayClass.Weekday) + (baseline?.WeekendHoliday ?? 0));
                Set("hours", cells.Sum(c => ctx.Settings.ShiftTypes.First(t => t.Id == c.ShiftTypeId).Hours) + (baseline?.Hours ?? 0));
                Set("balance", cells.Length + (baseline?.TotalShifts ?? 0) + (ctx.Settings.CorrectLeaveDaysNextMonth ? 0 : baseline?.LeaveCredit ?? 0));
                foreach (var type in g.Demand.Select(d => d.ShiftTypeId).Distinct(StringComparer.Ordinal)) Set("type:" + type, cells.Count(c => c.ShiftTypeId == type) + (baseline?.PerShift.GetValueOrDefault(type) ?? 0));
            }
        }
    }
    private ObjectiveValue Score()
    {
        long hard = 0; decimal fairness = 0, residual = 0; int recommended = 0;
        foreach (var p in counts)
        {
            var rule = ctx.Settings.Rules.FirstOrDefault(r => r.RuleId == p.Key);
            if (rule?.Severity == Severity.Required || rule is null) hard += p.Value; else recommended += p.Value;
        }
        var fairRule = ctx.Settings.Rules.FirstOrDefault(r => r.Enabled && r.Kind == RuleKind.Fairness);
        var balance = ctx.Settings.Rules.FirstOrDefault(r => r.Enabled && r.Kind == RuleKind.DayBalance && ctx.Settings.Carry == CarryMode.Equalize);
        foreach (var g in ctx.FairnessGroups)
        {
            void Measure(string key, decimal tolerance, Severity severity, decimal scale)
            {
                if (!metrics.TryGetValue(g.GroupId + ":" + key, out var m)) return;
                var excess = Math.Max(0, m.Spread - tolerance) / scale;
                if (severity == Severity.Required) hard += (long)decimal.Ceiling(excess);
                else fairness += excess * 10000 + (excess > 0 ? m.Variance / (scale * scale) : 0);
                residual += m.Variance / (scale * scale);
            }
            if (fairRule is not null)
            {
                var f = ctx.Settings.Fairness;
                if (f.Total.Enabled) Measure("total", f.Total.Tolerance, fairRule.Severity, 1);
                if (f.WeekendHoliday.Enabled) Measure("weekend", f.WeekendHoliday.Tolerance, fairRule.Severity, 1);
                if (f.PerShiftType.Enabled) foreach (var type in g.Demand.Select(d => d.ShiftTypeId).Distinct(StringComparer.Ordinal)) Measure("type:" + type, f.PerShiftType.Tolerance, fairRule.Severity, 1);
                if (f.Hours.Enabled) Measure("hours", f.Hours.ToleranceMinutes / 60m, fairRule.Severity, Math.Max(.5m, ctx.Settings.ShiftTypes.Average(s => s.Hours)));
            }
            if (balance is not null) Measure("balance", ((DayBalanceParams)balance.Params).Tolerance, balance.Severity, 1);
        }
        return new(hard, fairness, recommended, residual);
    }
}
