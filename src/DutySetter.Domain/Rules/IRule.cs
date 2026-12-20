namespace DutySetter.Domain.Rules;

public interface IRule
{
    string RuleId { get; }
    RuleKind Kind { get; }
    IEnumerable<Violation> Evaluate(RosterView roster, EvaluationContext ctx);
    Decision CanAssign(PartialRoster prefix, Candidate cand, EvaluationContext ctx);
    ViolationDelta CheckMove(RosterView roster, RosterMove move, EvaluationContext ctx);
    Decision CheckDayComplete(PartialRoster prefix, DateOnly date, EvaluationContext ctx) => new(true, null, null);
}

public abstract class RuleBase(RuleConfig config) : IRule
{
    protected RuleConfig Config { get; } = config;
    public string RuleId => Config.RuleId;
    public RuleKind Kind => Config.Kind;
    protected virtual bool Active(EvaluationContext ctx) => Config.Enabled;
    public IEnumerable<Violation> Evaluate(RosterView roster, EvaluationContext ctx) => Active(ctx) ? EvaluateCore(roster, ctx) : [];
    protected abstract IEnumerable<Violation> EvaluateCore(RosterView roster, EvaluationContext ctx);
    public virtual Decision CanAssign(PartialRoster prefix, Candidate cand, EvaluationContext ctx)
    {
        if (!Active(ctx)) return new(true, null, null);
        var cell = new RosterCell(cand.Date, cand.WorkerId, cand.ShiftTypeId, cand.TrackId, CellState.Shift, CellOrigin.Generated);
        var violations = Evaluate(new RosterView(prefix.Cells.Append(cell)), ctx);
        var violation = violations.FirstOrDefault(v => v.Dates.Contains(cand.Date) && v.WorkerIds.Contains(cand.WorkerId));
        return violation is null ? new(true, null, null) : new(false, RuleId, violation.MessageKo);
    }
    public virtual ViolationDelta CheckMove(RosterView roster, RosterMove move, EvaluationContext ctx)
    {
        // Restrict local-rule reevaluation to changed people; global rules override the scope.
        var after = roster.Apply(move);
        if (IsGlobal) return new(new Dictionary<string, int> { [RuleId] = Evaluate(after, ctx).Count() - Evaluate(roster, ctx).Count() });
        var ids = move.Changes.SelectMany(c => new[] { c.Before?.WorkerId, c.After?.WorkerId }).Where(id => id is not null).ToHashSet();
        var beforeScope = new RosterView(roster.Cells.Where(c => ids.Contains(c.WorkerId)));
        var afterScope = new RosterView(after.Cells.Where(c => ids.Contains(c.WorkerId)));
        return new(new Dictionary<string, int> { [RuleId] = Evaluate(afterScope, ctx).Count() - Evaluate(beforeScope, ctx).Count() });
    }
    protected virtual bool IsGlobal => false;
    public virtual Decision CheckDayComplete(PartialRoster prefix, DateOnly date, EvaluationContext ctx) => new(true, null, null);
    protected Violation Violation(IEnumerable<RosterCell> cells, string message, IEnumerable<DateOnly>? dates = null, IEnumerable<string>? workers = null)
    {
        var array = cells.ToArray();
        return new(RuleId, Kind, Config.Severity, (dates ?? array.Select(c => c.Date)).Distinct().Order().ToArray(),
            (workers ?? array.Select(c => c.WorkerId).OfType<string>()).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray(),
            array.Select(c => new CellRef(c.Date, c.WorkerId, c.ShiftTypeId, null)).ToArray(), message);
    }
}
