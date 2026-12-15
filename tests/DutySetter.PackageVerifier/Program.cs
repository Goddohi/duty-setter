using System.Text.Json;
using System.IO.Compression;
using System.Xml.Linq;
using System.Globalization;
using System.Numerics;
using UglyToad.PdfPig;
// XPS may encode a space as glyph advance rather than UnicodeString (e.g. after an em dash).
// Compare every visible character while retaining the start/baseline checks below.
static string Visible(string value) => string.Concat(value.Where(c => !char.IsWhiteSpace(c)));
var dir = Path.GetFullPath(args[0]);
foreach (var prefix in new[] { "한글", "사람별" })
{
    var manifest = prefix == "한글" ? "page.json" : "사람별-page.json";
    if (!File.Exists(Path.Combine(dir, manifest))) continue;
    using var model = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, manifest)));
    var expectedPages = model.RootElement.GetProperty("Pages").EnumerateArray().ToArray();
    using var pdf = PdfDocument.Open(Path.Combine(dir, prefix + "-근무표.pdf"));
    using var zip = ZipFile.OpenRead(Path.Combine(dir, prefix + "-미리보기.xps"));
    XNamespace ns = "http://schemas.microsoft.com/xps/2005/06";
    var xpsPages = zip.Entries.Where(e => e.FullName.EndsWith(".fpage", StringComparison.OrdinalIgnoreCase)).OrderBy(e => int.Parse(Path.GetFileNameWithoutExtension(e.Name), CultureInfo.InvariantCulture)).ToArray();
    if (pdf.NumberOfPages != expectedPages.Length || xpsPages.Length != expectedPages.Length) throw new Exception("PDF/XPS page count");
    for (int p = 0; p < expectedPages.Length; p++)
    {
        var page = pdf.GetPage(p + 1); var letters = page.Letters.ToArray();
        if (Math.Abs(page.Width - expectedPages[p].GetProperty("Width").GetDouble()) > .1 || Math.Abs(page.Height - expectedPages[p].GetProperty("Height").GetDouble()) > .1) throw new Exception("Paper dimensions");
        if (letters.Any(l => l.Value.Contains('�') || l.FontName?.Contains("Malgun", StringComparison.OrdinalIgnoreCase) != true)) throw new Exception("PDF font/Unicode");
        foreach (var l in letters) if (l.GlyphRectangle.Left < -.1 || l.GlyphRectangle.Right > page.Width + .1 || l.GlyphRectangle.Bottom < -.1 || l.GlyphRectangle.Top > page.Height + .1) throw new Exception("PDF clipping");
        using var stream = xpsPages[p].Open(); var xml = XDocument.Load(stream);
        var positioned = xml.Descendants(ns + "Glyphs").Select(g => {
            var point = new Vector2(float.Parse(g.Attribute("OriginX")!.Value, CultureInfo.InvariantCulture), float.Parse(g.Attribute("OriginY")!.Value, CultureInfo.InvariantCulture));
            foreach (var a in g.AncestorsAndSelf())
            {
                if ((string?)a.Attribute("RenderTransform") is not { } transform) continue;
                var m = transform.Split(',').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray();
                point = Vector2.Transform(point, new Matrix3x2(m[0], m[1], m[2], m[3], m[4], m[5]));
            }
            return (Text: (string)g.Attribute("UnicodeString")!, X: point.X * .75, Y: point.Y * .75);
        }).ToArray();
        foreach (var t in expectedPages[p].GetProperty("Texts").EnumerateArray())
        {
            var value = t.GetProperty("Text").GetString()!; if (value.Length == 0) continue;
            double x = t.GetProperty("X").GetDouble(), y = t.GetProperty("Baseline").GetDouble();
            var runs = positioned.Where(g => Math.Abs(g.Y - y) <= 1).ToArray();
            var i = Array.FindIndex(runs, g => Math.Abs(g.X - x) <= 1 && Visible(string.Concat(runs.Skip(Array.IndexOf(runs, g)).Select(r => r.Text))).StartsWith(Visible(value), StringComparison.Ordinal));
            if (i < 0) throw new Exception($"XPS text/baseline p{p+1}: {value} {x}/{y}");
            if (!letters.Select((l,index) => (l,index)).Any(a => Math.Abs(a.l.StartBaseLine.X - x) <= 1 && Math.Abs(page.Height - a.l.StartBaseLine.Y - y) <= 1 &&
                Visible(string.Concat(letters.Skip(a.index).Select(l => l.Value))).StartsWith(Visible(value), StringComparison.Ordinal)))
                throw new Exception($"PDF/XPS baseline mismatch p{p+1}: {value} {x}/{y}");
        }
    }
    Console.WriteLine($"PASS {prefix}: PDF/XPS {pdf.NumberOfPages} pages, all strings/bounds/Malgun/baselines <=1pt");
}
if (File.Exists(Path.Combine(dir, "confirmed.json")))
{
    bool extended=File.Exists(Path.Combine(dir,"golden-extended.flag"));
    using var confirmed = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "confirmed.json")));
    var root = confirmed.RootElement;
    string[] names = ["김하늘", "박지훈", "이서연", "최유진", "정하늘"];
    if (!root.GetProperty("snapshot").GetProperty("settings").GetProperty("workers").EnumerateArray().Select(w => w.GetProperty("name").GetString()).SequenceEqual(names)) throw new Exception("Snapshot names changed");
    var cells = root.GetProperty("cells").EnumerateArray().ToArray();
    if (cells.Length != (extended?25:26) || cells.Any(c => c.GetProperty("date").GetString() == "2026-12-25")) throw new Exception("F-OWN count/holiday");
    var edited = cells.Single(c => c.GetProperty("date").GetString() == "2026-12-02");
    if (edited.GetProperty("workerId").GetString() != new Guid(3,0,0,new byte[8]).ToString() || edited.GetProperty("origin").GetInt32() != 2) throw new Exception("Manual cell snapshot");
    foreach (var prefix in new[] { "한글", "사람별" })
    {
        using var pdf = PdfDocument.Open(Path.Combine(dir, prefix + "-근무표.pdf")); var text = string.Concat(pdf.GetPages().SelectMany(p => p.Letters).Select(l => l.Value));
        foreach (var value in names.Concat(new[] { "2026년 12월 근무표", "평일당직", "토요일당직" })) if (!text.Contains(value, StringComparison.Ordinal)) throw new Exception("Missing golden text " + value);
        if (text.Contains("변경된", StringComparison.Ordinal)) throw new Exception("Live setting leaked into historical output");
        {
            // These golden assignments are handwritten from F-OWN and the explicit T52 input,
            // never read from page.json, OutputModel, or generated cells.
            var assignments=extended?new Dictionary<int,int>{{1,1},{2,2},{4,2},{7,3},{8,4},{9,0},{10,1},{11,2},{14,3},{15,4},{16,0},{17,1},{18,2},{21,3},{22,4},{23,0},{28,1},{29,2},{30,3},{31,4},{5,3},{12,4},{19,0},{26,1}}
                :new Dictionary<int,int>{{1,0},{2,2},{3,2},{4,3},{7,4},{8,0},{9,1},{10,2},{11,3},{14,4},{15,0},{16,1},{17,2},{18,3},{21,4},{22,0},{23,1},{24,2},{28,3},{29,4},{30,0},{31,1},{5,3},{12,4},{19,0},{26,1}};
            if(prefix=="사람별")
            {
                // Independent person-row/date-column oracle: 10mm margins, 30mm name column,
                // calendar month 31 dates. No geometry or labels come from page.json.
                foreach(var name in names.Concat(extended?new[]{"미배정"}:Array.Empty<string>()))
                {
                    bool found=false;
                    foreach(var p in pdf.GetPages())
                    {
                        var letters=p.Letters.ToArray();
                        int anchor=Array.FindIndex(letters,l=>l.StartBaseLine.X<100&&Visible(string.Concat(letters.Skip(Array.IndexOf(letters,l)).Select(a=>a.Value))).StartsWith(name,StringComparison.Ordinal));
                        if(anchor<0)continue;found=true;double baseline=letters[anchor].StartBaseLine.Y;
                        double left=72.0*10/25.4+85.04, column=(p.Width-2*72.0*10/25.4-85.04)/31;
                        for(int day=1;day<=31;day++)
                        {
                            string expected=assignments.TryGetValue(day,out int person)&&names[person]==name?(new[]{5,12,19,26}.Contains(day)?"토":"평"):extended&&day==3&&name=="미배정"?"평":"";
                            string actual=Visible(string.Concat(letters.Where(l=>Math.Abs(l.StartBaseLine.Y-baseline)<=1&&l.StartBaseLine.X>=left+(day-1)*column-.1&&l.StartBaseLine.X<left+day*column-.1).Select(l=>l.Value)));
                            if(actual!=expected)throw new Exception($"golden date person PDF 2026-12-{day:00} {name}: expected '{expected}', actual '{actual}'");
                        }
                        break;
                    }
                    if(!found)throw new Exception("golden date person PDF missing row "+name);
                }
                continue;
            }
            string visible=Visible(text);
            foreach(var pair in assignments.OrderBy(p=>p.Key))if(!visible.Contains($"2026-12-{pair.Key:00}"+names[pair.Value],StringComparison.Ordinal))throw new Exception($"golden date 2026-12-{pair.Key:00}: expected {names[pair.Value]}");
            if(extended&&!visible.Contains("2026-12-03미배정",StringComparison.Ordinal))throw new Exception("golden date 2026-12-03: expected missing assignment");
            foreach(int day in extended?new[]{6,13,20,24,25,27}:new[]{6,13,20,25,27})
            {int start=visible.IndexOf($"2026-12-{day:00}",StringComparison.Ordinal);var remainder=visible[(start+10)..];int next=remainder.IndexOf("2026-12-",StringComparison.Ordinal);if(next>=0)remainder=remainder[..next];if(!remainder.Contains("근무없음",StringComparison.Ordinal))throw new Exception($"golden date 2026-12-{day:00}: expected nonworking day");}
        }
    }
    Console.WriteLine($"PASS independent golden dates: {(extended?"T52 extended 25":"F-OWN 26")} cells/manual Dec2/snapshot names; no page.json expected assignments");
}
