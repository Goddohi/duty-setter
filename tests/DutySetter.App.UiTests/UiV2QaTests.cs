using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using DutySetter.App.Simple;
using DutySetter.App.ViewModels;
using DutySetter.App.Views;
using DutySetter.Storage;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class UiV2QaTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Review01_RecoveryActionReopensRequestedMonth(bool keepPriorDraft) => UiThread.Run(async () =>
    {
        var w = await Window(Own() with { Carry = CarryMode.Equalize });
        try
        {
            await Create(w.Roster, OwnPositions);
            Assert.True(await w.Roster.ConfirmAsync());
            await Create(w.Roster, month: "2027-01");
            Assert.True(await w.Roster.ConfirmAsync());
            var restart = new RosterViewModel(w.Session) { Confirm = _ => true };
            if (keepPriorDraft) Assert.True(await restart.OpenMonthAsync("2026-12"));
            await new JsonStore(w.Session.Root).SaveAsync("maintenance/recalculate.json", new { SchemaVersion = 1, FromMonth = "2026-12" });
            using (var locked = File.Open(Path.Combine(w.Session.Root, "confirmed/2027-01.json.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                Assert.False(await restart.OpenMonthAsync("2027-01"));
            var page = new SimpleRosterPage(restart, w.Session);
            var retry = UiThread.Find<Button>(page, "RetryRecalculation");
            Assert.True(retry.IsEnabled);
            Assert.Equal(Visibility.Visible, retry.Visibility);
            Assert.Contains("복구 재시도", UiThread.Find<TextBlock>(page, "RosterLoadMessage").Text);
            UiThread.Click(page, "RetryRecalculation");
            await page.LastOperation;
            Assert.Equal("2027-01", restart.YearMonth);
            Assert.NotNull(restart.Confirmed);
            Assert.False(restart.RecalculationRequired);
        }
        finally { w.Close(); }
    });

    [Theory]
    [InlineData(false, "RosterNeedsWorkers", "WorkersHeading")]
    [InlineData(true, "RosterNeedsShifts", "ShiftsHeading")]
    public Task Review01_EmptyMonthLinksToMissingSetting(bool workers, string action, string heading) => UiThread.Run(async () =>
    {
        var settings = Basic(0) with { Workers = workers ? Basic(2).Workers : [] };
        var w = await Window(settings, EmptyPositions);
        try
        {
            w.Navigate("Roster");
            await Roster(w).Ready;
            UiThread.Click(w, action);
            await w.LastNavigation;
            Assert.NotNull(UiThread.Find<TextBlock>(w, heading));
        }
        finally { w.Close(); }
    });

    [Fact]
    public Task Review02_ReselectKeepsCustomTimeAndCountAndArrowsKeepFocus() => UiThread.Run(async () =>
    {
        var fixture = SimpleSettingsMapper.Write(Basic(4), EmptyPositions,
            [SimpleSettingsMapper.Preset(SimpleDay.Weekday, ShiftPreset.Two)], new(false, false, false));
        var w = await Window(fixture.Settings, fixture.Positions);
        w.Show();
        try
        {
            w.Navigate("Shifts"); w.UpdateLayout();
            UiThread.Find<TextBox>(w, "Start_Weekday_0").Text = "09:00";
            UiThread.Find<TextBox>(w, "Count_Weekday_0").Text = "2";
            UiThread.Click(w, "Mode_Weekday_Two");
            Assert.Equal("09:00", UiThread.Find<TextBox>(w, "Start_Weekday_0").Text);
            Assert.Equal("2", UiThread.Find<TextBox>(w, "Count_Weekday_0").Text);
            Assert.True(w.Session.HasPendingInputs);
            Assert.True(await w.Session.SaveAsync());
            var two = UiThread.Find<Button>(w, "Mode_Weekday_Two");
            two.Focus(); Press(two, Key.Right); w.UpdateLayout();
            var duty = UiThread.Find<Button>(w, "Mode_Weekday_Duty");
            Assert.Same(duty, Keyboard.FocusedElement);
            Press(duty, Key.Right); w.UpdateLayout();
            Assert.Same(UiThread.Find<Button>(w, "Mode_Weekday_None"), Keyboard.FocusedElement);
        }
        finally { w.Close(); }
    });

    [Fact]
    public Task Review03_CardDistinguishesSavedBasisFromTheOneOffRecommendation() => UiThread.Run(async () =>
    {
        var old = SingleQueue();
        var opening = EmptyPositions with { QueueNext = new Dictionary<string, string> { [I("week")] = I("C") } };
        var w = await Window(old, opening);
        try
        {
            await Create(w.Roster, opening, "2026-10");
            Assert.True(await w.Roster.ConfirmAsync());
            var changed = old with { Tracks = [old.Tracks[0] with { PeoplePerDay = 2 }] };
            Assert.True(w.Session.Change(changed, opening)); Assert.True(await w.Session.SaveAsync());
            await Create(w.Roster, opening);
            w.Navigate("Roster"); var page = Roster(w); await page.Ready;
            var card = UiThread.Find<TextBlock>(w, "TurnDetails_" + I("week"));
            Assert.Equal("권장 A",card.Text);
            Assert.Contains("저장한 차례 C",Assert.IsType<string>(card.ToolTip));
            string? recommended = null;
            w.Roster.SelectInitialPositions = p => { recommended = p.QueueNext[I("week")]; return Task.FromResult<StartPositions?>(null); };
            UiThread.Click(w, "GenerateRoster"); await page.LastOperation;
            Assert.Equal(I("A"), recommended);
            Assert.Equal(I("C"), w.Session.Positions.QueueNext[I("week")]);
        }
        finally { w.Close(); }
    });

    [Fact]
    public Task Review04_NamesakesHaveStableLabelsInSlotsCountsAndBothChoosers() => UiThread.Run(async () =>
    {
        var s = SingleQueue() with { Workers = SingleQueue().Workers.Select(w => w.Name is "A" or "B" ? w with { Name = "가상가람" } : w).ToArray() };
        var start = EmptyPositions with { QueueNext = new Dictionary<string, string> { [I("week")] = I("A") } };
        var w = await Window(s, start);
        try
        {
            await Create(w.Roster, start); w.Navigate("Roster"); await Roster(w).Ready;
            var first = UiThread.Find<Button>(w, $"2026-12-01_{I("A")}_{I("weekday")}");
            Assert.Contains("가상가람 (1)", AutomationProperties.GetName(first));
            Assert.Equal("가상가람 (1)", UiThread.Find<TextBlock>(w, "CountName_" + I("A")).Text);
            Assert.Equal("가상가람 (2)", UiThread.Find<TextBlock>(w, "CountName_" + I("B")).Text);
            first.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var edit = UiThread.Find<ComboBox>(w, "EditWorker");
            Assert.Equal("가상가람 (1)", Label(edit, I("A")));
            Assert.Equal("가상가람 (2)", Label(edit, I("B")));
            var dialog = InitialPositionsDialog.OpenAsync(w, s, start,"2026-12");
            var initial = UiThread.Find<ComboBox>(w, "InitialNext_" + I("week"));
            Assert.Equal("가상가람 (2)", Label(initial, I("B")));
            UiThread.Click(w, "ModalCancel"); await dialog;
        }
        finally { if (AppModal.IsOpen(w)) UiThread.Click(w, "ModalCancel"); w.Close(); }
    });

    [Fact]
    public Task Review05_ViewSwitchKeepsEditorAndCancelSaveAndPreviewReturnFocus() => UiThread.Run(async () =>
    {
        var w = await Window(); w.Show();
        try
        {
            await Create(w.Roster, OwnPositions); w.Navigate("Roster"); var page = Roster(w); await page.Ready;
            string seat = $"2026-12-01_{I("A")}_{I("weekday")}";
            UiThread.Click(w, seat);
            UiThread.Find<ComboBox>(w, "EditWorker").SelectedValue = I("C");
            UiThread.Click(w, "ListView"); w.UpdateLayout();
            Assert.Equal(I("C"), UiThread.Find<ComboBox>(w, "EditWorker").SelectedValue);
            UiThread.Click(w, "CancelCell"); await Idle(w);
            Assert.Same(UiThread.Find<Button>(w, seat), Keyboard.FocusedElement);
            UiThread.Click(w, seat);
            UiThread.Find<ComboBox>(w, "EditWorker").SelectedValue = I("C");
            UiThread.Click(w, "ApplyCell"); await page.LastOperation; await Idle(w);
            Assert.Same(UiThread.Find<Button>(w, $"2026-12-01_{I("C")}_{I("weekday")}"), Keyboard.FocusedElement);
            var print = UiThread.Find<Button>(w, "PrintRoster");
            print.Focus(); UiThread.Click(w, "PrintRoster");
            UiThread.Click(w, "ClosePrintPreview"); await page.LastOperation; await Idle(w);
            Assert.Same(print, Keyboard.FocusedElement);
        }
        finally { if (AppModal.IsOpen(w)) UiThread.Click(w, "ClosePrintPreview"); w.Close(); }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task Review06_HighContrastUsesBothSystemSelectionColorsAndDateFocus(bool dark) => UiThread.Run(async () =>
    {
        var app = Application.Current;
        var overrideKeys = new[] { "SelectionBackground", "SelectionText", "FocusBorder" };
        var focused = new SolidColorBrush(dark ? Colors.Cyan : Colors.DarkBlue);
        var letter = new SolidColorBrush(dark ? Colors.Black : Colors.White);
        // Two deterministic palettes simulate live system color changes without changing the user's desktop.
        var colors = new ResourceDictionary { [SystemColors.HighlightBrushKey] = focused, [SystemColors.HighlightTextBrushKey] = letter };
        var appType = app.GetType();
        var apply = appType.GetMethod("ApplyHighContrast", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var original = app.Resources.Keys.Cast<object>().ToDictionary(key => key, key => app.Resources[key]);
        app.Resources.MergedDictionaries.Add(colors);
        var w = await Window(); w.Show();
        try
        {
            apply.Invoke(app, apply.GetParameters().Length == 1 ? [true] : null);
            Assert.Equal(focused.Color, ((SolidColorBrush)app.FindResource("SelectionBackground")).Color);
            foreach (var key in overrideKeys) Assert.NotNull(app.TryFindResource(key));
            w.Navigate("Shifts"); w.UpdateLayout();
            var option = UiThread.Find<ComboBox>(w, "AssignmentMethod");
            option.IsDropDownOpen = true; await Idle(w);
            var selected = Assert.IsType<ComboBoxItem>(option.ItemContainerGenerator.ContainerFromIndex(option.SelectedIndex));
            selected.ApplyTemplate();
            var row = Assert.IsType<Border>(selected.Template.FindName("Row", selected));
            Assert.Equal(focused.Color, ((SolidColorBrush)row.Background).Color);
            Assert.Equal(letter.Color, ((SolidColorBrush)selected.Foreground).Color);
            option.IsDropDownOpen = false;
            w.Navigate("Workers"); w.UpdateLayout();
            var date = UiThread.Find<DateInput>(w, "EmploymentStart_" + I("A"));
            UiThread.Find<TextBox>(date, "DateText").Focus();
            var frame = UiThread.Find<Border>(date, "DateInputFrame");
            Assert.Equal(focused.Color, ((SolidColorBrush)frame.BorderBrush).Color);
        }
        finally
        {
            w.Close();
            if (apply.GetParameters().Length == 1) apply.Invoke(app, [false]);
            else
            {
                foreach (var key in app.Resources.Keys.Cast<object>().ToArray()) if (!original.ContainsKey(key)) app.Resources.Remove(key);
                foreach (var pair in original) app.Resources[pair.Key] = pair.Value;
            }
            app.Resources.MergedDictionaries.Remove(colors);
        }
    });

    [Fact]
    public Task Review07_OnlyMonthlyShiftsAndFullAbbreviationAppearInList() => UiThread.Run(async () =>
    {
        var original = SingleQueue();
        var shifts = original.ShiftTypes.Select(t => t.Id == I("weekday") ? t with { ShortLabel = "야간1" } : t)
            .Append(original.ShiftTypes[0] with { Id = I("unused-night"), Name = "가상 미사용", ShortLabel = "야간2" }).ToArray();
        var w = await Window(original with { ShiftTypes = shifts }, EmptyPositions with { QueueNext = new Dictionary<string, string> { [I("week")] = I("A") } });
        w.Show();
        try
        {
            await Create(w.Roster); w.Navigate("Roster"); await Roster(w).Ready; UiThread.Click(w, "ListView"); w.UpdateLayout();
            var id = $"2026-12-01_{I("A")}_{I("weekday")}";
            var button = UiThread.Find<Button>(w, id);
            Assert.Contains("12월 1일", AutomationProperties.GetName(button));
            Assert.Contains("야간1", AutomationProperties.GetName(button));
            Assert.Contains("A", AutomationProperties.GetName(button));
            var badge = Descendants(button).OfType<Border>().Single(b => b.Child is TextBlock t && t.Text == "야간1");
            Assert.True(badge.ActualWidth >= 35);
            Assert.DoesNotContain(Descendants(w).OfType<TextBlock>(), t => t.Text == "가상 미사용");
        }
        finally { w.Close(); }
    });

    [Theory]
    [InlineData(1092, 576)]
    [InlineData(910, 474)]
    public Task Review08_CompactWindowKeepsNavigationRosterAndStatisticsReachable(int width, int height) => UiThread.Run(async () =>
    {
        var w = await Window();
        w.Width = width; w.Height = height; w.Show();
        try
        {
            await Create(w.Roster, OwnPositions);
            w.Navigate("Roster"); await Roster(w).Ready; w.UpdateLayout();
            Assert.InRange(w.ActualWidth, width - 2, width + 2);
            Assert.InRange(w.ActualHeight, height - 2, height + 2);
            var button = UiThread.Find<Button>(w, "ConfirmRoster");
            Assert.InRange(button.TranslatePoint(new Point(button.ActualWidth, 0), w).X, 0, width);
            var stats = UiThread.Find<TextBlock>(w, "CountsTitle");
            stats.BringIntoView(); await Idle(w);
            Assert.True(stats.ActualHeight > 0);
            Assert.InRange(stats.TranslatePoint(new Point(), w).Y, 0, height);
            w.Navigate("Workers"); await Idle(w);
            var badge = UiThread.Find<Button>(w, "AddRelation_" + I("A"));
            badge.BringIntoView(); await Idle(w);
            Assert.InRange(badge.TranslatePoint(new Point(badge.ActualWidth, 0), w).X, 0, width);
            Assert.True(UiThread.Find<Button>(w, "SaveSettings").IsVisible);
        }
        finally { w.Close(); }
    });

    [Fact]
    public Task Review09_BadDateAndCountRemainBesideTheFocusedInputUntilCorrected() => UiThread.Run(async () =>
    {
        var w = await Window(); w.Show();
        try
        {
            w.Navigate("Workers"); w.UpdateLayout();
            var startId = "EmploymentStart_" + I("A");
            var date = UiThread.Find<DateInput>(w, startId);
            date.Text = "2026-02-30";
            Assert.False(await w.Session.SaveAsync());
            Assert.Same(UiThread.Find<TextBox>(date, "DateText"), Keyboard.FocusedElement);
            Assert.Contains("날짜", UiThread.Find<TextBlock>(w, startId + "_Error").Text);
            UiThread.Click(w, "ToastClose");
            Assert.True(UiThread.Find<TextBlock>(w, startId + "_Error").IsVisible);
            date.Text = "2026-02-28";
            Assert.True(await w.Session.SaveAsync());
            Assert.Equal(Visibility.Collapsed, UiThread.Find<TextBlock>(w, startId + "_Error").Visibility);
            w.Navigate("Shifts"); w.UpdateLayout();
            var count = UiThread.Find<TextBox>(w, "Count_Weekday_0");
            count.Text = "한 명";
            Assert.False(await w.Session.SaveAsync());
            Assert.Same(count, Keyboard.FocusedElement);
            Assert.Equal("필요 인원은 1명에서 30명 사이의 숫자로 입력하세요.", UiThread.Find<TextBlock>(w, "Count_Weekday_0_Error").Text);
        }
        finally { w.Close(); }
    });

    [Fact]
    public Task Review10_MissingIconUsesAShortSymbolAndKeepsActionName() => UiThread.Run(() =>
    {
        var button = new Button { Content = "날짜 선택", Style = (Style)Application.Current.FindResource("IconButton") };
        UiChrome.SetIconOnly(button, true);
        AutomationProperties.SetName(button, "날짜 선택");
        UiChrome.SetIcon(button, char.ConvertFromUtf32(0x10ffff));
        button.ApplyTemplate();
        var glyph = Visuals(button).OfType<UiGlyph>().Single();
        Assert.InRange(glyph.Text.Length, 1, 2);
        Assert.Equal("날짜 선택", AutomationProperties.GetName(button));
        return Task.CompletedTask;
    });

    [Fact]
    public Task Review11_VisibleHolidayAndFirstRosterAutomationPaths() => UiThread.Run(async () =>
    {
        var w = await Window(); w.Show();
        try
        {
            w.Navigate("Holidays"); w.UpdateLayout();
            var group = UiThread.Find<FrameworkElement>(w, "HolidayKind");
            Assert.True(group.IsVisible);
            var date = UiThread.Find<DateInput>(w, "HolidayDate"); date.SelectedDate = D(12).ToDateTime(TimeOnly.MinValue);
            UiThread.Find<TextBox>(w, "HolidayName").Text = "가상 추가 근무";
            var off = UiThread.Find<Button>(group, "HolidayOff"); off.Focus(); Press(off, Key.Right);
            UiThread.Click(w, "AddHoliday"); Assert.True(await w.Session.SaveAsync());
            var stored = w.Session.Current.DateExceptions.Single(x => x.Date == D(12));
            Assert.Equal(DateExceptionKind.Work, stored.Kind);
            Assert.Equal(I("sat"), Assert.Single(stored.TrackIds));
            w.Navigate("Roster"); await Roster(w).Ready; await Idle(w);
            Assert.Null(w.Roster.Draft);
            Assert.True(UiThread.Find<FrameworkElement>(w, "FirstRosterNotice").IsVisible);
            await Create(w.Roster, OwnPositions);
            UiThread.Click(w, "PrintRoster");
            var preview = UiThread.Find<PrintPreviewPanel>(w, "PrintPreviewPanel");
            await Idle(w);
            Assert.True(UiThread.Find<FrameworkElement>(preview, "PdfOrientation").IsVisible);
            var portrait = UiThread.Find<RadioButton>(preview, "PdfDirectionPortrait");
            portrait.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseDownEvent });
            await preview.LastUpdate;
            Assert.Equal(PageOrientation.Portrait, preview.Prepared!.Settings.Orientation);
            Press(portrait, Key.Left); await preview.LastUpdate;
            Assert.Equal(PageOrientation.Landscape, preview.Prepared!.Settings.Orientation);
            var paper = UiThread.Find<ComboBox>(preview, "PdfPaper");
            paper.Focus(); paper.IsDropDownOpen = true; await Idle(w);
            Press(paper, Key.Escape);
            Assert.False(paper.IsDropDownOpen); Assert.True(AppModal.IsOpen(w));
            Press(paper, Key.Escape);
            await Roster(w).LastOperation;
            Assert.False(AppModal.IsOpen(w));
        }
        finally { if (AppModal.IsOpen(w)) UiThread.Click(w, "ClosePrintPreview"); await RosterIfOpen(w); w.Close(); }
    });

    [Fact]
    public Task Review12_EmptyDatePromptsDescribeTheirOwnFields() => UiThread.Run(async () =>
    {
        var w = await Window();
        try
        {
            w.Navigate("Workers");
            Assert.Contains(Descendants(UiThread.Find<DateInput>(w, "EmploymentStart_" + I("A"))).OfType<TextBlock>(), p => p.Text == "입사일 입력");
            Assert.Contains(Descendants(UiThread.Find<DateInput>(w, "EmploymentEnd_" + I("A"))).OfType<TextBlock>(), p => p.Text == "계속 근무");
            w.Navigate("Holidays");
            Assert.Contains(Descendants(UiThread.Find<DateInput>(w, "HolidayDate")).OfType<TextBlock>(), p => p.Text == "날짜 입력");
        }
        finally { w.Close(); }
    });

    [Fact]
    public Task Review13_FirstEscapeClosesDropdownSecondCancelsModal() => UiThread.Run(async () =>
    {
        var w = await Window(); w.Show();
        try
        {
            var select = InitialPositionsDialog.OpenAsync(w, w.Session.Current, w.Session.Positions,"2026-12");
            var queue = UiThread.Find<ComboBox>(w, "InitialNext_" + I("week"));
            w.UpdateLayout(); queue.Focus(); queue.IsDropDownOpen = true; await Idle(w);
            Press(queue, Key.Escape);
            Assert.False(queue.IsDropDownOpen);
            Assert.True(AppModal.IsOpen(w));
            Press(queue, Key.Escape);
            Assert.Null(await select);
        }
        finally { if (AppModal.IsOpen(w)) UiThread.Click(w, "ModalCancel"); w.Close(); }
    });

    private static SimpleRosterPage Roster(MainWindow w) => (SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content;
    private static Task RosterIfOpen(MainWindow w) => ((ContentControl)w.FindName("PageHost")).Content is SimpleRosterPage page ? page.LastOperation : Task.CompletedTask;
    private static string Label(ComboBox box, string id) => box.Items.Cast<object>().Where(item => (string)item.GetType().GetProperty("Id")!.GetValue(item)! == id)
        .Select(item => (string)item.GetType().GetProperty("Name")!.GetValue(item)!).Single();
    private static void Press(UIElement input, Key key) => input.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,
        PresentationSource.FromVisual(input), 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
    private static async Task Idle(Window w) => await w.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
    private static IEnumerable<DependencyObject> Descendants(DependencyObject root) => LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>()
        .SelectMany(child => Descendants(child).Prepend(child));
    private static IEnumerable<DependencyObject> Visuals(DependencyObject root) => Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(root))
        .SelectMany(i => { var child = VisualTreeHelper.GetChild(root, i); return Visuals(child).Prepend(child); });
}


