using System.Text.Json;
using System.IO.Compression;
using System.Xml.Linq;
using System.Globalization;
using System.Numerics;
using UglyToad.PdfPig;
var dir = Path.GetFullPath(args[0]);
using var model = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "page.json")));
var expected = model.RootElement.GetProperty("Texts").EnumerateArray().ToArray();
string[] golden = ["2026년 12월 근무표", "초안 · 미확정 / Step 1 출력 증명", "날짜", "근무자", "근무 유형", "2026-12-01", "김하늘", "평일당직", "2026-12-05", "최경태", "토요일당직", "한글 인쇄 · PDF · 엑셀"];
if (!expected.Select(t => t.GetProperty("Text").GetString()).SequenceEqual(golden)) throw new Exception("Sample contract changed");
using var pdf = PdfDocument.Open(Path.Combine(dir, "한글-근무표.pdf"));
if (pdf.NumberOfPages != 1) throw new Exception("PDF page count");
var page = pdf.GetPage(1);
var letters = page.Letters;
var text = string.Concat(letters.Select(l => l.Value));
foreach (var t in expected) if (!text.Contains(t.GetProperty("Text").GetString()!)) throw new Exception("PDF missing text: " + t);
if (text.Contains('�')) throw new Exception("PDF replacement character");
if (!letters.All(l => l.FontName?.Contains("Malgun", StringComparison.OrdinalIgnoreCase) == true)) throw new Exception("PDF font");
foreach (var l in letters) if (l.GlyphRectangle.Left < 0 || l.GlyphRectangle.Right > page.Width || l.GlyphRectangle.Bottom < 0 || l.GlyphRectangle.Top > page.Height) throw new Exception("PDF clipping");
using var zip = ZipFile.OpenRead(Path.Combine(dir, "한글-미리보기.xps"));
XNamespace ns = "http://schemas.microsoft.com/xps/2005/06";
var pages = zip.Entries.Where(e => e.FullName.EndsWith(".fpage", StringComparison.OrdinalIgnoreCase)).ToArray();
if (pages.Length != 1) throw new Exception("XPS page count");
using var stream = pages[0].Open(); var xml = XDocument.Load(stream);
var glyphs = xml.Descendants(ns + "Glyphs").ToArray();
var positioned = glyphs.Select(g =>
{
    var point = new Vector2(float.Parse(g.Attribute("OriginX")!.Value, CultureInfo.InvariantCulture), float.Parse(g.Attribute("OriginY")!.Value, CultureInfo.InvariantCulture));
    foreach (var ancestor in g.AncestorsAndSelf())
    {
        var transform = (string?)ancestor.Attribute("RenderTransform");
        if (transform is null) continue;
        var m = transform.Split(',').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray();
        point = Vector2.Transform(point, new Matrix3x2(m[0], m[1], m[2], m[3], m[4], m[5]));
    }
    return (Text: (string)g.Attribute("UnicodeString")!, X: point.X * .75, Y: point.Y * .75);
}).ToArray();
foreach (var t in expected)
{
    var value = t.GetProperty("Text").GetString()!;
    // WPF splits mixed-script text into Glyphs runs; match by baseline + X.
    var lineRuns = positioned.Where(g => Math.Abs(g.Y-t.GetProperty("Baseline").GetDouble())<1).ToArray();
    var runIndex = Array.FindIndex(lineRuns, g => Math.Abs(g.X-t.GetProperty("X").GetDouble())<1);
    if (runIndex < 0 || !string.Concat(lineRuns.Skip(runIndex).Select(g => g.Text)).StartsWith(value, StringComparison.Ordinal)) throw new Exception("XPS text");
    var x = lineRuns[runIndex].X;
    var y = lineRuns[runIndex].Y;
    if (Math.Abs(x-t.GetProperty("X").GetDouble()) > 1 || Math.Abs(y-t.GetProperty("Baseline").GetDouble()) > 1) throw new Exception("XPS baseline");
    var start = text.IndexOf(value, StringComparison.Ordinal);
    var letter = letters.Skip(start).First(l => !string.IsNullOrWhiteSpace(l.Value));
    if (Math.Abs(letter.StartBaseLine.X-x)>1 || Math.Abs(page.Height-letter.StartBaseLine.Y-y)>1) throw new Exception("PDF/XPS baseline");
}
Console.WriteLine($"PASS PDF/XPS: {expected.Length} strings, 1 page, Malgun, bounds, baselines <=1pt");
