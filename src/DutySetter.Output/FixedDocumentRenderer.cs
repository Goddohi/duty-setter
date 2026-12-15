using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Xps.Packaging;
namespace DutySetter.Output;
public static class FixedDocumentRenderer
{
    public static FixedDocument Create(OutputDocument model)
    {
        var document = new FixedDocument();
        foreach (var data in model.Pages)
        {
            var page = new FixedPage { Width = data.Width * 4 / 3, Height = data.Height * 4 / 3, Background = Brushes.White };
            page.Children.Add(new PageDrawing(data) { Width = page.Width, Height = page.Height });
            page.Measure(new Size(page.Width, page.Height)); page.Arrange(new Rect(0, 0, page.Width, page.Height)); page.UpdateLayout();
            var content = new PageContent(); ((System.Windows.Markup.IAddChild)content).AddChild(page); document.Pages.Add(content);
        }
        return document;
    }
    public static void Save(FixedDocument document, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".xps";
        try
        {
            using (var xps = new XpsDocument(temporary, FileAccess.ReadWrite)) XpsDocument.CreateXpsDocumentWriter(xps).Write(document.DocumentPaginator);
            File.Move(temporary, path, true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
    public static void SavePreview(FixedDocument document, string path, int pageIndex = 0)
    {
        var page = (FixedPage)document.Pages[pageIndex].Child;
        page.Measure(new Size(page.Width, page.Height)); page.Arrange(new Rect(0, 0, page.Width, page.Height)); page.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(page.Width), (int)Math.Ceiling(page.Height), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(page); var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path); encoder.Save(stream);
    }
    private sealed class PageDrawing(OutputPageData model) : FrameworkElement
    {
        protected override void OnRender(DrawingContext dc)
        {
            Brush Brush(string color) => new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            dc.PushTransform(new ScaleTransform(4.0 / 3, 4.0 / 3));
            foreach (var r in model.Rects) dc.DrawRectangle(Brush(r.Fill), new Pen(Brush(r.Stroke), r.LineWidth), new Rect(r.X, r.Y, r.Width, r.Height));
            foreach (var t in model.Texts)
            {
                var text = new FormattedText(t.Text, CultureInfo.GetCultureInfo("ko-KR"), FlowDirection.LeftToRight, new Typeface("Malgun Gothic"), t.Size, Brush(t.Color), 1);
                dc.DrawText(text, new Point(t.X, t.Baseline - text.Baseline));
            }
            dc.Pop();
        }
    }
}
