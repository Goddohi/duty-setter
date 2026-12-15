using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;
namespace DutySetter.Output.Pdf;
public static class PdfRenderer
{
    private static XColor Color(string value) => XColor.FromArgb(
        Convert.ToInt32(value.Substring(1, 2), 16), Convert.ToInt32(value.Substring(3, 2), 16), Convert.ToInt32(value.Substring(5, 2), 16));
    public static void Save(OutputDocument model, string path, MalgunFontResolver? fontResolver = null)
    {
        var resolver = fontResolver ?? new MalgunFontResolver(); resolver.EnsureAvailable();
        GlobalFontSettings.FontResolver ??= resolver;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".pdf";
        try
        {
            using var document = new PdfDocument();
            foreach (var data in model.Pages)
            {
                var page = document.AddPage(); page.Width = XUnit.FromPoint(data.Width); page.Height = XUnit.FromPoint(data.Height);
                using var g = XGraphics.FromPdfPage(page);
                foreach (var r in data.Rects)
                    g.DrawRectangle(new XPen(Color(r.Stroke)) { Width = r.LineWidth },
                        new XSolidBrush(Color(r.Fill)), r.X, r.Y, r.Width, r.Height);
                foreach (var t in data.Texts)
                    g.DrawString(t.Text, new XFont("Malgun Gothic", t.Size), new XSolidBrush(Color(t.Color)), new XPoint(t.X, t.Baseline));
            }
            document.Save(temporary); File.Move(temporary, path, true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
