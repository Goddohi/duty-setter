using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using DutySetter.App.Simple;
using DutySetter.Storage;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class UiV21ReviewTests
{
    [Theory]
    [InlineData(false, "RemoveCell")]
    [InlineData(true, "RemoveCell")]
    [InlineData(false, "ApplyCell")]
    [InlineData(true, "ApplyCell")]
    public Task SelectingASecondDateInvalidatesAnOldEdit(bool keyboard, string action) => UiThread.Run(async () =>
    {
        var (window, page, shift) = await OpenDraft(1280, 820);
        try
        {
            var path = Path.Combine(window.Session.Root, "drafts", "2026-12.json");
            var original = await File.ReadAllBytesAsync(path);
            UiThread.Click(window, $"2026-12-05_{I("A")}_{shift}");
            UiThread.Find<ComboBox>(window, "EditWorker").SelectedValue = I("D");
            var obsolete = UiThread.Find<Button>(window, action);
            var next = UiThread.Find<Border>(window, "RosterDate_2026-12-06");
            if (keyboard)
            {
                Assert.True(next.Focus());
                next.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(next)!, 0, Key.Space)
                    { RoutedEvent = UIElement.PreviewKeyDownEvent });
            }
            else
            {
                Assert.IsAssignableFrom<UIElement>(next.InputHitTest(new Point(12, 8)));
                next.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left)
                    { RoutedEvent = UIElement.PreviewMouseLeftButtonDownEvent });
            }
            Assert.Equal(Color.FromRgb(220, 232, 255), BrushColor(next.Background));

            obsolete.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await page.LastOperation;
            Assert.True(await window.Roster.OpenMonthAsync("2026-12"));
            var seats = window.Roster.Draft!.Cells;
            Assert.Contains(seats, c => c.Date == D(5) && c.ShiftTypeId == shift && c.WorkerId == I("A") && c.State == CellState.Shift && c.Origin == CellOrigin.Generated);
            Assert.Contains(seats, c => c.Date == D(6) && c.ShiftTypeId == shift && c.WorkerId == I("B") && c.State == CellState.Shift);
            Assert.Equal(original, await File.ReadAllBytesAsync(path));
            Assert.Throws<KeyNotFoundException>(() => UiThread.Find<ComboBox>(window, "EditWorker"));
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task SelectingAnotherSeatOnTheSameDateEnablesOnlyItsOwnEditor() => UiThread.Run(async () =>
    {
        var (window, page, shift) = await OpenDraft(1280, 820);
        try
        {
            var evening = window.Session.Current.Tracks[1].QueueShiftTypeId;
            UiThread.Click(window, $"2026-12-05_{I("A")}_{shift}");
            var oldRemove = UiThread.Find<Button>(window, "RemoveCell");
            UiThread.Click(window, $"2026-12-05_{I("B")}_{evening}");
            var person = UiThread.Find<ComboBox>(window, "EditWorker");
            Assert.Equal(I("B"), person.SelectedValue);
            oldRemove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await page.LastOperation;

            person.SelectedValue = I("D");
            UiThread.Click(window, "ApplyCell");
            await page.LastOperation;
            Assert.True(await window.Roster.OpenMonthAsync("2026-12"));
            var seats = window.Roster.Draft!.Cells;
            Assert.Contains(seats, c => c.Date == D(5) && c.ShiftTypeId == shift && c.WorkerId == I("A") && c.Origin == CellOrigin.Generated);
            Assert.Contains(seats, c => c.Date == D(5) && c.ShiftTypeId == evening && c.WorkerId == I("D") && c.Origin == CellOrigin.Manual);
        }
        finally { window.Close(); }
    });

    [Theory]
    [InlineData(1280, 820, 144)]
    [InlineData(1100, 700, 36)]
    [InlineData(1080, 620, 36)]
    [InlineData(880, 560, 36)]
    [InlineData(800, 420, 36)]
    public Task EditingLeavesWorkCountsAvailableInAStandardWindow(int width, int height, int minimum) => UiThread.Run(async () =>
    {
        var (window, page, shift) = await OpenDraft(width, height);
        try
        {
            UiThread.Click(window, $"2026-12-05_{I("A")}_{shift}");
            await Idle(window);
            var counts = UiThread.Find<ScrollViewer>(window, "CountsScroll");
            Assert.True(counts.ViewportHeight >= minimum, $"Counts viewport {counts.ViewportHeight:F1} DIP");
            var cancel = UiThread.Find<Button>(window, "CancelCell");
            Assert.True(cancel.IsVisible);
            UiThread.Click(window, "CancelCell");
            await page.LastOperation;
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task MinimumStandardWindowKeepsFirstAndLastHolidayActionsReachable() => UiThread.Run(async () =>
    {
        int year = DateTime.Today.Year;
        var first = new DateOnly(year, 1, 2);
        var last = new DateOnly(year, 12, 31);
        var settings = Basic(3) with { Holidays =
        [
            new(first, "가상 첫 휴일", HolidaySource.User, [], true, false),
            new(last, "가상 마지막 휴일", HolidaySource.User, [], true, false)
        ] };
        var window = await Window(settings);
        try
        {
            Show(window, 800, 420);
            window.Navigate("Holidays");
            await window.LastNavigation;
            await Idle(window);
            Assert.True(((FrameworkElement)window.Content).ActualHeight < 420);
            var firstToggle = UiThread.Find<CheckBox>(window, $"HolidayEnabled_{first:yyyy-MM-dd}");
            firstToggle.BringIntoView();
            await Idle(window);
            AssertInViewport(firstToggle, UiThread.Find<ScrollViewer>(window, "HolidayScroll"));
            firstToggle.IsChecked = false;
            firstToggle.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            await Idle(window);
            var lastDelete = UiThread.Find<Button>(window, $"DeleteHoliday_{last:yyyy-MM-dd}");
            lastDelete.BringIntoView();
            await Idle(window);
            AssertInViewport(lastDelete, UiThread.Find<ScrollViewer>(window, "HolidayScroll"));
            lastDelete.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.True(await window.Session.SaveAsync(), window.Session.Message);
            Assert.Contains(window.Session.Current.Holidays, h => h.Date == first && h.UserDeleted);
            Assert.DoesNotContain(window.Session.Current.Holidays, h => h.Date == last);
        }
        finally { window.Close(); }
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task HighContrastKeepsEveryNameAndBadgeReadableOnTheSelectedDate(bool dark) => UiThread.Run(async () =>
    {
        var (window, _, shift) = await OpenDraft(1280, 820);
        var app = Application.Current;
        var apply = app.GetType().GetMethod("ApplyHighContrast", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var windowColor = dark ? Colors.Black : Colors.White;
        var textColor = dark ? Colors.White : Colors.Black;
        var palette = new ResourceDictionary
        {
            [SystemColors.WindowBrushKey] = new SolidColorBrush(windowColor),
            [SystemColors.WindowTextBrushKey] = new SolidColorBrush(textColor),
            [SystemColors.HighlightBrushKey] = new SolidColorBrush(textColor),
            [SystemColors.HighlightTextBrushKey] = new SolidColorBrush(windowColor)
        };
        app.Resources.MergedDictionaries.Add(palette);
        try
        {
            UiThread.Click(window, $"2026-12-05_{I("A")}_{shift}");
            apply.Invoke(app, [true]);
            await Idle(window);
            var date = UiThread.Find<Border>(window, "RosterDate_2026-12-05");
            Assert.Equal(textColor, BrushColor(date.Background));
            var names = Logical(date).OfType<TextBlock>().ToArray();
            foreach (string name in new[] { "A", "B", "C" })
                Assert.Equal(windowColor, BrushColor(Assert.Single(names, t => t.Text == name).Foreground));
            foreach (string badge in new[] { "주", "저", "야", "미배정" })
            {
                var labels = names.Where(t => t.Text == badge).ToArray();
                Assert.NotEmpty(labels);
                Assert.All(labels, label => Assert.Equal(textColor, BrushColor(label.Foreground)));
                if (badge != "미배정")
                    Assert.All(labels, label => Assert.Equal(windowColor, BrushColor(Assert.IsType<Border>(LogicalTreeHelper.GetParent(label)).Background)));
            }
            var unfilled = UiThread.Find<Button>(window, $"2026-12-05_미배정_{shift}");
            Assert.Equal(windowColor, BrushColor(Assert.IsType<Border>(unfilled.Template.FindName("Slot", unfilled)).Background));
        }
        finally
        {
            apply.Invoke(app, [false]);
            app.Resources.MergedDictionaries.Remove(palette);
            window.Close();
        }
    });

    [Fact]
    public Task HelpUsesTheKeyboardRing() => UiThread.Run(async () =>
    {
        var window = await Window(Basic(3));
        try
        {
            Show(window, 1280, 820);
            window.Navigate("Shifts");
            await window.LastNavigation;
            await Idle(window);
            var help = UiThread.Find<Button>(window, "HelpNightRest");
            TonalMotion.SetKeyboardInput(window, true);
            Assert.True(help.Focus());
            await Idle(window);
            var ring = Assert.IsType<Border>(help.Template.FindName("FocusRing", help));
            Assert.Equal(Visibility.Visible, ring.Visibility);
            TonalMotion.SetKeyboardInput(window, false);
            Assert.Equal(Visibility.Collapsed, ring.Visibility);

        }
        finally { window.Close(); }
    });

    [Fact]
    public Task DragTargetNamesTheDirection() => UiThread.Run(async () =>
    {
        var window = await Window(Basic(3));
        try
        {
            window.Navigate("Workers");
            await window.LastNavigation;
            var workers = Assert.IsType<SimpleWorkersPage>(((ContentControl)window.FindName("PageHost")).Content);
            var marker = UiThread.Find<Border>(window, "DropLine_" + I("B"));
            workers.ShowDropIndicator(I("B"), false);
            Assert.Contains(Logical(marker).OfType<TextBlock>(), text => text.Text == "앞에 놓기");
            workers.ShowDropIndicator(I("B"), true);
            Assert.Contains(Logical(marker).OfType<TextBlock>(), text => text.Text == "뒤에 놓기");
        }
        finally { window.Close(); }
    });

    private static async Task<(MainWindow Window, SimpleRosterPage Page, string Shift)> OpenDraft(int width, int height)
    {
        var card = SimpleSettingsMapper.Preset(SimpleDay.Weekday, ShiftPreset.Three);
        var mapped = SimpleSettingsMapper.Write(Own(), EmptyPositions, [card], new(false, false, false), grouping: ScheduleGrouping.AllTogether);
        var window = await Window(mapped.Settings, mapped.Positions);
        var day = mapped.Settings.Tracks[0];
        var evening = mapped.Settings.Tracks[1];
        var night = mapped.Settings.Tracks[2];
        RosterCell Slot(int date, string? person, PatternTrack track) =>
            new(D(date), person, track.QueueShiftTypeId, track.Id, person is null ? CellState.Unfilled : CellState.Shift, CellOrigin.Generated);
        var draft = new DraftRoster("2026-12",
            [Slot(5, I("A"), day), Slot(5, I("B"), evening), Slot(5, I("C"), night), Slot(5, null, day), Slot(6, I("B"), day)],
            new(window.Session.Current, mapped.Positions, [], 42, new([], [])), mapped.Positions, [], [],
            new(OutputLayout.Calendar, PaperKind.A4, PageOrientation.Landscape, null, new Dictionary<string, string>()));
        await new JsonStore(window.Session.Root).SaveAsync("drafts/2026-12.json", draft);
        Show(window, width, height);
        Assert.True(await window.Roster.OpenMonthAsync("2026-12"));
        window.Navigate("Roster");
        await window.LastNavigation;
        var page = Assert.IsType<SimpleRosterPage>(((ContentControl)window.FindName("PageHost")).Content);
        await page.Ready;
        await Idle(window);
        return (window, page, day.QueueShiftTypeId!);
    }

    private static void Show(Window window, int width, int height)
    {
        window.Width = width; window.Height = height; window.Left = 20000;
        window.Show();
    }

    private static async Task Idle(Window window)
    {
        await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        window.UpdateLayout();
    }

    private static void AssertInViewport(FrameworkElement control, ScrollViewer scroll)
    {
        var top = control.TranslatePoint(new Point(), scroll).Y;
        Assert.True(top >= 0 && top + control.ActualHeight <= scroll.ViewportHeight + .5,
            $"Control {top:F1}–{top + control.ActualHeight:F1} DIP, viewport {scroll.ViewportHeight:F1} DIP");
    }

    private static Color BrushColor(Brush brush) => Assert.IsType<SolidColorBrush>(brush).Color;
    private static IEnumerable<DependencyObject> Logical(DependencyObject parent) =>
        LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>().SelectMany(child => Logical(child).Prepend(child));
}
