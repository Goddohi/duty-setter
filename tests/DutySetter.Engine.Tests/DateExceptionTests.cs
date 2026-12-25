namespace DutySetter.Engine.Tests;

public class DateExceptionTests
{
    [Fact] public void T31_UserDeletedHolidaySurvivesCatalogUpdateAndChangesExpansion()
    {
        var s = Own(); var saved = s.Holidays.Select(h => h with { UserDeleted = true, UserModified = true }).ToArray();
        var updated = s.Holidays.Select(h => h with { Name = "갱신된 내장 이름" }).ToArray();
        s = s with { Holidays = DutySetter.Domain.Holidays.HolidayCatalog.Merge(updated, saved) };
        var r = Generator.Generate(new("2026-12", s, OwnPositions)); Assert.Equal("D", Names(r.Draft!, 25)); Assert.Equal(27, r.Draft!.Cells.Count); Assert.True(r.Draft.Snapshot.Settings.Holidays[0].UserDeleted);
    }
    [Fact] public void T04_HolidayEditsAndPriority()
    {
        var s = Own(); s = s with { Holidays = s.Holidays.Append(new(D(24), "회사 휴일", HolidaySource.User, [], false, false)).ToArray() };
        var r = Generator.Generate(new("2026-12", s, OwnPositions)); Assert.Equal(25, r.Draft!.Cells.Count);
        Assert.Equal(new[] { "C", "D", "E", "A" }, new[] { 28, 29, 30, 31 }.Select(d => Names(r.Draft, d))); Assert.Equal(I("B"), r.Draft.EndPositions.QueueNext[I("week")]);
        s = Own() with { Holidays = [new(D(26), "토요일 휴일", HolidaySource.User, [], false, false), new(D(25), "성탄절", HolidaySource.Statutory, [], false, false)] };
        r = Generator.Generate(new("2026-12", s, OwnPositions)); Assert.Equal("", Names(r.Draft!, 26)); Assert.Equal(I("B"), r.Draft!.EndPositions.QueueNext[I("sat")]);
    }
    [Fact] public void T05_IndependentQueuesAndSharedSundayHoliday()
    {
        var s = Own(); var disabled = Generator.Generate(new("2026-12", s with { DayClasses = s.DayClasses.Select(c => c with { Working = c.Class == DayClass.Saturday }).ToArray() }, OwnPositions));
        Assert.Equal(I("A"), disabled.Draft!.EndPositions.QueueNext[I("week")]); Assert.Equal(I("C"), disabled.Draft.EndPositions.QueueNext[I("sat")]);
        s = s with { DayClasses = s.DayClasses.Select(c => c.Class == DayClass.Sunday ? c with { Working = true } : c).ToArray(), Tracks = [s.Tracks[0], s.Tracks[1] with { DayClasses = [DayClass.Saturday, DayClass.Sunday] }] };
        var r = Generator.Generate(new("2026-12", s, OwnPositions)); Assert.Equal(new[] { "D", "E", "A", "B", "C", "D", "E", "A" }, new[] { 5, 6, 12, 13, 19, 20, 26, 27 }.Select(d => Names(r.Draft!, d))); Assert.Equal(I("B"), r.Draft!.EndPositions.QueueNext[I("sat")]);
        s = Own(); s = s with { DayClasses = s.DayClasses.Select(c => c.Class == DayClass.Holiday ? c with { Working = true } : c).ToArray(), Tracks = [s.Tracks[0] with { DayClasses = [DayClass.Weekday, DayClass.Holiday] }, s.Tracks[1]] };
        r = Generator.Generate(new("2026-12", s, OwnPositions)); Assert.Equal(new[] { "D", "E", "C" }, new[] { 25, 28, 31 }.Select(d => Names(r.Draft!, d))); Assert.Equal(I("D"), r.Draft!.EndPositions.QueueNext[I("week")]);
    }
    [Fact] public void T38_ExceptionsOverrideAndKeepHolidayMetric()
    {
        var s = Own() with { DateExceptions = [new(D(25), DateExceptionKind.Work, [I("week")], []), new(D(28), DateExceptionKind.Off, [], [])] };
        var r = Generator.Generate(new("2026-12", s, OwnPositions)); Assert.Equal(new[] { "C", "D", "", "E", "A", "B" }, new[] { 24, 25, 28, 29, 30, 31 }.Select(d => Names(r.Draft!, d)));
        Assert.Equal(I("C"), r.Draft!.EndPositions.QueueNext[I("week")]);
        s = Own() with { DateExceptions = [new(D(6), DateExceptionKind.Work, [I("sat")], [])] };
        r = Generator.Generate(new("2026-12", s, OwnPositions)); Assert.Equal(new[] { "D", "E", "A", "B", "C" }, new[] { 5, 6, 12, 19, 26 }.Select(d => Names(r.Draft!, d))); Assert.Equal(I("D"), r.Draft!.EndPositions.QueueNext[I("sat")]);
    }
    [Theory] [InlineData(2, "B/C", "D", "D")] [InlineData(0, "", "B", "B")]
    public void T39_ExplicitDemand(int count, string ninth, string tenth, string next)
    {
        var s = Own() with { DateExceptions = [new(D(9), DateExceptionKind.Work, [I("week")], [new(I("week"), I("weekday"), count)])] };
        var r = Generator.Generate(new("2026-12", s, OwnPositions)); Assert.Equal(ninth, Names(r.Draft!, 9)); Assert.Equal(tenth, Names(r.Draft!, 10)); Assert.Equal(I(next), r.Draft!.EndPositions.QueueNext[I("week")]);
    }
    [Fact] public void T06_EmptyMonthAndOutOfCatalogGeneration()
    {
        var s = Own(); var r = Generator.Generate(new("2026-12", s with { DayClasses = s.DayClasses.Select(c => c with { Working = false }).ToArray() }, OwnPositions));
        Assert.Equal(GenerationStatus.OK, r.Status); Assert.Empty(r.Draft!.Cells); Assert.Equal(I("A"), r.Draft.EndPositions.QueueNext[I("week")]);
        r = Generator.Generate(new("2029-01", s, OwnPositions)); Assert.NotEqual(GenerationStatus.CONFIG_INVALID, r.Status);
    }
}
