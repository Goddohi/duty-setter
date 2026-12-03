namespace DutySetter.Domain.Model;

public record TrackPosition(int StepIndex, int DayInStep);

public record StartPositions(IReadOnlyDictionary<string /*workerId*/,
                      IReadOnlyDictionary<string /*trackId*/, TrackPosition>> Map, 
                      IReadOnlyDictionary<string /*trackId*/, string /*다음 차례 workerId*/> QueueNext, 
                      IReadOnlyDictionary<string /*trackId*/, IReadOnlyList<DeferredTurn>> QueueDeferred);

public record DeferredTurn(string WorkerId, DateOnly FirstSkippedDate, int QueueIndexAtSkip);
