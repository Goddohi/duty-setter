using System.Text.Json;
using System.Text.Json.Nodes;

namespace DutySetter.Domain.Tests;

public class StatutoryHolidayPolicyTests
{
    [Fact]
    public void OnlyStatutoryHolidaysUseTheirCalendarDay()
    {
        var settings = Own() with { Holidays =
        [
            new(D(25), "성탄절", HolidaySource.Statutory, [], false, false),
            new(D(26), "가상 창립일", HolidaySource.User, [], true, false),
            new(D(27), "가상 법정 공휴일", HolidaySource.Statutory, [], false, false)
        ] };
        var json = JsonSerializer.SerializeToNode(settings)!;
        json["IgnoreStatutoryHolidays"] = true;
        var changed = json.Deserialize<Settings>()!;
        Assert.Equal(DayClass.Weekday, DayResolver.Resolve(D(25), changed).ActualClass);
        Assert.Equal(DayClass.Holiday, DayResolver.Resolve(D(26), changed).ActualClass);
        Assert.Equal(DayClass.Sunday, DayResolver.Resolve(D(27), changed).ActualClass);
        Assert.Equal(DayClass.Holiday, DayResolver.Resolve(D(25), settings).ActualClass);
    }
}
