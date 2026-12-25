using System.Reflection;
using System.Windows;
using System.Windows.Controls;

namespace DutySetter.App.UiTests;

public class ReleaseVersionTests
{
    [Fact]
    public Task SidebarShowsAssemblyInformationalVersion() => UiThread.Run(async () =>
    {
        var window = await Step5Fixtures.Window();
        window.Show();
        try
        {
            var version = typeof(MainWindow).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
            var label = UiThread.Find<TextBlock>(window, "AppVersion");
            foreach (var page in new[] { "NavWorkers", "NavHolidays", "NavShifts", "NavRoster" })
            {
                UiThread.Click(window, page);
                await window.LastNavigation;
                window.UpdateLayout();

                Assert.Equal($"근무표 {version}", label.Text);
                Assert.True(label.IsVisible);
                var bounds = label.TransformToAncestor(window).TransformBounds(new Rect(label.RenderSize));
                var menu = UiThread.Find<Button>(window, "NavRoster");
                var menuBottom = menu.TranslatePoint(new Point(0, menu.ActualHeight), window).Y;
                Assert.True(bounds.Width > 0 && bounds.Height > 0);
                Assert.InRange(bounds.Top, menuBottom, window.ActualHeight);
                Assert.InRange(bounds.Bottom, bounds.Top, window.ActualHeight);
            }
        }
        finally { window.Close(); }
    });
}
