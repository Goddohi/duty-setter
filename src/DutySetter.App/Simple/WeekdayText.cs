namespace DutySetter.App.Simple;

internal static class WeekdayText
{
    public static readonly DayOfWeek[] Days =
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday];
    public static string Short(DayOfWeek day) => "일월화수목금토"[(int)day].ToString();
    public static string Label(IEnumerable<DayOfWeek> selected) =>
        string.Join("·", Days.Where(selected.Contains).Select(Short));
}
