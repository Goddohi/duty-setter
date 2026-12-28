using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using DutySetter.App.Simple;
using DutySetter.App.ViewModels;
using DutySetter.Domain.Calendar;
using DutySetter.Output;
using DutySetter.Storage;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class HolidayRoundTripTests
{
    private static async Task Open(MainWindow w, int year)
    {
        w.Navigate("Holidays");
        await w.LastNavigation;
        var offset = year - DateTime.Today.Year;
        for (var i = 0; i < Math.Abs(offset); i++)
            UiThread.Click(w, offset > 0 ? "NextYear" : "PreviousYear");
    }

    private static void Add(MainWindow w, DateOnly date, bool work)
    {
        UiThread.Find<DateInput>(w, "HolidayDate").Text = date.ToString("yyyy-MM-dd");
        UiThread.Find<TextBox>(w, "HolidayName").Text = "가상 행사";
        UiThread.Click(w, work ? "HolidayWork" : "HolidayOff");
        UiThread.Click(w, "AddHoliday");
    }

    private static async Task Save(MainWindow w)
    {
        UiThread.Click(w, "SaveSettings");
        while (w.Session.Busy) await Task.Delay(10);
        Assert.False(w.Session.Dirty, w.Session.Message);
    }

    private static string Calendar(Settings s) => JsonSerializer.Serialize(
        new { s.Holidays, s.RemovedHolidayDates, s.DateExceptions, s.IgnoreStatutoryHolidays }, JsonStore.Options);

    private static async Task SaveAndCompare(MainWindow w)
    {
        await Save(w);
        var path = Path.Combine(w.Session.Root, "configuration.json");
        var bytes = await File.ReadAllBytesAsync(path);
        var reopened = new SettingsViewModel(w.Session.Root);
        await reopened.LoadAsync();
        Assert.False(reopened.ReadOnly, reopened.Message);
        Assert.Equal(bytes, await File.ReadAllBytesAsync(path));
        Assert.Equal(Calendar(w.Session.Current), Calendar(reopened.Current));
    }

    private static async Task<(int Count, string Label)> Generate(MainWindow w, DateOnly date)
    {
        Assert.True(await w.Roster.OpenMonthAsync(date.ToString("yyyy-MM")), w.Roster.Message);
        w.Roster.SelectInitialPositions = null;
        w.Navigate("Roster");
        var page = Assert.IsType<SimpleRosterPage>(((ContentControl)w.FindName("PageHost")).Content);
        await page.Ready;
        UiThread.Click(w, "GenerateRoster");
        await MonthlyQueueUiTests.WaitForDialog(w, page);
        UiThread.Click(w, "SaveInitialPositions");
        await page.LastOperation;
        var draft = Assert.IsType<DraftRoster>(w.Roster.Draft);
        return (draft.Cells.Count(c => c.Date == date), OutputModel.Create(draft, false).Days.Single(d => d.Date == date).HolidayName);
    }

    [Theory]
    [InlineData(2026,6,3,false,false,"전국동시지방선거")]
    [InlineData(2026,5,1,true,false,"노동절")]
    [InlineData(2027,5,3,false,false,"대체공휴일(노동절)")]
    [InlineData(2026,6,3,false,true,"")]
    [InlineData(2026,5,1,true,true,"")]
    [InlineData(2026,6,4,false,false,"")]
    public Task DeletingManualEntryMatchesCopiedConfiguration(int year, int month, int day, bool work, bool removedFirst, string expected) => UiThread.Run(async () =>
    {
        var date = new DateOnly(year,month,day);
        var key = date.ToString("yyyy-MM-dd");
        var w = await Window();
        var copy = new MainWindow(UiThread.Root(), false) { ConfirmUnsavedChanges = _ => true };
        try
        {
            await Open(w, year);
            if (month == 5 && year == 2026) UiThread.Click(w, "FillHolidays");
            if (removedFirst) UiThread.Click(w, "RemoveAutoHoliday_" + key);
            Add(w, date, work);
            await SaveAndCompare(w);
            var tooltip = UiThread.Find<Button>(w, "DeleteHoliday_" + key).ToolTip as string;
            UiThread.Click(w, "DeleteHoliday_" + key);
            await Save(w);
            var before = Calendar(w.Session.Current);
            Directory.CreateDirectory(copy.Session.Root);
            File.Copy(Path.Combine(w.Session.Root, "configuration.json"), Path.Combine(copy.Session.Root, "configuration.json"));
            await copy.Session.LoadAsync();
            Assert.False(copy.Session.ReadOnly, copy.Session.Message);
            var after = Calendar(copy.Session.Current);
            var listed = w.Session.Current.Holidays.SingleOrDefault(h => h.Date == date);
            if (listed is not null)
                Assert.Equal(listed.DisplayName(), UiThread.Find<TextBlock>(w, "HolidayLabel_" + key).Text);
            var current = await Generate(w, date);
            var restarted = await Generate(copy, date);
            Assert.Equal(restarted, current);
            Assert.Equal((expected.Length == 0 ? 1 : 0, expected), current);
            Assert.Equal(before, after);
            Assert.Equal(expected, listed?.DisplayName() ?? "");
            if (expected.Length > 0)
            {
                Assert.Equal(HolidaySource.Statutory, listed!.Source);
                Assert.Contains(expected, tooltip);
            }
            Assert.Equal(removedFirst, w.Session.Current.RemovedHolidayDates?.Contains(date) == true);
        }
        finally { copy.Close(); w.Close(); }
    });

    [Fact]
    public Task EveryHolidayEditSavesTheSameCalendarAsReload() => UiThread.Run(async () =>
    {
        var w = await Window();
        try
        {
            w.Show();
            await Open(w, 2026);
            UiThread.Click(w, "FillHolidays");
            await SaveAndCompare(w);
            UiThread.Click(w, "RenameHoliday_2026-06-03");
            UiThread.Find<TextBox>(w, "EditHolidayName").Text = "가상 명칭";
            UiThread.Click(w, "SaveHolidayName");
            await SaveAndCompare(w);
            foreach (bool enabled in new[] { false, true })
            {
                var box = UiThread.Find<CheckBox>(w, "HolidayEnabled_2026-06-03");
                box.IsChecked = enabled;
                box.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                await SaveAndCompare(w);
            }
            foreach (var action in new[] { "StatutoryAllWork", "StatutoryAllHoliday", "RemoveAutoHoliday_2026-06-03" })
            {
                UiThread.Click(w, action);
                await SaveAndCompare(w);
            }
            Assert.DoesNotContain(w.Session.Current.Holidays, h => h.Date == new DateOnly(2026,6,3));
            UiThread.Click(w, "FillHolidays");
            await HolidayReviewTests.ChooseRestoration(w, 1, true);
            await SaveAndCompare(w);
            Assert.Contains(w.Session.Current.Holidays, h => h.Date == new DateOnly(2026,6,3) && h.Name == "전국동시지방선거");
            Add(w, new(2026,6,4), true);
            await SaveAndCompare(w);
            UiThread.Click(w, "DeleteHoliday_2026-06-04");
            await SaveAndCompare(w);
        }
        finally { w.Close(); }
    });
}
