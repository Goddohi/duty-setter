using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using ClosedXML.Excel;
using DutySetter.App.Simple;
using DutySetter.App.Views;
using DutySetter.Storage;
using UglyToad.PdfPig;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class MonthlyRosterPeopleTests
{
    [Fact]
    public Task CountsUseMonthOverlapAndUpdateWhenManualAssignmentsChange() => UiThread.Run(async () =>
    {
        var (window,page)=await Open();
        try
        {
            string[] expected=["C","D","E","F","G"];
            Assert.Equal(expected.Select(I),VisibleIds(window));
            Assert.Equal("5명",Header(window));
            Assert.Equal("1회",UiThread.Find<TextBlock>(window,"Count_"+I("E")).Text);
            Assert.Equal("0회",UiThread.Find<TextBlock>(window,"Count_"+I("D")).Text);
            foreach(var (worker,note) in new[]{("C","~12/15 퇴사"),("D","12/10~ 입사"),("F","12/31~ 입사"),("G","~12/1 퇴사")})
            {
                var caption=UiThread.Find<TextBlock>(window,"CountEmployment_"+I(worker));
                Assert.Equal(note,caption.Text);
                Assert.True(caption.FontSize<UiThread.Find<TextBlock>(window,"CountName_"+I(worker)).FontSize);
            }

            UiThread.Click(window,$"2026-12-01_{I("E")}_{I("weekday")}");
            UiThread.Click(window,"RemoveCell");
            await page.LastOperation;
            Assert.Equal(new[]{"C","D","F","G"}.Select(I),VisibleIds(window));
            Assert.Equal("4명",Header(window));
            UiThread.Click(window,$"2026-12-01_미배정_{I("weekday")}");
            UiThread.Find<ComboBox>(window,"EditWorker").SelectedValue=I("B");
            UiThread.Click(window,"ApplyCell");
            await page.LastOperation;
            Assert.Equal(new[]{"B","C","D","F","G"}.Select(I),VisibleIds(window));
            Assert.Equal("5명",Header(window));
            Assert.Equal("1회",UiThread.Find<TextBlock>(window,"Count_"+I("B")).Text);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task ExcelPeopleUseTheSameRowsAndKeepCalendarLeave() => UiThread.Run(async () =>
    {
        var (window,page)=await Open();
        try
        {
            string path=Path.Combine(window.Session.Root,"monthly-people.xlsx");
            page.SelectExcelPath=()=>path;
            UiThread.Click(window,"ExcelRoster");
            await page.LastOperation;
            using var book=new XLWorkbook(path);
            var people=book.Worksheet("사람별");
            string[] labels=["가상다온\n~12/15 퇴사","가상라온\n12/10~ 입사","가상마루","가상바다\n12/31~ 입사","가상사랑\n~12/1 퇴사"];
            Assert.Equal(labels,Enumerable.Range(4,5).Select(row=>people.Cell(row,1).GetString()));
            Assert.All(people.CellsUsed(),cell=>
            {
                var value=cell.GetFormattedString();
                Assert.DoesNotContain("가상가온",value);
                Assert.DoesNotContain("가상나래",value);
                Assert.DoesNotContain("가상하늬",value);
            });
            Assert.Equal("당",people.Cell("C4").GetString());
            Assert.Equal("당",people.Cell("B6").GetString());
            Assert.Contains(book.Worksheet("달력형").CellsUsed(),cell=>cell.GetFormattedString()=="가상하늬\n당직 · 휴가");
        }
        finally { window.Close(); }
    });

    [Theory]
    [InlineData("Person")]
    [InlineData("Calendar")]
    public Task PdfFiltersPeopleAndShowsTheEmploymentDates(string form) => UiThread.Run(async () =>
    {
        var (window,page)=await Open();
        try
        {
            var artifacts=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../../artifacts/monthly-roster-people"));
            Directory.CreateDirectory(artifacts);
            string path=Path.Combine(artifacts,form+".pdf");
            page.Printing.SelectPdfPath=_=>path;
            UiThread.Click(window,"PrintRoster");
            var preview=UiThread.Find<PrintPreviewPanel>(window,"PrintPreviewPanel");
            UiThread.Find<ComboBox>(window,"PdfForm").SelectedValue=form;
            await preview.LastUpdate;
            Assert.NotNull(preview.Prepared);
            UiThread.Click(window,"SavePreviewPdf");
            await preview.LastOperation;
            Assert.Equal(preview.Prepared.Bytes,await File.ReadAllBytesAsync(path));

            using var pdf=PdfDocument.Open(path);
            string text=string.Concat(pdf.GetPages().Select(p=>p.Text));
            string compact=string.Concat(text.Where(ch=>!char.IsWhiteSpace(ch)));
            Assert.DoesNotContain("가상가온",compact);
            Assert.DoesNotContain("가상나래",compact);
            Assert.Contains("가상다온",compact);
            Assert.Contains("가상마루",compact);
            Assert.Contains("~12/15퇴사",compact);
            Assert.Contains("12/10~입사",compact);
            if(form=="Person")Assert.DoesNotContain("가상하늬",compact);
            else
            {
                Assert.Contains("가상하늬(휴가)",compact);
                Assert.DoesNotContain("가상하늬0회",compact);
            }
            Assert.All(pdf.GetPages(),sheet=>Assert.All(sheet.Letters,glyph=>
                Assert.True(glyph.GlyphRectangle.Left>=0&&glyph.GlyphRectangle.Right<=sheet.Width&&
                    glyph.GlyphRectangle.Bottom>=0&&glyph.GlyphRectangle.Top<=sheet.Height)));
            File.WriteAllBytes(Path.Combine(artifacts,form+".png"),preview.Prepared.Pages[0].Png);
            UiThread.Click(window,"ClosePrintPreview");
            await page.LastOperation;
        }
        finally
        {
            if(AppModal.IsOpen(window))UiThread.Click(window,"ClosePrintPreview");
            window.Close();
        }
    });

    private static string Header(MainWindow window)=>
        ((DockPanel)UiThread.Find<TextBlock>(window,"CountsTitle").Parent).Children.OfType<TextBlock>().First().Text;

    private static IEnumerable<string> VisibleIds(MainWindow window)=>
        Descendants((DependencyObject)UiThread.Find<ScrollViewer>(window,"CountsScroll").Content).OfType<TextBlock>()
            .Select(AutomationProperties.GetAutomationId).Where(id=>id.StartsWith("CountName_",StringComparison.Ordinal))
            .Select(id=>id["CountName_".Length..]);

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)=>
        LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>().SelectMany(child=>Descendants(child).Prepend(child));

    private static async Task<(MainWindow Window,SimpleRosterPage Page)> Open()
    {
        var settings=Own();
        string[] names=["가상가온","가상나래","가상다온","가상라온","가상마루","가상바다","가상사랑","가상하늬"];
        var workers=names.Select((name,index)=>Worker(((char)('A'+index)).ToString()) with {Name=name,DisplayOrder=index}).ToArray();
        workers[0]=workers[0] with {EmploymentEnd=new(2026,11,30)};
        workers[1]=workers[1] with {EmploymentStart=new(2027,1,1)};
        workers[2]=workers[2] with {EmploymentEnd=D(15)};
        workers[3]=workers[3] with {EmploymentStart=D(10)};
        workers[4]=workers[4] with {EmploymentEnd=new(2026,11,30)};
        workers[5]=workers[5] with {EmploymentStart=D(31)};
        workers[6]=workers[6] with {EmploymentEnd=D(1)};
        workers[7]=workers[7] with {EmploymentEnd=new(2026,11,30)};
        settings=settings with
        {
            Workers=workers,ShiftTypes=[settings.ShiftTypes[0] with {Name="당직",ShortLabel="당"}],
            Tracks=[settings.Tracks[0] with {QueueWorkerIds=workers.Select(person=>person.Id).ToArray()}]
        };
        var opening=EmptyPositions with {QueueNext=new Dictionary<string,string>{[I("week")]=I("C")}};
        var w=await Window(settings,opening);
        var draft=new DraftRoster("2026-12",[
            Cell(1,"E","weekday","week",origin:CellOrigin.Manual),Cell(2,"C","weekday","week"),
            Cell(5,"H","weekday","week",CellState.LeaveBlank)],
            new(settings,opening,[],42,new([],[])),opening,[],[],
            new(OutputLayout.PersonDay,PaperKind.A4,PageOrientation.Landscape,null,new Dictionary<string,string>()));
        await new JsonStore(w.Session.Root).SaveAsync("drafts/2026-12.json",draft);
        Assert.True(await w.Roster.OpenMonthAsync("2026-12"),w.Roster.Message);
        w.Navigate("Roster");
        var page=Assert.IsType<SimpleRosterPage>(((ContentControl)w.FindName("PageHost")).Content);
        await page.Ready;
        return (w,page);
    }
}
