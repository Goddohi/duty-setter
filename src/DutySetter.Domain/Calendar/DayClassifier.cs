namespace DutySetter.Domain.Calendar;

public static class DayClassifier
{
    public static DayClass Classify(DateOnly date, IReadOnlySet<DateOnly> holidays) =>
        holidays.Contains(date) ? DayClass.Holiday : date.DayOfWeek switch
        {
            DayOfWeek.Saturday => DayClass.Saturday,
            DayOfWeek.Sunday => DayClass.Sunday,
            _ => DayClass.Weekday
        };
}
