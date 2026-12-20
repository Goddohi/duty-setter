namespace DutySetter.Domain.Model;

public record TurnEvent(DateOnly Date, string TrackId, string WorkerId, TurnEventKind Kind, string? ReasonKo);
