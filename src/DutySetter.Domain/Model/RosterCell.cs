namespace DutySetter.Domain.Model;

public record RosterCell(DateOnly Date, string? WorkerId, string? ShiftTypeId,
                  string? TrackId, CellState State, CellOrigin Origin,
                  bool FulfillsDeferredTurn = false)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsFixedWeekday { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool IsDateLocked { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public bool CountsAsFixed => IsFixedWeekday || IsDateLocked;
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? FixedReplacementFor { get; init; }
}
