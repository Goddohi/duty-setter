namespace DutySetter.Domain.Model;

public record TurnEvent(DateOnly Date, string TrackId, string WorkerId, TurnEventKind Kind, string? ReasonKo)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public DeferredReason DeferredReason { get; init; }
}
