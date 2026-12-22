namespace DutySetter.Domain.Model;

public record Worker(string Id, string Name, int DisplayOrder, bool Archived,
              IReadOnlyList<DateOnly> UnavailableDates,
              DateOnly? EmploymentStart, DateOnly? EmploymentEnd)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<DayOfWeek>? AvailableDays { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public DateOnly? BiweeklyStart { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? AvailableShiftTypeIds { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public bool HasAvailabilityLimit => AvailableDays is not null || BiweeklyStart is not null;

    public bool CanWorkOn(DayOfWeek day) => AvailableDays is null || AvailableDays.Contains(day);
    public bool CanWorkShift(string shiftId) => AvailableShiftTypeIds is null || AvailableShiftTypeIds.Contains(shiftId);
    public bool CanWorkOn(DateOnly date,DayOfWeek weekStart) => CanWorkOn(date.DayOfWeek)&&
        (BiweeklyStart is not { } first||IsWorkingWeek(date,first,weekStart));

    public static int WeekStartDayNumber(DateOnly date,DayOfWeek weekStart) =>
        date.DayNumber-(7+(int)date.DayOfWeek-(int)weekStart)%7;

    private static bool IsWorkingWeek(DateOnly date,DateOnly first,DayOfWeek weekStart)
    {
        int elapsed=WeekStartDayNumber(date,weekStart)-WeekStartDayNumber(first,weekStart);
        return elapsed>=0&&elapsed%14==0;
    }
}
