namespace DutySetter.Domain.Rules;

// The roster records the actual assignment, including a substitute. A fixed
// weekday directs generation and does not make a substitute a rule violation.
internal sealed class FixedWeekdayRule(RuleConfig config) : RuleBase(config)
{
    protected override IEnumerable<Violation> EvaluateCore(RosterView roster, EvaluationContext ctx) => [];
}
