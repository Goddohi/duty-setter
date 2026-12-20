using DutySetter.Domain.Holidays;

namespace DutySetter.Domain.Tests;

public class HolidayCatalogTests
{
    [Theory] [InlineData(2025,false)] [InlineData(2026,true)] [InlineData(2027,true)] [InlineData(2028,true)] [InlineData(2029,false)]
    public void T06_Coverage(int year, bool expected) => Assert.Equal(expected, HolidayCatalog.Covers(year));
    [Fact] public void EmbeddedCatalogHasDatesAndNoDuplicates()
    {
        var built = HolidayCatalog.BuiltIn(); Assert.Equal(built.Count, built.Select(h => h.Date).Distinct().Count());
        Assert.Equal(20,built.Count(h=>h.Date.Year==2026));Assert.Equal(24,built.Count(h=>h.Date.Year==2027));Assert.Equal(18,built.Count(h=>h.Date.Year==2028));
        Assert.True(HolidayCatalog.IsProvisional(2028));Assert.False(HolidayCatalog.IsProvisional(2027));
        Assert.Contains(built, h => h.Date == new DateOnly(2026,2,17));
        Assert.Contains(built, h => h.Date == new DateOnly(2027,9,15));
        Assert.Contains(built, h => h.Date == new DateOnly(2028,1,27));
    }
    [Fact] public void T04_T06_T31_AliasesDeletionModificationAndHolidayPriority()
    {
        var built = new HolidayEntry(D(25), "성탄절", HolidaySource.Statutory, [], false, false);
        var user = built with { Name = "휴일 이름 수정", UserModified = true };
        var merged = Assert.Single(HolidayCatalog.Merge([built], [user])); Assert.Equal(user.Name, merged.Name); Assert.Contains(built.Name, merged.Aliases);
        var deleted = Assert.Single(HolidayCatalog.Merge([built with { Name = "새 내장 이름" }], [merged with { UserDeleted = true }])); Assert.True(deleted.UserDeleted);
        Assert.Equal(user.Name, deleted.Name);
        var sunday = D(6); Assert.Equal(DayClass.Holiday, DayClassifier.Classify(sunday, new HashSet<DateOnly> { sunday }));
        var s = Own() with { Holidays = [new(sunday, "일요일 휴일", HolidaySource.User, [], false, false)], DayClasses = [new(DayClass.Weekday,true),new(DayClass.Saturday,true),new(DayClass.Sunday,true),new(DayClass.Holiday,false)] };
        Assert.False(DayResolver.Resolve(sunday,s).Working);
        Assert.Single(HolidayCatalog.Merge([built], [built with { Name = "별칭" }]));
    }
}
