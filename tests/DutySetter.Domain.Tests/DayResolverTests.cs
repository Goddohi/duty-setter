namespace DutySetter.Domain.Tests;

public class DayResolverTests
{
    [Theory] [InlineData("2026-02",28)] [InlineData("2028-02",29)] [InlineData("2026-04",30)] [InlineData("2026-12",31)]
    public void CalendarLengthsAndWeekStartDoNotChangeResolution(string month, int count)
    {
        var s = Own(); var days = DayResolver.ResolveMonth(month, s); Assert.Equal(count, days.Count);
        foreach (var weekStart in Enum.GetValues<DayOfWeek>())
            Assert.Equal(System.Text.Json.JsonSerializer.Serialize(days), System.Text.Json.JsonSerializer.Serialize(DayResolver.ResolveMonth(month, s with { WeekStart = weekStart })));
    }
    [Fact] public void T38_HolidayWorkOffAndDeleteInheritance()
    {
        var s = Own(); var day = D(25);
        Assert.Empty(DayResolver.Resolve(day, s).Tracks);
        s = s with { DateExceptions = [new(day, DateExceptionKind.Work, [I("week")], []), new(D(28), DateExceptionKind.Off, [], [])] };
        var resolved = DayResolver.Resolve(day, s);
        Assert.Equal(DayClass.Holiday, resolved.ActualClass); Assert.Equal(I("week"), Assert.Single(resolved.Tracks).TrackId);
        Assert.False(DayResolver.Resolve(D(28), s).Working);
        Assert.Empty(DayResolver.Resolve(day, s with { DateExceptions = [] }).Tracks);
        var sunday = s with { DateExceptions = [new(D(6), DateExceptionKind.Work, [I("sat")], [])] };
        Assert.Equal(I("sat"), Assert.Single(DayResolver.Resolve(D(6), sunday).Tracks).TrackId);
    }
    [Theory] [InlineData(0,0)] [InlineData(2,1)]
    public void T39_ExplicitDemandAndAdvancementTargets(int count, int tracks)
    {
        var s = Own() with { DateExceptions = [new(D(9), DateExceptionKind.Work, [I("week")], [new(I("week"), I("weekday"), count)])] };
        var day = DayResolver.Resolve(D(9), s); Assert.Equal(tracks, day.Tracks.Count);
        if (count > 0) Assert.Equal(count, Assert.Single(Assert.Single(day.Tracks).Demand).Required);
    }
    [Fact] public void T39_OffResidualDemandRemoved()
    {
        var s = Own() with { DateExceptions = [new(D(9), DateExceptionKind.Off, [I("week")], [new(I("week"), I("weekday"), 2)])] };
        var normalized = SettingsNormalizer.Normalize(s); Assert.Empty(normalized.DateExceptions[0].Demand); Assert.Empty(normalized.DateExceptions[0].TrackIds);
        Assert.Empty(DayResolver.Resolve(D(9), s).Tracks);
    }
    [Fact] public void I32_NoTrackFairnessException()
    {
        var s = Basic() with { Mode = ScheduleMode.Fairness, DateExceptions = [new(D(6), DateExceptionKind.Work, [], [new(null, I("morning"), 2)])] };
        var day = DayResolver.Resolve(D(6), s); Assert.Equal(2, day.Tracks.SelectMany(t => t.Demand).Single(d => d.ShiftTypeId == I("morning")).Required);
    }
}
