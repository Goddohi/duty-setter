using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DutySetter.App.Simple;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class GutterVisualTests
{
    [Theory]
    [InlineData("Workers", 30, true)]
    [InlineData("Workers", 3, false)]
    [InlineData("Holidays", 3, true)]
    public Task TableHeaderAndCardMaskTheReservedGutter(string page, int people, bool overflow) => UiThread.Run(async () =>
    {
        var w = await Show(people);
        try
        {
            w.Navigate(page);
            await w.LastNavigation;
            await Idle(w);
            var scroll = UiThread.Find<ScrollViewer>(w, page == "Workers" ? "WorkersScroll" : "HolidayScroll");
            var bar = Assert.IsType<ScrollBar>(scroll.Template.FindName("PART_VerticalScrollBar", scroll));
            Assert.Equal(overflow ? Visibility.Visible : Visibility.Hidden, bar.Visibility);
            var card = Assert.IsType<Border>(LogicalTreeHelper.GetParent(LogicalTreeHelper.GetParent(scroll)));
            var root = Assert.IsType<Grid>(w.Content);
            var origin = card.TranslatePoint(new Point(), root);
            int right = (int)Math.Round(origin.X + card.ActualWidth);
            int top = (int)Math.Round(origin.Y);
            var screenshot = Bitmap(root);
            Assert.Equal(Color.FromRgb(225, 232, 242), Pixel(screenshot, right - 2, top + 24));
            Assert.Equal(Colors.White, Pixel(screenshot, right - 2, top + 70));
            var outsideCurve = Pixel(screenshot, right - 2, top + 1);
            Assert.NotEqual(Color.FromRgb(225, 232, 242), outsideCurve);
            Assert.NotEqual(Colors.White, outsideCurve);
            Assert.True(bar.Margin.Right >= 4);
            Save(screenshot, page == "Workers" ? (overflow ? "Workers-Scroll" : "Workers-NoScroll") : page);
        }
        finally { w.Close(); }
    });

    [Fact]
    public Task DropdownKeepsItsScrollbarInsideTheWhitePopup() => UiThread.Run(async () =>
    {
        var w = await Show(30);
        try
        {
            UiThread.Click(w, "AddRelation_" + I("A"));
            UiThread.Find<RadioButton>(w, "RelationTogether").IsChecked = true;
            var choice = UiThread.Find<ComboBox>(w, "RelationPartner");
            choice.IsDropDownOpen = true;
            await Idle(w);
            var popup = Assert.IsType<Popup>(choice.Template.FindName("PART_Popup", choice));
            var card = Assert.IsType<Border>(popup.Child);
            var view = Assert.IsType<ScrollViewer>(card.Child);
            var bar = Assert.IsType<ScrollBar>(view.Template.FindName("PART_VerticalScrollBar", view));
            Assert.Equal(Visibility.Visible, bar.Visibility);
            Assert.True(bar.Margin.Right >= 4);
            Assert.Equal(Colors.White, Assert.IsType<SolidColorBrush>(card.Background).Color);
            Save(Bitmap(card), "Dropdown");
            choice.IsDropDownOpen = false;
            await Idle(w);
            Save(Bitmap(Assert.IsType<Grid>(w.Content)), "Modal");
        }
        finally
        {
            if (AppModal.IsOpen(w)) UiThread.Click(w, "ModalCancel");
            w.Close();
        }
    });

    private static async Task<MainWindow> Show(int people)
    {
        var w = await Window(Basic(people));
        w.WindowStyle = WindowStyle.None;
        w.ResizeMode = ResizeMode.NoResize;
        w.Left = 20000; w.Width = 1280; w.Height = 820;
        w.Show();
        w.Navigate("Workers");
        await w.LastNavigation;
        return w;
    }

    private static async Task Idle(Window w)
    {
        await w.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        w.UpdateLayout();
    }

    private static RenderTargetBitmap Bitmap(FrameworkElement content)
    {
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(content.ActualWidth), (int)Math.Ceiling(content.ActualHeight), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(content);
        return bitmap;
    }

    private static Color Pixel(BitmapSource bitmap, int x, int y)
    {
        byte[] bgra = new byte[4];
        bitmap.CopyPixels(new Int32Rect(x, y, 1, 1), bgra, 4, 0);
        return Color.FromRgb(bgra[2], bgra[1], bgra[0]);
    }

    private static void Save(BitmapSource bitmap, string name)
    {
        string folder = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../artifacts/ui-v2.1-match/gutter"));
        Directory.CreateDirectory(folder);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        encoder.Save(file);
    }
}
