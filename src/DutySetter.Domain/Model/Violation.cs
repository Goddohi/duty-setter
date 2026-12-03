namespace DutySetter.Domain.Model;

public record CellRef(DateOnly Date, string? WorkerId, string? ShiftTypeId, int? SlotIndex);

public record Violation(string RuleId, RuleKind Kind, Severity Severity,
    IReadOnlyList<DateOnly> Dates, IReadOnlyList<string> WorkerIds,
    IReadOnlyList<CellRef> Cells, string MessageKo);
