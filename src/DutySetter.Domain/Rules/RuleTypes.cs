namespace DutySetter.Domain.Rules;

public record Candidate(DateOnly Date, string WorkerId, string ShiftTypeId, string? TrackId);

public record Decision(bool Allowed, string? RuleId, string? ReasonKo);

public record CellChange(RosterCell? Before, RosterCell? After);

public record RosterMove(IReadOnlyList<CellChange> Changes);

public record ViolationDelta(IReadOnlyDictionary<string /*ruleId*/, int> ByRuleId);

public record EvaluationNote(string Code, string MessageKo, DateOnly? Date);

public record EvaluationResult(IReadOnlyList<Violation> Violations,
                        IReadOnlyList<EvaluationNote> Notes, HistoryInfo History);
