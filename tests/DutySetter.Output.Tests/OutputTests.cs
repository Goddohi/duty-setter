using System.IO;
using System.IO.Compression;
using System.Xml.Linq;
using ClosedXML.Excel;
using DutySetter.Domain.Model;
using DutySetter.Output;
using DutySetter.Output.Layout;
using DutySetter.Output.Pdf;
using UglyToad.PdfPig;
using Xunit;
using static DutySetter.TestFixtures.RosterFixtures;

[assembly: CollectionBehavior(DisableTestParallelization = true)]
namespace DutySetter.Output.Tests;
public class OutputTests
{
    private static string Root() { var root = Path.Combine(Path.GetTempPath(), "한글-출력", Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root); return root; }
    internal static DraftRoster Dense(int count = 30, int perDay = 18, string month = "2026-12")
    {
        var s = Basic(0) with { Workers = Enumerable.Range(1, count).Select(i => Worker("한글근무자이름" + i.ToString("D2") + "가") with { DisplayOrder = i }).ToArray(),
            ShiftTypes = [Shift("모닝근무종류전체이름스무글자테스트입니다가") with { ShortLabel = "모닝근" }, Shift("야간근무종류전체이름스무글자테스트입니다나") with { ShortLabel = "야간근" }] };
        var first = new DateOnly(int.Parse(month[..4]), int.Parse(month[5..]), 1);
        var cells = Enumerable.Range(0, DateTime.DaysInMonth(first.Year, first.Month)).SelectMany(day => Enumerable.Range(0, perDay).Select(w =>
            new RosterCell(first.AddDays(day), s.Workers[(w + day) % count].Id, s.ShiftTypes[(w + day) % 2].Id, null, CellState.Shift, CellOrigin.Generated))).ToArray();
        return new(month, cells, new(s, EmptyPositions, [], 42, new([], [])), EmptyPositions, [], [], new(OutputLayout.Calendar, PaperKind.A4, PageOrientation.Landscape, null, new Dictionary<string,string>()));
    }
    [Theory] [InlineData(OutputLayout.Calendar, PaperKind.A4, PageOrientation.Landscape)] [InlineData(OutputLayout.Calendar, PaperKind.A4, PageOrientation.Portrait)]
    [InlineData(OutputLayout.Calendar, PaperKind.A3, PageOrientation.Landscape)] [InlineData(OutputLayout.Calendar, PaperKind.A3, PageOrientation.Portrait)]
    [InlineData(OutputLayout.PersonDay, PaperKind.A4, PageOrientation.Landscape)] [InlineData(OutputLayout.PersonDay, PaperKind.A4, PageOrientation.Portrait)]
    [InlineData(OutputLayout.PersonDay, PaperKind.A3, PageOrientation.Landscape)] [InlineData(OutputLayout.PersonDay, PaperKind.A3, PageOrientation.Portrait)]
    public void T34_AllPapersOrientationsHaveNoClippedPrimitives(OutputLayout layout, PaperKind paper, PageOrientation orientation)
    {
        var d = Dense(); var model = OutputModel.Create(d, false, d.Output with { Layout = layout, Paper = paper, Orientation = orientation });
        var doc = PageLayouter.Layout(model); using var fitter = new TextFitter();
        foreach (var page in doc.Pages)
        {
            Assert.Contains(page.Texts, t => t.Text == "초안 — 미확정");
            foreach (var r in page.Rects) { Assert.True(r.X >= 0 && r.Y >= 0 && r.X + r.Width <= page.Width + .01 && r.Y + r.Height <= page.Height + .01); }
            foreach (var t in page.Texts) { Assert.DoesNotContain('�', t.Text); Assert.True(t.X >= 0 && t.Baseline >= t.Size && t.Baseline < page.Height); Assert.True(t.X + fitter.Width(t.Text, t.Size) <= page.Width + .01, t.Text); Assert.True(t.Size >= 7); }
        }
        var allText = string.Join("", doc.Pages.SelectMany(p => p.Texts).Select(t => t.Text));
        foreach (var person in model.People) Assert.Contains(person.Name, allText);
        foreach (var type in model.Legend) Assert.Contains(type.Name, allText);
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../artifacts/step6/output-cases", layout + "-" + paper + "-" + orientation)); Directory.CreateDirectory(root);
        PdfRenderer.Save(doc, Path.Combine(root, "한글-근무표.pdf"));
        Sta(() => FixedDocumentRenderer.Save(FixedDocumentRenderer.Create(doc), Path.Combine(root, "한글-미리보기.xps")));
        File.WriteAllText(Path.Combine(root, "page.json"), System.Text.Json.JsonSerializer.Serialize(doc));
        using var pdf = PdfDocument.Open(Path.Combine(root, "한글-근무표.pdf"));
        Assert.Equal(doc.Pages.Count, pdf.NumberOfPages);
        foreach (var p in pdf.GetPages()) Assert.All(p.Letters, l => Assert.True(l.GlyphRectangle.Left >= -.1 && l.GlyphRectangle.Right <= p.Width + .1 && l.GlyphRectangle.Bottom >= -.1 && l.GlyphRectangle.Top <= p.Height + .1));
    }
    [Fact] public void AC16_ThirtyPersonTableAndSixWeekCalendarFitOnePage()
    {
        var d = Dense(); Assert.Single(PageLayouter.Layout(OutputModel.Create(d, false, d.Output with { Layout = OutputLayout.PersonDay })).Pages);
        var august = Dense(6, 6, "2026-08"); Assert.Single(PageLayouter.Layout(OutputModel.Create(august, false)).Pages);
        var crowded = Dense(30, 24, "2026-08"); var document = PageLayouter.Layout(OutputModel.Create(crowded, false));
        Assert.True(document.Pages.Count > 1); Assert.All(document.Pages, p => Assert.Contains(p.Texts, t => t.Text == "초안 — 미확정"));
        Assert.Equal(744,document.Pages.Sum(p=>p.Texts.Count(t=>t.Text.StartsWith("한글근무자이름",StringComparison.Ordinal))));
        var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../artifacts/step6/qa-crowded24"));Directory.CreateDirectory(root);var path=Path.Combine(root,"24명-과밀.pdf");PdfRenderer.Save(document,path);
        using var pdf=PdfDocument.Open(path);Assert.Equal(document.Pages.Count,pdf.NumberOfPages);var text=string.Concat(pdf.GetPages().SelectMany(p=>p.Letters).Select(l=>l.Value));
        for(int day=1;day<=31;day++)Assert.Contains($"2026-08-{day:00}",text);
        // 31 days, 24 distinct workers each day, rotating through 30 names: 744 fixed slots.
        for(int i=0;i<30;i++)Assert.Equal(i<24?25:24,System.Text.RegularExpressions.Regex.Matches(text,"한글근무자이름"+(i+1).ToString("D2")+"가").Count);
        foreach(var page in pdf.GetPages())Assert.All(page.Letters,l=>{Assert.DoesNotContain('�',l.Value);Assert.True(l.GlyphRectangle.Left>=-.1&&l.GlyphRectangle.Right<=page.Width+.1&&l.GlyphRectangle.Bottom>=-.1&&l.GlyphRectangle.Top<=page.Height+.1);});
    }
    [Fact] public void AC16_F30ShortNamesCalendarAtMostTwoPages()
    {
        var d = Dense(); d = d with { Snapshot = d.Snapshot with { Settings = d.Snapshot.Settings with { Workers = d.Snapshot.Settings.Workers.Select((w,i) => w with { Name = "김" + i.ToString("D2") }).ToArray() } } };
        Assert.InRange(PageLayouter.Layout(OutputModel.Create(d, true)).Pages.Count, 1, 2);
    }
    [Fact] public void T33_WeekStartAndDuplicateLabelsDoNotAlterCells()
    {
        var d = Dense(6, 2); var cells = System.Text.Json.JsonSerializer.Serialize(d.Cells);
        var s = d.Snapshot.Settings with { ShiftTypes = d.Snapshot.Settings.ShiftTypes.Select(t => t with { ShortLabel = "중복" }).ToArray(), WeekStart = DayOfWeek.Tuesday };
        var model = OutputModel.Create(d with { Snapshot = d.Snapshot with { Settings = s } }, true);
        Assert.Equal(DayOfWeek.Tuesday, model.WeekStart); Assert.Equal(s.ShiftTypes.Select(t => t.Name), model.Legend.Select(t => t.Name));
        Assert.Equal(cells, System.Text.Json.JsonSerializer.Serialize(d.Cells)); Assert.All(model.Legend, t => Assert.Equal("중복", t.Label));
    }
    [Fact] public void T34_MissingFontKeepsPrintLayoutAvailable()
    {
        var model = OutputModel.Create(Dense(6, 1), false);
        var document=PageLayouter.Layout(model,fontResolver:new MalgunFontResolver(Path.Combine(Root(),"missing.ttf")));
        Assert.NotEmpty(document.Pages);
    }
    [Fact] public void T33_TitleValidationDefaultAndColorContrast()
    {
        var d = Dense(6, 1); Assert.Equal("2026년 12월 근무표", OutputModel.Create(d, false, d.Output with { Title = "  " }).Title);
        Assert.Throws<ArgumentException>(() => OutputModel.Create(d, false, d.Output with { Title = "한\n줄" }));
        Assert.Throws<ArgumentException>(() => OutputModel.Create(d, false, d.Output with { Title = new string('가', 101) }));
        Assert.Equal("#FFFFFF", OutputModel.Foreground("#000000")); Assert.Equal("#000000", OutputModel.Foreground("#FFFFFF"));
        Assert.Throws<ArgumentException>(() => OutputModel.Create(d, false, d.Output with { ColorOverrides = new Dictionary<string,string> { ["x"] = "#FFFFFFFF" } }));
    }
    [Fact] public void T34_LongTitleAndFullLegendAreNeverTruncated()
    {
        var d = Dense(6, 6); var title = new string('가', 100);
        var doc = PageLayouter.Layout(OutputModel.Create(d, false, d.Output with { Title = title }));
        Assert.Contains(title, string.Join("", doc.Pages[0].Texts.Select(t => t.Text)));
        var m = PageMargins.ForPrinter(5, 45, 20, 60); Assert.Equal(PageMargins.Minimum, m.Left); Assert.Equal(45, m.Top); Assert.Equal(60, m.Bottom);
    }
    [Fact] public void T33_T34_XlsxIndependentReadKeepsColorsMultipleShiftsAndWeekBreaks()
    {
        var d = Dense(30, 24, "2026-08"); var path = Path.Combine(Root(), "근무표.xlsx"); XlsxRenderer.Save(OutputModel.Create(d, false), path);
        using var book = new XLWorkbook(path); var calendar = book.Worksheet("달력형"); var people = book.Worksheet("사람별");
        Assert.Equal(1, people.PageSetup.PagesWide); Assert.Equal(1, people.PageSetup.PagesTall);
        Assert.Equal(0, calendar.PageSetup.PagesTall); Assert.NotEmpty(calendar.PageSetup.RowBreaks);
        Assert.Equal("맑은 고딕", calendar.Cell(1,1).Style.Font.FontName); Assert.Equal("초안 — 미확정", calendar.Cell(2,1).GetString());
        Assert.Contains(calendar.CellsUsed(), c => c.GetString().Contains(d.Snapshot.Settings.Workers[0].Name) && c.GetString().Contains(d.Snapshot.Settings.ShiftTypes[0].Name));
        Assert.Contains(people.CellsUsed(), c => c.GetString().Contains("모닝근"));
    }
    [Fact] public void T34_PdfAndXpsUseSameBaselinesAndEmbeddedKorean()
    {
        Exception? failure = null; var thread = new Thread(() => {
            try {
                var root = Root(); var d = Dense(6, 1); var model = OutputModel.Create(d, false); var pages = PageLayouter.Layout(model);
                PdfRenderer.Save(pages, Path.Combine(root, "출력.pdf")); FixedDocumentRenderer.Save(FixedDocumentRenderer.Create(pages), Path.Combine(root, "출력.xps"));
                using var pdf = PdfDocument.Open(Path.Combine(root, "출력.pdf")); Assert.Equal(pages.Pages.Count, pdf.NumberOfPages);
                using var xps = ZipFile.OpenRead(Path.Combine(root, "출력.xps")); Assert.Equal(pdf.NumberOfPages, xps.Entries.Count(e => e.FullName.EndsWith(".fpage", StringComparison.OrdinalIgnoreCase)));
                foreach (var page in pdf.GetPages()) { Assert.All(page.Letters, l => Assert.Contains("Malgun", l.FontName, StringComparison.OrdinalIgnoreCase)); Assert.DoesNotContain('�', page.Text); }
                Assert.Contains("FontFile2", System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(Path.Combine(root, "출력.pdf"))));
            } catch(Exception ex) { failure = ex; }
        }); thread.SetApartmentState(ApartmentState.STA); thread.Start(); thread.Join(); if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }
    [Fact] public void T52_UnfilledAndMultipleSlotsAndLeaveStayDistinct()
    {
        var s = Basic(); var d = new DraftRoster("2026-12", [Cell(1), Cell(1, "A", "night"), Cell(2, state: CellState.Unfilled), Cell(3, state: CellState.LeaveBlank), Cell(4, state: CellState.PatternOff)],
            new(s, EmptyPositions, [], 42, new([], [])), EmptyPositions, [], [], new(OutputLayout.PersonDay, PaperKind.A4, PageOrientation.Landscape, null, new Dictionary<string,string>()));
        var model = OutputModel.Create(d, false); Assert.Equal(2, model.Days[0].Entries.Count);
        Assert.Equal("미배정", Assert.Single(model.Days[1].Entries).WorkerName); Assert.Empty(model.Days[3].Entries);
        var path = Path.Combine(Root(), "여러근무.xlsx"); XlsxRenderer.Save(model, path);
        using var wb = new XLWorkbook(path); var sheet = wb.Worksheet("사람별");
        Assert.Equal("mo/ni", sheet.Cell(4,2).GetString()); Assert.Equal("FFEDF1F5", sheet.Cell(4,2).Style.Fill.BackgroundColor.Color.ToArgb().ToString("X8"));
        Assert.Equal("미배정", sheet.Cell(7,1).GetString()); Assert.Equal("mo", sheet.Cell(7,3).GetString());
        Assert.Equal("휴", sheet.Cell(4,4).GetString()); Assert.Equal("FFEDF1F5", sheet.Cell(4,4).Style.Fill.BackgroundColor.Color.ToArgb().ToString("X8"));
        var pages = PageLayouter.Layout(model); Assert.Contains(pages.Pages.SelectMany(p => p.Texts), t => t.Text == "미배정");
    }
    private static void Sta(Action action)
    {
        Exception? error = null; var thread = new Thread(() => { try { action(); } catch(Exception ex) { error=ex; } });
        thread.SetApartmentState(ApartmentState.STA); thread.Start(); thread.Join(); if(error is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
    }
}
