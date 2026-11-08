using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Xps.Packaging;
namespace DutySetter.Output;
public static class FixedDocumentRenderer
{
    public static FixedDocument Create(SamplePage model)
    {
        var doc = new FixedDocument();
        var page = new FixedPage { Width = model.Width * 4 / 3, Height = model.Height * 4 / 3, Background = Brushes.White };
        page.Children.Add(new PageDrawing(model));
        var content = new PageContent(); ((System.Windows.Markup.IAddChild)content).AddChild(page); doc.Pages.Add(content);
        return doc;
    }
    public static void Save(FixedDocument document, string path)
    {
        using var xps = new XpsDocument(path, FileAccess.ReadWrite);
        XpsDocument.CreateXpsDocumentWriter(xps).Write(document.DocumentPaginator);
    }
    public static void SavePreview(FixedDocument document, string path)
    {
        var page = (FixedPage)document.Pages[0].Child;
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(page.Width), (int)Math.Ceiling(page.Height), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(page);
        var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path); encoder.Save(stream);
    }
    private sealed class PageDrawing(SamplePage model) : FrameworkElement
    {
        protected override void OnRender(DrawingContext dc)
        {
            dc.PushTransform(new ScaleTransform(4.0 / 3, 4.0 / 3));
            foreach (var t in model.Texts)
            {
                var text = new FormattedText(t.Text, CultureInfo.GetCultureInfo("ko-KR"), FlowDirection.LeftToRight,
                    new Typeface("Malgun Gothic"), t.Size, Brushes.Black, 1);
                TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
                dc.DrawText(text, new Point(t.X, t.Baseline - text.Baseline));
            }
            for (int i = 0; i < 3; i++) dc.DrawLine(new Pen(Brushes.LightGray, .5), new Point(36, 130 + i * 38), new Point(780, 130 + i * 38));
            dc.Pop();
        }
    }
}
