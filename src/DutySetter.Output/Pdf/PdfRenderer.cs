using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;
namespace DutySetter.Output.Pdf;
public static class PdfRenderer
{
    public static void Save(SamplePage model, string path)
    {
        GlobalFontSettings.FontResolver ??= new MalgunFontResolver();
        using var document = new PdfDocument();
        var page = document.AddPage(); page.Width = XUnit.FromPoint(model.Width); page.Height = XUnit.FromPoint(model.Height);
        using (var g = XGraphics.FromPdfPage(page))
        {
            foreach (var t in model.Texts)
                g.DrawString(t.Text, new XFont("Malgun Gothic", t.Size), XBrushes.Black, new XPoint(t.X, t.Baseline));
            for (int i = 0; i < 3; i++) g.DrawLine(XPens.LightGray, 36, 130 + i * 38, 780, 130 + i * 38);
        }
        document.Save(path);
    }
}
