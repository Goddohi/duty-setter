namespace DutySetter.Domain.Model;

public record TrackPosition(int StepIndex, int DayInStep);

public record StartPositions(IReadOnlyDictionary<string /*workerId*/,
                      IReadOnlyDictionary<string /*trackId*/, TrackPosition>> Map, 
                      IReadOnlyDictionary<string /*trackId*/, string /*다음 차례 workerId*/> QueueNext, 
                      IReadOnlyDictionary<string /*trackId*/, IReadOnlyList<DeferredTurn>> QueueDeferred);

public enum DeferredReason { Leave, Weekday, Shift }

[Flags]
public enum DeferredReasons { None=0, Leave=1, Weekday=2, Shift=4 }

public record DeferredTurn(string WorkerId, DateOnly FirstSkippedDate, int QueueIndexAtSkip)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public DeferredReason Reason { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public DeferredReasons AdditionalReasons { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? AdditionalTrackIds { get; init; }

    public bool Includes(DeferredReason reason)=>Reason==reason||(AdditionalReasons&Flag(reason))!=0;

    public DeferredTurn WithReason(DeferredReason reason)=>Includes(reason)?this:this with {AdditionalReasons=AdditionalReasons|Flag(reason)};

    public DeferredTurn? WithoutLeave()
    {
        var remaining=AdditionalReasons&~DeferredReasons.Leave;
        if(Reason!=DeferredReason.Leave)return remaining==AdditionalReasons?this:this with {AdditionalReasons=remaining};
        if(remaining==DeferredReasons.None)return null;
        var primary=(remaining&DeferredReasons.Weekday)!=0?DeferredReason.Weekday:DeferredReason.Shift;
        return this with {Reason=primary,AdditionalReasons=remaining&~Flag(primary)};
    }

    private static DeferredReasons Flag(DeferredReason reason)=>(DeferredReasons)(1<<(int)reason);
}
