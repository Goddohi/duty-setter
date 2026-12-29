using System.Windows.Controls;
using DutySetter.App.ViewModels;
using DutySetter.Domain.Calendar;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class HolidayAutomationTests
{
    private static void Fill(MainWindow w, int year)
    {
        var offset = year - DateTime.Today.Year;
        for (int i = 0; i < Math.Abs(offset); i++)
            UiThread.Click(w, offset > 0 ? "NextYear" : "PreviousYear");
        UiThread.Click(w, "FillHolidays");
    }

    [Fact]
    public Task FillSelectedYearInOrderWithoutMonthPicker() => UiThread.Run(async () =>
    {
        var manual = new HolidayEntry(new(2030,5,5),"가상 기념일",HolidaySource.User,[],true,false);
        var w=await Window(Own() with { Holidays=[manual] });
        try
        {
            w.Show();
            w.Navigate("Holidays"); await w.LastNavigation;
            Fill(w,2030);
            Assert.Contains("18건",w.Session.Message);
            Assert.Throws<KeyNotFoundException>(()=>UiThread.Find<ComboBox>(w,"HolidayMonth"));
            Assert.Equal("가상 기념일",UiThread.Find<TextBlock>(w,"HolidayLabel_2030-05-05").Text);
            var first=UiThread.Find<TextBlock>(w,"HolidayLabel_2030-01-01");
            var last=UiThread.Find<TextBlock>(w,"HolidayLabel_2030-12-25");
            w.UpdateLayout();
            Assert.True(first.TranslatePoint(new(),w).Y < last.TranslatePoint(new(),w).Y);
            Assert.True(await w.Session.SaveAsync(),w.Session.Message);
            Assert.DoesNotContain(w.Session.Current.Holidays,h=>h.Date.Year is 2029 or 2031);
            Assert.Equal(19,w.Session.Current.Holidays.Count(h=>h.Date.Year==2030));
            UiThread.Click(w,"FillHolidays");
            Assert.False(w.Session.Dirty);
            Assert.Contains("0건",w.Session.Message);
        }
        finally { w.Close(); }
    });

    [Theory]
    [InlineData(2028,false)]
    [InlineData(2050,false)]
    [InlineData(2051,true)]
    public Task OnlyUnsupportedYearsShowTheLunarNotice(int year,bool unsupported) => UiThread.Run(async () =>
    {
        var w=await Window();
        try
        {
            w.Navigate("Holidays");await w.LastNavigation;
            Fill(w,year);
            if(unsupported)
            {
                Assert.Contains("직접 추가",UiThread.Find<TextBlock>(w,"LunarRangeNotice").Text);
                Assert.False(w.Session.Dirty);
            }
            else
            {
                Assert.Throws<KeyNotFoundException>(()=>UiThread.Find<TextBlock>(w,"LunarRangeNotice"));
                Assert.Contains("건",w.Session.Message);
            }
        }
        finally {w.Close();}
    });

    [Fact]
    public Task NewRosterAddsOnlyMissingDatesAndKeepsManualOverrides() => UiThread.Run(async () =>
    {
        var manual = new HolidayEntry(new(2029,5,5), "가상 기념일", HolidaySource.User, [], true, false);
        var w = await Window(Own() with { Holidays = [manual], DateExceptions = [new(new(2029,5,20), DateExceptionKind.Off, [], [])] });
        try
        {
            await Create(w.Roster, OwnPositions, "2029-05");
            var s = w.Roster.Draft!.Snapshot.Settings;
            Assert.Contains(s.Holidays, h => h.Date == new DateOnly(2029,5,7) && h.Source == HolidaySource.Statutory);
            Assert.Contains(s.Holidays, h => h.Date == manual.Date && h.Name == manual.Name && h.Source == HolidaySource.User);
            Assert.DoesNotContain(s.Holidays, h => h.Date == new DateOnly(2029,5,20));
            Assert.DoesNotContain(s.Holidays, h => h.Date.Year == 2029 && h.Date.Month != 5);
            Assert.DoesNotContain(w.Roster.Draft.Cells, c => c.Date == new DateOnly(2029,5,7));
            var reopened = new SettingsViewModel(w.Session.Root);
            await reopened.LoadAsync();
            Assert.Contains(reopened.Current.Holidays, h => h.Date == new DateOnly(2029,5,7));
        }
        finally { w.Close(); }
    });

    [Fact]
    public Task RenameAndRemovalSurviveReloadBulkFillAndGeneration() => UiThread.Run(async () =>
    {
        var w = await Window();
        try
        {
            w.Show();
            w.Navigate("Holidays"); await w.LastNavigation;
            Fill(w,2029);
            Assert.Contains("20건",w.Session.Message);
            Assert.Equal("공휴일",Assert.IsType<TextBlock>(UiThread.Find<Border>(w,"HolidayKind_2029-05-05").Child).Text);
            UiThread.Click(w,"RenameHoliday_2029-05-05");
            UiThread.Find<TextBox>(w,"EditHolidayName").Text="가상 이름";
            UiThread.Click(w,"SaveHolidayName");
            UiThread.Click(w,"RemoveAutoHoliday_2029-05-07");
            Assert.True(await w.Session.SaveAsync(),w.Session.Message);
            await w.Session.LoadAsync();
            w.Navigate("Workers"); await w.LastNavigation;
            w.Navigate("Holidays"); await w.LastNavigation;
            Fill(w,2029);
            await HolidayReviewTests.ChooseRestoration(w, 1, false);
            Assert.Contains("0건",w.Session.Message);
            Assert.False(w.Session.Dirty);
            UiThread.Click(w,"StatutoryAllHoliday");
            Assert.Equal("가상 이름",UiThread.Find<TextBlock>(w,"HolidayLabel_2029-05-05").Text);
            Assert.Throws<KeyNotFoundException>(()=>UiThread.Find<TextBlock>(w,"HolidayLabel_2029-05-07"));
            Assert.True(await w.Session.SaveAsync(),w.Session.Message);
            await Create(w.Roster,OwnPositions,"2029-05");
            Assert.Contains(w.Roster.Draft!.Cells,c=>c.Date==new DateOnly(2029,5,7));
            Assert.DoesNotContain(new DateOnly(2029,5,7),DayResolver.HolidayDates(w.Roster.Draft.Snapshot.Settings));
        }
        finally { w.Close(); }
    });

    [Fact]
    public Task TwoNamesOnOneDateInHolidayListRosterAndOutput() => UiThread.Run(async () =>
    {
        var w=await Window();
        try
        {
            w.Show();
            await Create(w.Roster,OwnPositions,"2025-05");
            const string names="어린이날 · 부처님오신날";
            var model=DutySetter.Output.OutputModel.Create(w.Roster.Draft!,false);
            Assert.Equal(names,model.Days.Single(d=>d.Date.Day==5).HolidayName);
            Assert.Contains("대체공휴일",model.Days.Single(d=>d.Date.Day==6).HolidayName);
            w.Navigate("Roster"); await w.LastNavigation;
            UiThread.Click(w,"ListView");
            Assert.Equal(names,UiThread.Find<TextBlock>(w,"ListHolidayName_2025-05-05").Text);
            w.Navigate("Holidays"); await w.LastNavigation;
            Fill(w,2025);
            Assert.True(w.Session.Dirty);
            Assert.Equal(names,UiThread.Find<TextBlock>(w,"HolidayLabel_2025-05-05").Text);
        }
        finally {w.Close();}
    });

    [Fact]
    public Task OldSettingsAndRemovedBuiltInSurviveRestart() => UiThread.Run(async () =>
    {
        var disabled = new HolidayEntry(new(2026,3,1),"가상 제외일",HolidaySource.Statutory,[],true,true);
        var manual = new HolidayEntry(new(2026,3,2),"가상 지정일",HolidaySource.User,[],true,false);
        var w=await Window(Own() with { Holidays=[disabled,manual] });
        try
        {
            var path=Path.Combine(w.Session.Root,"configuration.json");
            Assert.DoesNotContain("removedHolidayDates",await File.ReadAllTextAsync(path));
            await w.Session.LoadAsync();
            Assert.False(w.Session.ReadOnly);
            w.Navigate("Holidays"); await w.LastNavigation;
            Fill(w,2026);
            Assert.Contains("2건",w.Session.Message);
            UiThread.Click(w,"RemoveAutoHoliday_2026-12-25");
            Assert.True(await w.Session.SaveAsync(),w.Session.Message);
            var reopened=new SettingsViewModel(w.Session.Root);
            await reopened.LoadAsync();
            Assert.False(reopened.ReadOnly);
            Assert.Contains(reopened.Current.Holidays,h=>h.Date==disabled.Date && h.UserDeleted && h.Name==disabled.Name);
            Assert.Contains(reopened.Current.Holidays,h=>h.Date==manual.Date && h.Name==manual.Name && h.Source==HolidaySource.User);
            Assert.DoesNotContain(reopened.Current.Holidays,h=>h.Date==D(25));
            Assert.Contains(D(25),reopened.Current.RemovedHolidayDates!);
            Assert.Same(reopened.Current,DutySetter.Domain.Holidays.KoreanHolidayCalculator.FillMonth(reopened.Current,2026,12));
        }
        finally { w.Close(); }
    });

    [Fact]
    public Task ConcurrentManualHolidayPreventsStaleAutomaticSave() => UiThread.Run(async () =>
    {
        var w=await Window();
        try
        {
            Assert.True(await w.Roster.OpenMonthAsync("2029-02"));
            Assert.True(w.Roster.AcceptPositions(OwnPositions));
            var other=new SettingsViewModel(w.Session.Root);
            await other.LoadAsync();
            var manual=new HolidayEntry(new(2029,2,13),"가상 회사 휴일",HolidaySource.User,[],true,false);
            Assert.True(other.Change(other.Current with { Holidays=other.Current.Holidays.Append(manual).ToArray() }));
            Assert.True(await other.SaveAsync());
            var path=Path.Combine(w.Session.Root,"configuration.json");
            var saved=await File.ReadAllBytesAsync(path);
            Assert.False(await w.Roster.GenerateAsync());
            Assert.Equal(saved,await File.ReadAllBytesAsync(path));
            Assert.False(File.Exists(Path.Combine(w.Session.Root,"drafts","2029-02.json")));
        }
        finally { w.Close(); }
    });

    [Fact]
    public Task ConfirmedMonthIsSkippedEvenIfSettingsHaveNoHolidaysForIt() => UiThread.Run(async () =>
    {
        var w=await Window();
        try
        {
            await Create(w.Roster,OwnPositions,"2029-02");
            w.Roster.Confirm=_=>true;
            Assert.True(await w.Roster.ConfirmAsync(),w.Roster.Message);
            var path=Path.Combine(w.Session.Root,"confirmed","2029-02.json");
            var bytes=await File.ReadAllBytesAsync(path);
            var s=w.Session.Current;
            Assert.True(w.Session.Change(s with {Holidays=s.Holidays.Where(h=>h.Date.Year!=2029).ToArray()}));
            Assert.True(await w.Session.SaveAsync());
            w.Navigate("Holidays");await w.LastNavigation;
            Fill(w,2029);
            Assert.Contains("확정",w.Session.Message);
            Assert.Contains("17건",w.Session.Message);
            Assert.True(await w.Session.SaveAsync());
            var added=w.Session.Current.Holidays.Where(h=>h.Date.Year==2029).ToArray();
            Assert.Equal(17,added.Length);
            Assert.DoesNotContain(added,h=>h.Date.Month==2);
            Assert.Equal(1,added[0].Date.Month);
            Assert.Equal(12,added[^1].Date.Month);
            Assert.Equal(bytes,await File.ReadAllBytesAsync(path));
        }
        finally {w.Close();}
    });
}
