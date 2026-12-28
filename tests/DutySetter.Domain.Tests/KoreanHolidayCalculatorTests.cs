using DutySetter.Domain.Holidays;

namespace DutySetter.Domain.Tests;

public class KoreanHolidayCalculatorTests
{
    // Independent MMdd fixtures. Sources and publication status are in docs/dev/2.3-progress.md.
    [Theory]
    [InlineData(2024,"0101 0209 0210 0211 0301 0505 0515 0606 0815 0916 0917 0918 1003 1009 1225","0212 0506")]
    [InlineData(2025,"0101 0128 0129 0130 0301 0505 0606 0815 1003 1005 1006 1007 1009 1225","0303 0506 1008")]
    [InlineData(2026,"0101 0216 0217 0218 0301 0501 0505 0524 0606 0717 0815 0924 0925 0926 1003 1009 1225","0302 0525 0817 1005")]
    [InlineData(2027,"0101 0206 0207 0208 0301 0501 0505 0513 0606 0717 0815 0914 0915 0916 1003 1009 1225","0209 0503 0719 0816 1004 1011 1227")]
    // 2028 preliminary KASI table, 2029–30 KASI lunar dates + statutory rules.
    [InlineData(2028,"0101 0126 0127 0128 0301 0501 0502 0505 0606 0717 0815 1002 1003 1004 1009 1225","1005")]
    [InlineData(2029,"0101 0212 0213 0214 0301 0501 0505 0520 0606 0717 0815 0921 0922 0923 1003 1009 1225","0507 0521 0924")]
    [InlineData(2030,"0101 0202 0203 0204 0301 0501 0505 0509 0606 0717 0815 0911 0912 0913 1003 1009 1225","0205 0506")]
    public void CalendarDates(int year,string holidays,string substitutes)
    {
        var dates = Enumerable.Range(1,12).SelectMany(m =>
        {
            var entries=KoreanHolidayCalculator.Calculate(year,m);
            Assert.All(entries,h=>Assert.Equal((year,m),(h.Date.Year,h.Date.Month)));
            return entries;
        }).ToArray();
        Assert.Equal(dates.Length,dates.DistinctBy(h=>h.Date).Count());
        string Days(bool substitute)=>string.Join(" ",dates.Where(h=>h.Name.Contains("대체공휴일")==substitute)
            .Select(h=>h.Date.ToString("MMdd",System.Globalization.CultureInfo.InvariantCulture)));
        Assert.Equal(holidays,Days(false));
        Assert.Equal(substitutes,Days(true));
    }

    [Fact]
    public void CoincidingHolidaysKeepBothNamesAndOneSubstitute()
    {
        foreach(var (year,month,day,first,second) in new[]{(2025,5,5,"어린이날","부처님오신날"),(2028,10,3,"개천절","추석")})
        {
            var days=KoreanHolidayCalculator.Calculate(year,month);
            var same=Assert.Single(days,h=>h.Date.Day==day);
            Assert.Contains(first,same.Aliases.Append(same.Name));
            Assert.Contains(second,same.Aliases.Append(same.Name));
            Assert.Equal($"{first} · {second}",same.DisplayName());
            Assert.Single(days,h=>h.Name.Contains("대체공휴일"));
        }
        var oct=KoreanHolidayCalculator.Calculate(2025,10);
        Assert.Equal("추석",oct.Single(h=>h.Date.Day==6).Name);
        Assert.Contains("추석",oct.Single(h=>h.Date.Day==8).Name);
        Assert.Equal("성탄절",KoreanHolidayCalculator.Calculate(2027,12).First().Name);
    }

    [Theory]
    [InlineData(2012,10,2,false)]
    [InlineData(2014,9,10,true)]
    [InlineData(2015,9,29,true)]
    [InlineData(2018,5,7,true)]
    [InlineData(2019,3,4,false)]
    [InlineData(2020,8,17,false)]
    [InlineData(2021,8,16,true)]
    [InlineData(2021,10,4,true)]
    [InlineData(2021,10,11,true)]
    [InlineData(2021,12,27,false)]
    [InlineData(2022,5,9,false)]
    [InlineData(2022,12,26,false)]
    [InlineData(2023,5,29,true)]
    [InlineData(2025,5,1,false)]
    [InlineData(2026,5,1,true)]
    [InlineData(2026,7,17,true)]
    [InlineData(2026,6,3,false)]
    [InlineData(2026,9,28,false)]
    [InlineData(2027,6,7,false)]
    [InlineData(2028,1,3,false)]
    public void RuleBoundaries(int year,int month,int day,bool exists) =>
        Assert.Equal(exists,KoreanHolidayCalculator.Calculate(year,month).Any(h=>h.Date.Day==day));

    [Fact]
    public void FillingTwicePreservesUserEditsAndEarlierDecisions()
    {
        var settings=Own() with {Holidays=[
            new(new(2025,3,1),"가상 수정",HolidaySource.Statutory,[],true,false),
            new(new(2025,3,3),"가상 제외",HolidaySource.Statutory,[],true,true)]};
        Assert.Same(settings,KoreanHolidayCalculator.FillMonth(settings,2025,3));
        var next=KoreanHolidayCalculator.FillMonth(settings,2025,10);
        Assert.Same(next,KoreanHolidayCalculator.FillMonth(next,2025,10));
        Assert.Same(next,KoreanHolidayCalculator.FillMonth(next,2051,5));
        Assert.Equal(settings.Holidays,next.Holidays.Where(h=>h.Date.Month==3));
    }

    [Fact]
    public void LimitsAndLeapMonths()
    {
        Assert.Empty(KoreanHolidayCalculator.Calculate(917,1));
        Assert.Empty(KoreanHolidayCalculator.Calculate(2051,1));
        Assert.NotEmpty(KoreanHolidayCalculator.Calculate(2050,1));
        Assert.Contains(KoreanHolidayCalculator.Calculate(2023,5),h=>h.Date.Day==27 && h.Name=="부처님오신날");
        Assert.Contains(KoreanHolidayCalculator.Calculate(2028,10),h=>h.Date.Day==2 && h.Name.Contains("추석"));
        Assert.Contains(KoreanHolidayCalculator.Calculate(2022,1),h=>h.Date.Day==31 && h.Name.Contains("설날"));
    }
}
