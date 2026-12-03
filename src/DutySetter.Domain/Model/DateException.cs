namespace DutySetter.Domain.Model;

public record DayDemand(string? TrackId, string ShiftTypeId, int Required);

public record DateException(DateOnly Date, DateExceptionKind Kind,
                     IReadOnlyList<string> TrackIds, IReadOnlyList<DayDemand> Demand);
