namespace DutySetter.Domain.Model;

public static class ShiftTimes
{
    public static int? DurationMinutes(ShiftType shift)
    {
        if (shift.Start is not { } start || shift.End is not { } end) return null;
        var minutes = (int)(end.ToTimeSpan() - start.ToTimeSpan()).TotalMinutes;
        return minutes <= 0 ? minutes + 1440 : minutes;
    }
    public static decimal? PrefillHours(ShiftType shift) => DurationMinutes(shift) is { } minutes
        ? Math.Max(.5m, Math.Round(minutes / 30m, 0, MidpointRounding.AwayFromZero) / 2) : null;
    public static (DateTime Start, DateTime End)? Interval(ShiftType shift, DateOnly date) =>
        DurationMinutes(shift) is { } minutes && shift.Start is { } start ? (date.ToDateTime(start), date.ToDateTime(start).AddMinutes(minutes)) : null;
}
