namespace DutySetter.Domain.Model;

public record TrackPosition(int StepIndex, int DayInStep);

public record StartPositions(IReadOnlyDictionary<string /*workerId*/,
                      IReadOnlyDictionary<string /*trackId*/, TrackPosition>> Map, 
                      IReadOnlyDictionary<string /*trackId*/, string /*다음 차례 workerId*/> QueueNext, 
                      IReadOnlyDictionary<string /*trackId*/, IReadOnlyList<DeferredTurn>> QueueDeferred);

public enum DeferredReason { Leave, Weekday }

public record DeferredTurn(string WorkerId, DateOnly FirstSkippedDate, int QueueIndexAtSkip)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public DeferredReason Reason { get; init; }
}
