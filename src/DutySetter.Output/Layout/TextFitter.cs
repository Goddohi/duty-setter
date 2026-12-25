using System.Globalization;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using DutySetter.Output.Pdf;
using System.Windows;
using System.Windows.Media;

namespace DutySetter.Output.Layout;

public sealed class TextFitter : IDisposable
{
    private readonly XGraphics? graphics;
    private readonly Dictionary<(double Size,bool Bold), XFont> fonts = [];
    private static readonly object FontGate = new();
    public TextFitter(MalgunFontResolver? resolver = null)
    {
        resolver ??= new();
        // Only PDF export requires the specific embeddable font file. Excel and WPF printing
        // remain available through WPF's normal font fallback when it is absent.
        try { resolver.EnsureAvailable(); } catch(FileNotFoundException) { return; }
        lock (FontGate) GlobalFontSettings.FontResolver ??= resolver;
        graphics = XGraphics.CreateMeasureContext(new XSize(1, 1), XGraphicsUnit.Point, XPageDirection.Downwards);
    }
    public XFont Font(double size,bool bold=false) => fonts.TryGetValue((size,bold), out var font) ? font : fonts[(size,bold)] = new XFont("Malgun Gothic", size,bold?XFontStyleEx.Bold:XFontStyleEx.Regular);
    public double Width(string text, double size,bool bold=false) => graphics is not null ? graphics.MeasureString(text, Font(size,bold)).Width
        : new FormattedText(text,CultureInfo.GetCultureInfo("ko-KR"),FlowDirection.LeftToRight,new Typeface("Malgun Gothic"),size,Brushes.Black,1).WidthIncludingTrailingWhitespace;
    public double Fit(string text, double width, double maximum = 9, double minimum = 7)
    {
        for (double size = maximum; size >= minimum; size -= .5) if (Width(text, size) <= width * .99) return size;
        return minimum;
    }
    public string[] Wrap(string text, double width, double size,bool bold=false)
    {
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        var lines = new List<string>();
        foreach (var paragraph in text.Replace("\r", "").Split('\n'))
        {
            string line = ""; var enumerator = StringInfo.GetTextElementEnumerator(paragraph);
            while (enumerator.MoveNext())
            {
                var element = (string)enumerator.Current;
                if (line.Length > 0 && Width(line + element, size,bold) > width * .99) { lines.Add(line); line = ""; }
                if (Width(element, size,bold) > width * .99) throw new InvalidOperationException("글자 한 개가 출력 칸보다 큽니다. 용지나 방향을 바꿔 주세요.");
                line += element;
            }
            lines.Add(line);
        }
        return lines.ToArray();
    }
    public void Dispose() => graphics?.Dispose();
}
