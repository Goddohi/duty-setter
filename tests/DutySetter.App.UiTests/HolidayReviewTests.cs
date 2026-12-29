using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using DutySetter.App.Simple;
using DutySetter.Domain.Calendar;
using DutySetter.Domain.Holidays;
using DutySetter.Output;
using DutySetter.Storage;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class HolidayReviewTests
{
    private static async Task Holidays(MainWindow w, int year, bool fill)
    {
        w.Navigate("Holidays");
        await w.LastNavigation;
        int offset = year - DateTime.Today.Year;
        for (int i = 0; i < Math.Abs(offset); i++)
            UiThread.Click(w, offset > 0 ? "NextYear" : "PreviousYear");
        if (fill) UiThread.Click(w, "FillHolidays");
    }

    internal static async Task ChooseRestoration(MainWindow w, int count, bool restore)
    {
        Assert.True(AppModal.IsOpen(w));
        Assert.Equal($"지운 공휴일 {count}건도 다시 넣을까요?", UiThread.Find<TextBlock>(w, "ModalTitle").Text);
        Assert.Equal("다시 넣기", UiThread.Find<Button>(w, "ModalConfirm").Content);
        Assert.Equal("빼고 채우기", UiThread.Find<Button>(w, "ModalDiscard").Content);
        UiThread.Click(w, restore ? "ModalConfirm" : "ModalDiscard");
        for (int i = 0; i < 100 && AppModal.IsOpen(w); i++) await Task.Delay(10);
        Assert.False(AppModal.IsOpen(w));
        await Task.Yield();
    }

    [Fact]
    public Task ExplicitFillCanRestoreAllDeleted2027HolidaysAndExplainsZero() => UiThread.Run(async () =>
    {
        var w = await Window();
        try
        {
            await Holidays(w, 2027, true);
            Assert.False(AppModal.IsOpen(w));
            var days = w.Session.Current.Holidays.Where(h => h.Date.Year == 2027).Select(h => h.Date).ToArray();
            Assert.Equal(24, days.Length);
            foreach (var day in days) UiThread.Click(w, $"RemoveAutoHoliday_{day:yyyy-MM-dd}");
            Assert.True(await w.Session.SaveAsync(), w.Session.Message);
            await w.Session.LoadAsync();
            Assert.DoesNotContain(w.Session.Current.Holidays, h => h.Date.Year == 2027);
            w.Navigate("Workers"); await w.LastNavigation;
            await Holidays(w, 2027, true);
            await ChooseRestoration(w, days.Length, false);
            Assert.Contains("0건", w.Session.Message);
            Assert.Contains("지운 공휴일", w.Session.Message);
            Assert.False(w.Session.Dirty);
            UiThread.Click(w, "FillHolidays");
            await ChooseRestoration(w, days.Length, true);
            Assert.Contains("24건", w.Session.Message);
            Assert.True(await w.Session.SaveAsync(), w.Session.Message);
            await w.Session.LoadAsync();
            Assert.Empty(w.Session.Current.RemovedHolidayDates ?? []);
            Assert.Equal(days, w.Session.Current.Holidays.Where(h => h.Date.Year == 2027).Select(h => h.Date));
            UiThread.Click(w, "FillHolidays");
            Assert.False(AppModal.IsOpen(w));
            Assert.Contains("0건", w.Session.Message);
            Assert.Contains("이미 모두", w.Session.Message);
            Assert.False(w.Session.Dirty);
        }
        finally { w.Close(); }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ExplicitFillRespectsConfirmedManualAndOtherYears(bool restore) => UiThread.Run(async () =>
    {
        var w = await Window();
        try
        {
            await Create(w.Roster, OwnPositions, "2029-02");
            w.Roster.Confirm = _ => true;
            Assert.True(await w.Roster.ConfirmAsync(), w.Roster.Message);
            var path = Path.Combine(w.Session.Root, "confirmed", "2029-02.json");
            var original = await File.ReadAllBytesAsync(path);
            DateOnly confirmed = new(2029,2,13), other = new(2030,1,1), missing = new(2029,5,7);
            var manual = new HolidayEntry(new(2029,5,5), "가상 기념일", HolidaySource.User, [], true, false);
            var s = w.Session.Current;
            Assert.True(w.Session.Change(s with
            {
                Holidays = s.Holidays.Where(h => h.Date.Year != 2029).Append(manual).ToArray(),
                RemovedHolidayDates = [confirmed, manual.Date, missing, other]
            }));
            Assert.True(await w.Session.SaveAsync(), w.Session.Message);
            await Holidays(w, 2029, true);
            await ChooseRestoration(w, 1, restore);
            Assert.True(await w.Session.SaveAsync(), w.Session.Message);
            await w.Session.LoadAsync();
            var saved = w.Session.Current;
            Assert.Equal(restore, saved.Holidays.Any(h => h.Date == missing));
            Assert.Equal(!restore, saved.RemovedHolidayDates!.Contains(missing));
            Assert.All(new[] { confirmed, manual.Date, other }, d => Assert.Contains(d, saved.RemovedHolidayDates!));
            Assert.DoesNotContain(saved.Holidays, h => h.Date == confirmed);
            Assert.Contains(saved.Holidays, h => h.Date == manual.Date && h.Source == HolidaySource.User && h.Name == manual.Name);
            Assert.Contains(saved.Holidays, h => h.Date == new DateOnly(2029,1,1));
            Assert.Equal(original, await File.ReadAllBytesAsync(path));
            if (restore)
            {
                UiThread.Click(w, "FillHolidays");
                Assert.False(AppModal.IsOpen(w));
                Assert.Contains("0건", w.Session.Message);
                Assert.Contains("확정", w.Session.Message);
            }
        }
        finally { w.Close(); }
    });

    [Fact]
    public Task NewRosterAndBulkNeverRestoreDeletedDateWithoutExplicitChoice() => UiThread.Run(async () =>
    {
        var w = await Window();
        try
        {
            await Holidays(w, 2026, true);
            UiThread.Click(w, "RemoveAutoHoliday_2026-05-01");
            UiThread.Click(w, "StatutoryAllHoliday");
            Assert.False(AppModal.IsOpen(w));
            Assert.True(await w.Session.SaveAsync(), w.Session.Message);
            await Create(w.Roster, OwnPositions, "2026-05");
            var removed = new DateOnly(2026,5,1);
            Assert.Contains(removed, w.Roster.Draft!.Snapshot.Settings.RemovedHolidayDates!);
            Assert.Contains(w.Roster.Draft.Cells, c => c.Date == removed);
            Assert.DoesNotContain(w.Roster.Draft.Snapshot.Settings.Holidays, h => h.Date == removed);
        }
        finally { w.Close(); }
    });

    private static string Badge(MainWindow w, DateOnly date) =>
        Assert.IsType<TextBlock>(UiThread.Find<Border>(w, $"HolidayKind_{date:yyyy-MM-dd}").Child).Text;

    [Theory]
    [InlineData(2027)] // Built-in
    [InlineData(2026)] // Calculated
    public Task OneHolidayKindAcrossEditBulkReloadOutputAndRemoval(int year) => UiThread.Run(async () =>
    {
        var date = new DateOnly(year,5,1);
        var other = new DateOnly(year,5,4);
        var manual = new HolidayEntry(other, "가상 휴일", HolidaySource.User, [], true, false);
        var w = await Window(Own() with { Holidays = [manual] });
        try
        {
            w.Show();
            await Holidays(w, year, true);
            var key = date.ToString("yyyy-MM-dd");
            var kind = Badge(w, date);
            Assert.Equal("직접 추가", Badge(w, other));
            Assert.True(UiThread.Find<CheckBox>(w, "HolidayEnabled_" + key).IsChecked);
            UiThread.Click(w, "RenameHoliday_" + key);
            UiThread.Find<TextBox>(w, "EditHolidayName").Text = "가상 노동절";
            UiThread.Click(w, "SaveHolidayName");
            UiThread.Click(w, "StatutoryAllWork");
            Assert.False(UiThread.Find<CheckBox>(w, "HolidayEnabled_" + key).IsChecked);
            UiThread.Click(w, "StatutoryAllHoliday");
            Assert.True(UiThread.Find<CheckBox>(w, "HolidayEnabled_" + key).IsChecked);
            Assert.Equal("공휴일", Badge(w, date));
            Assert.True(await w.Session.SaveAsync(), w.Session.Message);
            await w.Session.LoadAsync();
            await Create(w.Roster, OwnPositions, date.ToString("yyyy-MM"));
            var output = OutputModel.Create(w.Roster.Draft!, false);
            Assert.Equal("가상 노동절", output.Days.Single(d => d.Date == date).HolidayName);
            UiThread.Click(w, "RemoveAutoHoliday_" + key);
            UiThread.Click(w, "FillHolidays");
            await ChooseRestoration(w, 1, false);
            Assert.True(await w.Session.SaveAsync(), w.Session.Message);
            await w.Session.LoadAsync();
            Assert.DoesNotContain(w.Session.Current.Holidays, h => h.Date == date);
            Assert.Contains(date, w.Session.Current.RemovedHolidayDates!);
            Assert.Equal("공휴일", kind);
        }
        finally { w.Close(); }
    });

    [Fact]
    public Task LaborDayAndSubstituteStayEnabledUntilUnchecked() => UiThread.Run(async () =>
    {
        var w = await Window();
        try
        {
            var dates = new[] { new DateOnly(2027,5,1), new DateOnly(2027,5,3) };
            await Holidays(w, 2027, true);
            foreach (var date in dates)
            {
                Assert.False(Assert.Single(KoreanHolidayCalculator.Calculate(2027,5), h => h.Date == date).UserDeleted);
                var box = UiThread.Find<CheckBox>(w, $"HolidayEnabled_{date:yyyy-MM-dd}");
                Assert.True(box.IsChecked);
                box.IsChecked = false;
                box.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            }
            Assert.True(await w.Session.SaveAsync(), w.Session.Message);
            await w.Session.LoadAsync();
            w.Navigate("Workers"); await w.LastNavigation;
            await Holidays(w, 2027, true);
            foreach (var date in dates)
            {
                Assert.False(UiThread.Find<CheckBox>(w, $"HolidayEnabled_{date:yyyy-MM-dd}").IsChecked);
                Assert.Equal("#FF8D99AB", UiThread.Find<TextBlock>(w, $"HolidayLabel_{date:yyyy-MM-dd}").Foreground.ToString());
                Assert.Equal("공휴일", Badge(w, date));
            }
            Assert.True(UiThread.Find<CheckBox>(w, "HolidayEnabled_2027-01-01").IsChecked);
            Assert.Equal("공휴일", Badge(w, new(2027,1,1)));
        }
        finally { w.Close(); }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task DuplicateConfigurationHolidaysKeepBothNameAndDisabledFlag(bool reversed) => UiThread.Run(async () =>
    {
        var w = await Window();
        try
        {
            var path = Path.Combine(w.Session.Root, "configuration.json");
            var original = JsonSerializer.Deserialize<RosterSnapshot>(await File.ReadAllBytesAsync(path), JsonStore.Options)!;
            var date = new DateOnly(2027,5,1);
            var automatic = KoreanHolidayCalculator.Calculate(2027,5).Single(h => h.Date == date);
            var duplicates = new[] { automatic with { Name = "가상 명칭", UserModified = true, NameModified = true },
                automatic.WithUsage(false) };
            var data = original with { Settings = original.Settings with
            {
                Holidays = original.Settings.Holidays.Concat(reversed ? duplicates.Reverse() : duplicates).ToArray()
            }};
            var bytes = JsonSerializer.SerializeToUtf8Bytes(data, JsonStore.Options);
            await File.WriteAllBytesAsync(path, bytes);
            await w.Session.LoadAsync();
            Assert.False(w.Session.ReadOnly, w.Session.Message);
            Assert.Equal(bytes, await File.ReadAllBytesAsync(path));
            var saved = Assert.Single(w.Session.Current.Holidays, h => h.Date == date);
            Assert.True(saved.UserDeleted);
            Assert.Equal("가상 명칭", saved.DisplayName());
            Assert.Contains("노동절", saved.Aliases);
            await Holidays(w, 2027, true);
            Assert.Equal("공휴일", Badge(w, date));
            Assert.False(UiThread.Find<CheckBox>(w, "HolidayEnabled_2027-05-01").IsChecked);
            UiThread.Click(w, "StatutoryAllHoliday");
            Assert.True(await w.Session.SaveAsync(), w.Session.Message);
            var stored = JsonSerializer.Deserialize<RosterSnapshot>(await File.ReadAllBytesAsync(path), JsonStore.Options)!;
            var restored = Assert.Single(stored.Settings.Holidays, h => h.Date == date);
            Assert.False(restored.UserDeleted);
            Assert.Equal("가상 명칭", restored.DisplayName());
        }
        finally { w.Close(); }
    });

    [Theory]
    [InlineData(2026,7,17,false,false)]
    [InlineData(2026,7,17,false,true)]
    [InlineData(2029,2,13,true,false)]
    [InlineData(2029,2,13,true,true)]
    public Task BulkPreservesPendingManualDateAndAppliesToOtherHolidays(int year, int month, int day, bool work, bool useHolidays) => UiThread.Run(async () =>
    {
        var w = await Window();
        try
        {
            await Holidays(w, year, false);
            var date = new DateOnly(year,month,day);
            var label = work ? "가상 추가 근무" : "가상 행사";
            Assert.DoesNotContain(w.Session.Current.Holidays, h => h.Date == date);
            UiThread.Find<DateInput>(w, "HolidayDate").Text = date.ToString("yyyy-MM-dd");
            UiThread.Find<TextBox>(w, "HolidayName").Text = label;
            if (work) UiThread.Click(w, "HolidayWork");
            UiThread.Click(w, useHolidays ? "StatutoryAllHoliday" : "StatutoryAllWork");
            Assert.True(UiThread.Find<Button>(w, "SaveSettings").IsEnabled);
            UiThread.Click(w, "SaveSettings");
            while (w.Session.Busy) await Task.Delay(10);
            Assert.False(w.Session.Dirty, w.Session.Message);
            await w.Session.LoadAsync();

            var saved = w.Session.Current;
            var manual = Assert.Single(saved.Holidays, h => h.Date == date);
            Assert.Equal(HolidaySource.User, manual.Source);
            Assert.Equal(label, manual.DisplayName());
            Assert.Equal(work, manual.UserDeleted);
            Assert.Equal(work, DayResolver.Resolve(date, saved).Working);
            foreach (var other in KoreanHolidayCalculator.Calculate(year,month).Where(h => h.Date != date)
                .Concat(KoreanHolidayCalculator.Calculate(year,5)))
            {
                var entry = Assert.Single(saved.Holidays, h => h.Date == other.Date);
                Assert.Equal(HolidaySource.Statutory, entry.Source);
                Assert.Equal(!useHolidays, entry.UserDeleted);
            }
            await Create(w.Roster, OwnPositions, date.ToString("yyyy-MM"));
            Assert.Equal(work, w.Roster.Draft!.Cells.Any(c => c.Date == date));
            Assert.Equal(label, Assert.Single(w.Roster.Draft.Snapshot.Settings.Holidays, h => h.Date == date).DisplayName());
        }
        finally { w.Close(); }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task DirectEntryAfterFillKeepsOriginalNameAsAlias(bool work) => UiThread.Run(async () =>
    {
        var w = await Window();
        try
        {
            await Holidays(w, 2029, true);
            var date = new DateOnly(2029,2,13);
            UiThread.Find<DateInput>(w, "HolidayDate").Text = "20290213";
            UiThread.Find<TextBox>(w, "HolidayName").Text = "가상 지정일";
            if (work) UiThread.Click(w, "HolidayWork");
            UiThread.Click(w, "AddHoliday");
            Assert.Equal("가상 지정일", UiThread.Find<TextBlock>(w, "HolidayLabel_2029-02-13").Text);
            UiThread.Click(w, work ? "StatutoryAllHoliday" : "StatutoryAllWork");
            Assert.True(await w.Session.SaveAsync(), w.Session.Message);
            await w.Session.LoadAsync();
            var entry = Assert.Single(w.Session.Current.Holidays, h => h.Date == date);
            Assert.Equal(HolidaySource.User, entry.Source);
            Assert.Equal("가상 지정일", entry.DisplayName());
            Assert.Contains("설날", entry.Aliases);
            Assert.Equal(work, DayResolver.Resolve(date, w.Session.Current).Working);
        }
        finally { w.Close(); }
    });

    [Fact]
    public Task IncompleteDateDoesNotPartiallyApplyBulkAndCanBeRetried() => UiThread.Run(async () =>
    {
        var w = await Window();
        try
        {
            await Holidays(w, 2026, false);
            var date = UiThread.Find<DateInput>(w, "HolidayDate");
            date.Text = "2026-07-";
            var name = UiThread.Find<TextBox>(w, "HolidayName");
            name.Text = "가상 행사";
            UiThread.Click(w, "StatutoryAllWork");
            Assert.Equal("2026-07-", date.Text);
            Assert.Equal("가상 행사", name.Text);
            Assert.True(UiThread.Find<CheckBox>(w, "HolidayEnabled_2026-12-25").IsChecked);
            date.Text = "2026-07-17";
            UiThread.Click(w, "StatutoryAllWork");
            Assert.True(await w.Session.SaveAsync(), w.Session.Message);
            Assert.Equal("가상 행사", Assert.Single(w.Session.Current.Holidays, h => h.Date == new DateOnly(2026,7,17)).Name);
            Assert.True(Assert.Single(w.Session.Current.Holidays, h => h.Date == D(25)).UserDeleted);
        }
        finally { w.Close(); }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task BulkWorkBeforeFirstRosterIncludesMissingHolidays(bool fill) => UiThread.Run(async () =>
    {
        var w = await Window();
        try
        {
            await Holidays(w, 2026, fill);
            UiThread.Click(w, "StatutoryAllWork");
            Assert.True(await w.Session.SaveAsync(), w.Session.Message);
            await w.Session.LoadAsync();
            await Create(w.Roster, OwnPositions, "2026-05");
            var draft = w.Roster.Draft!;
            Assert.Equal(I("A"), Assert.Single(draft.Cells, c => c.Date == new DateOnly(2026,5,1)).WorkerId);
            var disabled = draft.Snapshot.Settings.Holidays.Where(h => h.UserDeleted).Select(h => h.Date).ToHashSet();
            for (int month = 1; month <= 12; month++)
                Assert.All(KoreanHolidayCalculator.Calculate(2026,month), h => Assert.Contains(h.Date, disabled));
        }
        finally { w.Close(); }
    });

    [Fact]
    public Task BulkKeepsConfirmedMonthManualAndRemovedDates() => UiThread.Run(async () =>
    {
        var manual = new HolidayEntry(new(2026,7,17), "가상 기념일", HolidaySource.User, [], true, false);
        var w = await Window(Own() with { Holidays = [manual] });
        try
        {
            await Create(w.Roster, OwnPositions, "2026-05");
            w.Roster.Confirm = _ => true;
            Assert.True(await w.Roster.ConfirmAsync(), w.Roster.Message);
            var path = Path.Combine(w.Session.Root, "confirmed", "2026-05.json");
            var before = await File.ReadAllBytesAsync(path);
            var may = w.Session.Current.Holidays.Where(h => h.Date is { Year: 2026, Month: 5 }).ToArray();
            await Holidays(w, 2026, false);
            UiThread.Click(w, "RemoveAutoHoliday_2026-12-25");
            UiThread.Click(w, "StatutoryAllWork");
            Assert.True(await w.Session.SaveAsync(), w.Session.Message);
            Assert.Equal(before, await File.ReadAllBytesAsync(path));
            Assert.Equal(may, w.Session.Current.Holidays.Where(h => h.Date is { Year: 2026, Month: 5 }));
            Assert.Contains(w.Session.Current.Holidays, h => h.Date == manual.Date && h.Name == manual.Name && !h.UserDeleted);
            Assert.DoesNotContain(w.Session.Current.Holidays, h => h.Date == D(25));
            Assert.Contains(D(25), w.Session.Current.RemovedHolidayDates!);
        }
        finally { w.Close(); }
    });

    private static Settings MayStarters(bool all) => Own() with
    {
        Workers = Own().Workers.Select(p => p with
        {
            EmploymentStart = all || p.Id == I("A") ? new DateOnly(2026,5,2) : p.EmploymentStart,
            AvailableDays = all && p.Id == I("A") ? Enum.GetValues<DayOfWeek>().Except([DayOfWeek.Sunday]).ToArray() : null
        }).ToArray()
    };

    private static async Task<SimpleRosterPage> MayRoster(MainWindow w)
    {
        Assert.True(await w.Roster.OpenMonthAsync("2026-05"), w.Roster.Message);
        w.Navigate("Roster");
        var page = Assert.IsType<SimpleRosterPage>(((ContentControl)w.FindName("PageHost")).Content);
        await page.Ready;
        return page;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task InitialDialogAndFirstWeekdayAgreeAfterCancelAndRetry(bool fill) => UiThread.Run(async () =>
    {
        var w = await Window(MayStarters(false));
        w.Roster.SelectInitialPositions = null;
        try
        {
            if (fill)
            {
                await Holidays(w, 2026, true);
                Assert.True(await w.Session.SaveAsync(), w.Session.Message);
            }
            var page = await MayRoster(w);
            var card = UiThread.Find<TextBlock>(w, "NextTurn_" + I("week")).Text;
            var path = Path.Combine(w.Session.Root, "configuration.json");
            var before = await File.ReadAllBytesAsync(path);
            UiThread.Click(w, "GenerateRoster");
            await MonthlyQueueUiTests.WaitForDialog(w, page);
            UiThread.Click(w, "ModalCancel");
            await page.LastOperation;
            Assert.Null(w.Roster.Draft);
            Assert.Equal(before, await File.ReadAllBytesAsync(path));
            Assert.Equal(fill, DayResolver.HolidayDates(w.Session.Current).Contains(new(2026,5,1)));
            UiThread.Click(w, "GenerateRoster");
            await MonthlyQueueUiTests.WaitForDialog(w, page);
            var selected = UiThread.Find<ComboBox>(w, "InitialNext_" + I("week")).SelectedValue;
            UiThread.Click(w, "SaveInitialPositions");
            await page.LastOperation;
            var first = w.Roster.Draft!.Cells.Where(c => c.TrackId == I("week")).MinBy(c => c.Date)!;
            Assert.Equal(new DateOnly(2026,5,4), first.Date);
            Assert.Equal(I("A"), first.WorkerId);
            Assert.Equal(first.WorkerId, selected);
            Assert.Contains("A부터", card);
        }
        finally
        {
            if (AppModal.IsOpen(w)) UiThread.Click(w, "ModalCancel");
            w.Close();
        }
    });

    [Fact]
    public Task PreflightAndRecommendationSkipLaborDayBeforeGeneration() => UiThread.Run(async () =>
    {
        var w = await Window(MayStarters(true));
        try
        {
            StartPositions? recommended = null;
            w.Roster.SelectInitialPositions = p => Task.FromResult<StartPositions?>(recommended = p);
            var page = await MayRoster(w);
            UiThread.Click(w, "GenerateRoster");
            await page.LastOperation;
            Assert.Throws<KeyNotFoundException>(() => UiThread.Find<Button>(w, "ContinueAfterPreflight"));
            Assert.Equal(I("A"), recommended!.QueueNext[I("week")]);
            Assert.DoesNotContain(w.Roster.Draft!.Cells, c => c.Date.Day == 1);
            Assert.Equal(I("A"), Assert.Single(w.Roster.Draft.Cells, c => c.Date.Day == 4).WorkerId);
        }
        finally { w.Close(); }
    });

    [Fact]
    public Task ExplicitRenameCanKeepJustOneOfTheTwoNames() => UiThread.Run(async () =>
    {
        var w = await Window();
        try
        {
            w.Show();
            await Holidays(w, 2028, true);
            UiThread.Click(w, "StatutoryAllWork");
            UiThread.Click(w, "RenameHoliday_2028-10-03");
            UiThread.Find<TextBox>(w, "EditHolidayName").Text = "개천절";
            UiThread.Click(w, "SaveHolidayName");
            UiThread.Click(w, "StatutoryAllWork");
            UiThread.Click(w, "StatutoryAllHoliday");
            Assert.True(await w.Session.SaveAsync(), w.Session.Message);
            await w.Session.LoadAsync();
            await Create(w.Roster, OwnPositions, "2028-10");
            var output = OutputModel.Create(w.Roster.Draft!, false);
            Assert.Equal("개천절", output.Days.Single(d => d.Date.Day == 3).HolidayName);
        }
        finally { w.Close(); }
    });

    [Theory]
    [InlineData(2025,5,5,false,"어린이날 · 부처님오신날")]
    [InlineData(2028,10,3,true,"개천절 · 추석")]
    public Task TogglePreservesBothNamesThroughReloadAndOutput(int year, int month, int day, bool bulk, string names) => UiThread.Run(async () =>
    {
        var w = await Window();
        try
        {
            var date = new DateOnly(year,month,day);
            await Holidays(w, year, true);
            string Label() => UiThread.Find<TextBlock>(w, $"HolidayLabel_{date:yyyy-MM-dd}").Text;
            Assert.Equal(names, Label());
            foreach (bool enabled in new[] { false, true })
            {
                if (bulk) UiThread.Click(w, enabled ? "StatutoryAllHoliday" : "StatutoryAllWork");
                else
                {
                    var box = UiThread.Find<CheckBox>(w, $"HolidayEnabled_{date:yyyy-MM-dd}");
                    box.IsChecked = enabled;
                    box.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                }
                Assert.Equal(names, Label());
            }
            Assert.True(await w.Session.SaveAsync(), w.Session.Message);
            await w.Session.LoadAsync();
            await Create(w.Roster, OwnPositions, date.ToString("yyyy-MM"));
            var output = OutputModel.Create(w.Roster.Draft!, false);
            Assert.Equal(names, output.Days.Single(d => d.Date == date).HolidayName);
        }
        finally { w.Close(); }
    });
}
