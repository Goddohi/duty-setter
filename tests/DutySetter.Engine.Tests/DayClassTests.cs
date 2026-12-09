namespace DutySetter.Engine.Tests;

public class DayClassTests
{
    [Theory] [InlineData("2026-02", 28)] [InlineData("2028-02", 29)] [InlineData("2026-04", 30)] [InlineData("2026-12", 31)]
    public void MonthLengthMatchesResolvedDates(string month, int days)
    {
        var s = Pattern() with { Rules = [] }; var r = Generator.Generate(new(month, s, PatternPositions));
        Assert.Equal(days, r.Draft!.Cells.Select(c => c.Date).Distinct().Count()); Assert.All(r.Draft.Cells, c => Assert.Equal(month, c.Date.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture)));
    }
    [Fact] public void T12_ChangedStepLengthAndIndependentPatternTracks()
    {
        var s = Pattern(); s = s with { Rules = [], Tracks = [s.Tracks[0] with { Steps = [new(I("morning"), 3), new(I("mid"), 2), new(I("night"), 2), new(null, 2)] }] };
        var r = Generator.Generate(new("2026-12", s, PatternPositions));
        Assert.Equal(new[] { I("morning"), I("morning"), I("morning"), I("mid"), I("mid") }, r.Draft!.Cells.Where(c => c.WorkerId == I("A")).Take(5).Select(c => c.ShiftTypeId));
        s = Own() with { Workers = [Worker("A")], ShiftTypes = [Shift("open"), Shift("close", 6, "14:00", "20:00")], Rules = [] };
        s = s with { Tracks = [new(I("pweek"), "평일", [DayClass.Weekday], TrackForm.Pattern, [new(I("open"), 1), new(null, 1)], [I("A")], [], null, 1, LeaveTurnPolicy.LoseTurn), new(I("psat"), "토", [DayClass.Saturday], TrackForm.Pattern, [new(I("close"), 1), new(null, 1)], [I("A")], [], null, 1, LeaveTurnPolicy.LoseTurn)] };
        var p = EmptyPositions with { Map = new Dictionary<string, IReadOnlyDictionary<string, TrackPosition>> { [I("A")] = new Dictionary<string, TrackPosition> { [I("pweek")] = new(0, 1), [I("psat")] = new(0, 1) } } };
        r = Generator.Generate(new("2026-12", s, p)); Assert.Equal("A", Names(r.Draft!, 1)); Assert.Equal("", Names(r.Draft!, 2)); Assert.Equal("A", Names(r.Draft!, 5)); Assert.Equal("A", Names(r.Draft!, 7)); Assert.Equal("", Names(r.Draft!, 12));
    }
    [Fact] public void T06_ZeroWorkersEmptyMonthIsValid()
    {
        var s = Basic(0); s = s with { DayClasses = s.DayClasses.Select(d => d with { Working = false }).ToArray() };
        var r = Generator.Generate(new("2026-12", s)); Assert.Equal(GenerationStatus.OK, r.Status); Assert.Empty(r.Draft!.Cells);
    }
}
