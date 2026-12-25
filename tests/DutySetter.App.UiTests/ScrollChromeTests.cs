using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using DutySetter.App.Simple;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class ScrollChromeTests
{
    [Theory]
    [InlineData("Workers", 1)]
    [InlineData("Holidays", 1.25)]
    public Task LastActionHasEightPhysicalPixelsOfClearance(string page, double scale) => UiThread.Run(async () =>
    {
        int year = DateTime.Today.Year;
        var date = new DateOnly(year, 1, 2);
        var settings = Basic(30);
        settings = settings with { Holidays = settings.Holidays.Append(
            new HolidayEntry(date, "가상 창립일", HolidaySource.User, [], true, false)).ToArray() };
        var window = await Window(settings);
        try
        {
            window.Navigate(page);
            await window.LastNavigation;
            var root = Assert.IsType<Grid>(window.Content);
            System.Windows.Media.VisualTreeHelper.SetRootDpi(root, new DpiScale(scale, scale));
            root.Measure(new Size(1100 / scale, 560 / scale));
            root.Arrange(new Rect(0, 0, 1100 / scale, 560 / scale));
            root.UpdateLayout();

            var view = UiThread.Find<ScrollViewer>(window, page == "Workers" ? "WorkersScroll" : "HolidayScroll");
            var lastAction = UiThread.Find<Button>(window, page == "Workers" ? "DeleteWorker_" + settings.Workers[0].Id : $"DeleteHoliday_{date:yyyy-MM-dd}");
            var bar = VerticalBar(view);
            Assert.True(view.ScrollableHeight > 0);
            Assert.Equal(Visibility.Visible, bar.Visibility);
            Assert.InRange(bar.ActualWidth, 7.5, 8.5);
            var right = lastAction.TranslatePoint(new Point(lastAction.ActualWidth, 0), view).X;
            var barLeft = bar.TranslatePoint(new Point(), view).X;
            Assert.True((barLeft - right) * scale >= 8, $"Visible clearance: {(barLeft - right) * scale:F2}px");
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task GutterIsStableAndThumbRevealsOnKeyboardWheelAndDrag() => UiThread.Run(async () =>
    {
        var body = new Border { Height = 20 };
        var view = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = true };
        var window = new Window { Content = view, Left = 20000, Width = 320, Height = 240 };
        window.Show();
        try
        {
            var bar = VerticalBar(view);
            Assert.NotEqual(Visibility.Visible, bar.Visibility);
            double initialWidth = view.ViewportWidth;

            body.Height = 720;
            await Arrange(window);
            Assert.Equal(initialWidth, view.ViewportWidth);
            Assert.Equal(Visibility.Visible, bar.Visibility);
            var track = Assert.IsType<Track>(bar.Template.FindName("PART_Track", bar));
            var thumb = track.Thumb;
            var surface = Assert.IsType<Border>(thumb.Template.FindName("ThumbSurface", thumb));
            Assert.InRange(surface.Opacity, 0, .35);
            Assert.InRange(surface.ActualWidth, 4, 6);

            view.Focus();
            view.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(view)!, 0, Key.Down)
                { RoutedEvent = UIElement.KeyDownEvent });
            await Arrange(window);
            Assert.True(view.VerticalOffset > 0);

            double before = view.VerticalOffset;
            view.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, -120) { RoutedEvent = UIElement.MouseWheelEvent });
            await Arrange(window);
            Assert.True(view.VerticalOffset > before);

            before = view.VerticalOffset;
            thumb.RaiseEvent(new DragStartedEventArgs(4, 10) { RoutedEvent = Thumb.DragStartedEvent });
            thumb.RaiseEvent(new DragDeltaEventArgs(0, 20) { RoutedEvent = Thumb.DragDeltaEvent });
            thumb.RaiseEvent(new DragCompletedEventArgs(0, 20, false) { RoutedEvent = Thumb.DragCompletedEvent });
            await Arrange(window);
            Assert.True(view.VerticalOffset > before);

            await Task.Delay(180);
            Assert.True(surface.Opacity >= .9, $"Recent {ScrollChrome.GetRecentlyScrolled(view)}, bar revealed {ScrollChrome.GetRevealed(bar)}, thumb revealed {ScrollChrome.GetRevealed(surface)}, opacity {surface.Opacity:F2}");
            Assert.Equal(initialWidth, view.ViewportWidth);
            body.Height = 20;
            await Arrange(window);
            Assert.NotEqual(Visibility.Visible, bar.Visibility);
            Assert.Equal(initialWidth, view.ViewportWidth);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task HighContrastUsesTheWindowsScrollbarTemplate() => UiThread.Run(async () =>
    {
        var view = new ScrollViewer { Content = new Border { Height = 900 }, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var window = new Window { Content = view, Left = 20000, Width = 320, Height = 240 };
        var app = Application.Current;
        var toggle = app.GetType().GetMethod("ApplyHighContrast", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        window.Show();
        try
        {
            var bar = VerticalBar(view);
            var overlay = bar.Template;
            Assert.Equal(Visibility.Visible, bar.Visibility);
            toggle.Invoke(app, [true]);
            await Arrange(window);
            Assert.Equal(Visibility.Visible, bar.Visibility);
            Assert.NotSame(overlay, bar.Template);
            Assert.NotNull(bar.Template);
            toggle.Invoke(app, [false]);
            await Arrange(window);
            Assert.Same(overlay, bar.Template);
        }
        finally
        {
            window.Close();
            toggle.Invoke(app, [SystemParameters.HighContrast]);
        }
    });

    private static ScrollBar VerticalBar(ScrollViewer view)
    {
        view.ApplyTemplate();
        return Assert.IsAssignableFrom<ScrollBar>(view.Template.FindName("PART_VerticalScrollBar", view));
    }

    private static async Task Arrange(Window window)
    {
        window.UpdateLayout();
        await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        window.UpdateLayout();
    }
}
