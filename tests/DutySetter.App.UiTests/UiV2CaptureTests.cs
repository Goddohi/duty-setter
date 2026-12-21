using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DutySetter.App.Simple;
using DutySetter.App.Views;
using DutySetter.Storage;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class UiV2CaptureTests
{
    [Fact]
    public Task TonalSelectionKeepsCalendarGeometryAndWeekendColors() => UiThread.Run(async () =>
    {
        var weekday = SimpleSettingsMapper.Preset(SimpleDay.Weekday, ShiftPreset.Three);
        var mapped = SimpleSettingsMapper.Write(People(), EmptyPositions, [weekday], new(false, false, false), grouping: ScheduleGrouping.AllTogether);
        var window = await Window(mapped.Settings, mapped.Positions);
        ShowAtReferenceSize(window);
        try
        {
            window.Navigate("Workers");
            await window.LastNavigation;
            var workers = Assert.IsType<SimpleWorkersPage>(((ContentControl)window.FindName("PageHost")).Content);
            workers.ShowDropIndicator(I("E"), after: true);
            CloseToast(window);
            await Capture(window, "TonalWorkersDrag");
            workers.ShowDropIndicator(null);
            UiThread.Click(window, "AddRelation_" + I("A"));
            UiThread.Find<RadioButton>(window, "RelationTogether").IsChecked = true;
            UiThread.Find<ComboBox>(window, "RelationPartner").SelectedValue = I("B");
            await Capture(window, "TonalRelationModal");
            var modal = UiThread.Find<Grid>(window, "AppModal");
            var dismissed = new TaskCompletionSource();
            modal.Unloaded += (_, _) => dismissed.TrySetResult();
            UiThread.Click(window, "ModalCancel");
            await dismissed.Task.WaitAsync(TimeSpan.FromSeconds(3));
            window.Session.DiscardInputs();

            var store = new JsonStore(window.Session.Root);
            var draft = DemoDraft(window.Session.Current, mapped.Positions);
            await store.SaveAsync("drafts/2026-12.json", draft);
            Assert.True(await window.Roster.OpenMonthAsync("2026-12"));
            await OpenRoster(window);
            CloseToast(window);
            var saturday = UiThread.Find<Border>(window, "RosterDate_2026-12-05");
            var sunday = UiThread.Find<Border>(window, "RosterDate_2026-12-06");
            Assert.Equal(Color.FromRgb(245, 248, 255), Assert.IsType<SolidColorBrush>(saturday.Background).Color);
            Assert.Equal(Color.FromRgb(255, 247, 247), Assert.IsType<SolidColorBrush>(sunday.Background).Color);
            var slot = Assert.IsType<Button>(((StackPanel)((StackPanel)saturday.Child).Children[1]).Children[0]);
            slot.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Assert.True(UiChrome.GetSelected(slot));
            Assert.Equal(Color.FromRgb(220, 232, 255), Assert.IsType<SolidColorBrush>(saturday.Background).Color);
            Assert.Equal(new Thickness(0, 1, 1, 0), saturday.BorderThickness);
            Assert.Equal(new CornerRadius(0), saturday.CornerRadius);
            await Capture(window, "TonalRosterSelection");
            UiThread.Click(window, "CancelCell");
            sunday.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(
                System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left)
                { RoutedEvent = System.Windows.UIElement.PreviewMouseLeftButtonDownEvent });
            Assert.False(UiChrome.GetSelected(slot));
            Assert.Equal(Color.FromRgb(245, 248, 255), Assert.IsType<SolidColorBrush>(saturday.Background).Color);
            Assert.Equal(Color.FromRgb(220, 232, 255), Assert.IsType<SolidColorBrush>(sunday.Background).Color);
        }
        finally { CloseWindow(window); }
    });

    [Fact]
    public Task SettingsScreensUseTheV2ShellAtReferenceSize() => UiThread.Run(async () =>
    {
        var people = People();
        var cards = Enum.GetValues<SimpleDay>().Select(day => SimpleSettingsMapper.Preset(day, day == SimpleDay.Weekday ? ShiftPreset.Three : ShiftPreset.Two)).ToArray();
        var mapped = SimpleSettingsMapper.Write(people, EmptyPositions, cards, new(true, true, false), true);
        var paired = new WorkRelationParams(RelationKind.Together, I("A"), I("B"), null, null) { SharedSlot = true };
        var settings = mapped.Settings with
        {
            Rules = mapped.Settings.Rules.Append(Rule(RuleKind.WorkRelation, paired, Severity.Required)).ToArray(),
            Holidays = mapped.Settings.Holidays.Append(new HolidayEntry(new(2026, 2, 6), "창립기념일", HolidaySource.User, [], true, false)).ToArray()
        };
        var window = await Window(settings, mapped.Positions);
        ShowAtReferenceSize(window);
        try
        {
            foreach (var name in new[] { "Workers", "Holidays", "Shifts" })
            {
                window.Navigate(name);
                await window.LastNavigation;
                if (name == "Holidays")
                {
                    for (int year = DateTime.Today.Year; year > 2026; year--) UiThread.Click(window, "PreviousYear");
                    for (int year = DateTime.Today.Year; year < 2026; year++) UiThread.Click(window, "NextYear");
                    UiThread.Find<DateInput>(window, "HolidayDate").SelectedDate = new DateTime(2026, 8, 28);
                    UiThread.Find<TextBox>(window, "HolidayName").Text = "가상 문화행사";
                    window.Session.DiscardInputs();
                }
                CloseToast(window);
                await Capture(window, name);
            }
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task RosterAndOutputStatesRenderThroughTheirActualControls() => UiThread.Run(async () =>
    {
        var card = SimpleSettingsMapper.Preset(SimpleDay.Weekday, ShiftPreset.Three);
        var mapped = SimpleSettingsMapper.Write(People(), EmptyPositions, [card], new(false, false, false), grouping: ScheduleGrouping.AllTogether);
        var window = await Window(mapped.Settings, mapped.Positions);
        ShowAtReferenceSize(window);
        var roster = window.Roster;
        try
        {
            Assert.True(await roster.OpenMonthAsync("2027-01"));
            var empty = await OpenRoster(window);
            CloseToast(window);
            await Capture(window, "RosterEmpty");
            window.Roster.SelectInitialPositions = null;
            UiThread.Click(window, "GenerateRoster");
            await WaitForModal(window);
            CloseToast(window);
            await Capture(window, "InitialPositions");
            UiThread.Click(window, "ModalCancel");
            await empty.LastOperation;
            roster.SelectInitialPositions = positions => Task.FromResult<StartPositions?>(positions);

            var stored = window.Session.Current;
            var draft = DemoDraft(stored, mapped.Positions);
            var store = new JsonStore(window.Session.Root);
            await store.SaveAsync("drafts/2026-12.json", draft);
            Assert.True(window.Session.Change(stored with { WeekStart = DayOfWeek.Monday }));
            Assert.True(await window.Session.SaveAsync());
            Assert.True(await roster.OpenMonthAsync("2026-12"));
            var page = await OpenRoster(window);
            CloseToast(window);
            await Capture(window, "Roster");
            UiThread.Click(window, "ListView");
            await page.LastOperation;
            await Capture(window, "RosterList");
            UiThread.Click(window, "CalendarView");
            await page.LastOperation;

            window.UseAppDialogs();
            UiThread.Click(window, "RegenerateWithCurrentSettings");
            await WaitForModal(window);
            CloseToast(window);
            await Capture(window, "Regenerate");
            UiThread.Click(window, "ModalCancel");
            await page.LastOperation;
            window.ConfirmUnsavedChanges = _ => true;

            UiThread.Click(window, "PrintRoster");
            await WaitForModal(window);
            var preview = UiThread.Find<PrintPreviewPanel>(window, "PrintPreviewPanel");
            UiThread.Find<ComboBox>(window, "PdfForm").SelectedValue = "Calendar";
            await preview.LastUpdate;
            Assert.NotNull(preview.Prepared);
            await Capture(window, "PrintPreview");
            UiThread.Click(window, "ClosePrintPreview");
            await page.LastOperation;

            var filled = draft.Cells.Select(cell => cell.State == CellState.Unfilled ? cell with { WorkerId = I("G"), State = CellState.Shift } : cell).ToArray();
            await store.SaveAsync("drafts/2026-12.json", draft with { Cells = filled });
            Assert.True(await roster.OpenMonthAsync("2026-12"));
            UiThread.Click(window, "ConfirmRoster");
            await page.LastOperation;
            Assert.NotNull(roster.Confirmed);
            await Capture(window, "RosterConfirmed");
        }
        finally { CloseWindow(window); }
    });

    [Fact]
    public Task PreviousMonthWarningAndSeparateTurnCardRenderAtReferenceSize() => UiThread.Run(async () =>
    {
        var cards = Enum.GetValues<SimpleDay>().Select(day => SimpleSettingsMapper.Preset(day, ShiftPreset.Duty)).ToArray();
        var mapped = SimpleSettingsMapper.Write(People(), EmptyPositions, cards, new(false, false, false));
        var positions = mapped.Positions with { QueueNext = mapped.Settings.Tracks.Select((track, index) => (track.Id, Worker: new[] { I("A"), I("D"), I("F") }[index])).ToDictionary(p => p.Id, p => p.Worker) };
        var window = await Window(mapped.Settings, positions);
        ShowAtReferenceSize(window);
        try
        {
            await Create(window.Roster, positions, "2026-10");
            Assert.True(await window.Roster.ConfirmAsync());
            await Create(window.Roster, positions, "2026-12");
            await OpenRoster(window);
            CloseToast(window);
            await Capture(window, "RosterWarning");
        }
        finally { CloseWindow(window); }
    });

    private static Settings People()
    {
        string[] names = ["가하늘", "나도윤", "다서준", "라유나", "마민재", "바지우", "사세진", "아다은"];
        var initial = Basic(names.Length);
        return initial with { Workers = initial.Workers.Select((w, i) => w with { Name = names[i], EmploymentStart = new(2023 + i / 3, i + 1, 2), EmploymentEnd = i == 7 ? new(2027, 1, 31) : null }).ToArray() };
    }

    private static DraftRoster DemoDraft(Settings settings, StartPositions positions)
    {
        var cells = Enumerable.Range(1, 31).SelectMany(day => settings.Tracks.Select((track, index) =>
        {
            bool missing = day == 18 && index == 1;
            return new RosterCell(D(day), missing ? null : settings.Workers[(day - 1 + index * 3) % 8].Id,
                track.QueueShiftTypeId, track.Id, missing ? CellState.Unfilled : CellState.Shift, CellOrigin.Generated);
        })).ToArray();
        return new("2026-12", cells, new(settings, positions, [], 42, new([], [])), positions, [], [],
            new(OutputLayout.Calendar, PaperKind.A4, PageOrientation.Landscape, null, new Dictionary<string, string>()));
    }

    private static void ShowAtReferenceSize(MainWindow window)
    {
        window.WindowStyle = WindowStyle.None;
        window.ResizeMode = ResizeMode.NoResize;
        window.Left = 20000;
        window.Top = 0;
        window.Width = 1280;
        window.Height = 820;
        window.Show();
    }

    private static async Task<SimpleRosterPage> OpenRoster(MainWindow window)
    {
        window.Navigate("Roster");
        await window.LastNavigation;
        var page = Assert.IsType<SimpleRosterPage>(((ContentControl)window.FindName("PageHost")).Content);
        await page.Ready;
        return page;
    }

    private static async Task WaitForModal(MainWindow window)
    {
        for (int attempt = 0; attempt < 300 && !AppModal.IsOpen(window); attempt++) await Task.Delay(10);
        Assert.True(AppModal.IsOpen(window));
    }

    private static void CloseToast(MainWindow window) => UiThread.Click(window, "ToastClose");

    private static void CloseWindow(MainWindow window)
    {
        if (AppModal.IsOpen(window))
        {
            try { UiThread.Click(window, "ClosePrintPreview"); }
            catch (KeyNotFoundException) { UiThread.Click(window, "ModalCancel"); }
        }
        window.Close();
    }

    private static async Task Capture(MainWindow window, string name)
    {
        await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        window.UpdateLayout();
        var content = Assert.IsAssignableFrom<FrameworkElement>(window.Content);
        Assert.Equal(1280, content.ActualWidth);
        Assert.Equal(820, content.ActualHeight);
        var bitmap = new RenderTargetBitmap(1280, 820, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(content);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        var output = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../artifacts/ui-v2-match/app"));
        Directory.CreateDirectory(output);
        using var stream = File.Create(Path.Combine(output, name + ".png"));
        encoder.Save(stream);
    }
}
