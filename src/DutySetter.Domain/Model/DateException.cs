namespace DutySetter.Domain.Model;

public record DayDemand(string? TrackId, string ShiftTypeId, int Required);

public record DateException(DateOnly Date, DateExceptionKind Kind,
                     IReadOnlyList<string> TrackIds, IReadOnlyList<DayDemand> Demand)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool FromHolidayCheckbox { get; init; }
}
