using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DutySetter.App.Simple;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class SettingsScrollTests
{
    [Theory]
    [InlineData(800, 420, 1d)]
    [InlineData(1280, 820, 1d)]
    [InlineData(1100, 700, 1.25d)]
    public Task SettingsHaveOneScrollableRegionAtMost(int width, int height, double scale) => UiThread.Run(async () =>
    {
        var w = await Window(Basic(30));
        try
        {
            var root = Assert.IsType<Grid>(w.Content);
            VisualTreeHelper.SetRootDpi(root, new DpiScale(scale, scale));
            foreach (var page in new[] { "Holidays", "Workers", "Shifts" })
            {
                w.Navigate(page);
                await w.LastNavigation;
                root.Measure(new Size(width / scale, height / scale));
                root.Arrange(new Rect(0, 0, width / scale, height / scale));
                root.UpdateLayout();

                var outer = Assert.IsType<ScrollViewer>(w.FindName("PageScroll"));
                var scrolls = Descendants(outer).OfType<ScrollViewer>().Prepend(outer).ToArray();
                Assert.True(scrolls.Sum(s => (s.ComputedVerticalScrollBarVisibility == Visibility.Visible ? 1 : 0) +
                    (s.ComputedHorizontalScrollBarVisibility == Visibility.Visible ? 1 : 0)) <= 1, page);
                if (page == "Shifts") continue;
                Assert.Equal(Visibility.Collapsed, outer.ComputedVerticalScrollBarVisibility);
                if (page != "Holidays") continue;

                Assert.All(scrolls, s => Assert.Equal(Visibility.Collapsed, s.ComputedHorizontalScrollBarVisibility));
                var list = UiThread.Find<ScrollViewer>(w, "HolidayScroll");
                var save = UiThread.Find<Button>(w, "SaveSettings");
                var add = UiThread.Find<Button>(w, "AddHoliday");
                Assert.True(list.ViewportHeight > 0);
                Assert.True(add.TranslatePoint(new Point(0, add.ActualHeight), root).Y <= list.TranslatePoint(new Point(), root).Y);
                Assert.True(list.TranslatePoint(new Point(0, list.ActualHeight), root).Y <= save.TranslatePoint(new Point(), root).Y);
            }
        }
        finally { w.Close(); }
    });

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var descendant in Descendants(child)) yield return descendant;
        }
    }
}
