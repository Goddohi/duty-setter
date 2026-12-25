namespace DutySetter.Domain.Rules;

public sealed class PatternRunLengthRule(RuleConfig config) : RuleBase(config)
{
    public override Decision CanAssign(PartialRoster prefix, Candidate cand, EvaluationContext ctx) => PatternEvaluation.CanAssign(this, prefix, cand, ctx);
    protected override IEnumerable<Violation> EvaluateCore(RosterView roster, EvaluationContext ctx) => PatternEvaluation.Evaluate(roster, ctx, Config, true);
}
