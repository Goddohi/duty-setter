using System.Windows;
using System.Windows.Controls;
using DutySetter.App.Simple;
using DutySetter.App.Views;
using DutySetter.Output;
using DutySetter.Output.Pdf;
using static DutySetter.App.UiTests.Step5Fixtures;
namespace DutySetter.App.UiTests;
public class PdfPreviewQualityTests
{
    [Fact]public void WallWeekDateStripIncludesTheBlankEndColumns()
    {
        var c=PdfMatrixTests.Golden(6);var layout=PdfPrintComposer.Compose(OutputModel.Create(c.Draft,false),new(PdfForm.Wall,PaperKind.A4,PageOrientation.Landscape,PdfNameMode.Full,new(2026,12,20)));Assert.Single(layout.Document.Pages);
        Assert.Equal(5,layout.Document.Pages[0].Rects.Count(r=>r.Fill=="#D9DCE1"&&Math.Abs(r.Width-(841.89-96))<.1));
    }
    [Fact]public void ASharedSlotWithOneOtherMissingSeatDoesNotColorTheAssignedNameAsMissing()
    {
        var c=PdfMatrixTests.Golden(7);var layout=PdfPrintComposer.Compose(OutputModel.Create(c.Draft,false),new(PdfForm.Calendar,PaperKind.A4,PageOrientation.Landscape,PdfNameMode.Full,new(2026,12,20)));
        var texts=layout.Document.Pages.SelectMany(p=>p.Texts).Where(t=>t.RegionKey=="d:2026-12-18").ToArray();Assert.Contains(texts,t=>t.Text.Contains("미배정",StringComparison.Ordinal)&&t.Color=="#B4231A");Assert.DoesNotContain(texts,t=>t.Text.Contains("라유나",StringComparison.Ordinal)&&t.Color=="#B4231A");
    }
    [Fact]public void SameFamilyNamesAlwaysHaveDistinctTwoCharacterAbbreviations()
    {
        var people=new[]{new OutputPerson("fake-a","가하늘"),new OutputPerson("fake-b","가하영"),new OutputPerson("fake-c","나다솔")};var names=PdfPrintComposer.Abbreviations(people,PdfNameMode.Surname);
        Assert.Equal("가늘",names["fake-a"]);Assert.Equal("가영",names["fake-b"]);Assert.Equal("나",names["fake-c"]);
    }
    [Fact]public void AVectorOnlyPageCannotBeSavedAsACompletedPdf()
    {
        var empty=new OutputDocument([new(200,100,[],[new(10,10,180,80,"#FFFFFF")])]);Assert.Throws<InvalidOperationException>(()=>PdfRenderer.Render(empty));
    }
    [Fact]public Task AFailedLayoutCannotExportThePreviousPdfAndSourceCellsRemainUnchanged()=>UiThread.Run(async()=>{
        var fixture=PdfMatrixTests.Golden(7);var w=await Window(fixture.Settings,fixture.Positions);try{
            var store=new DutySetter.Storage.JsonStore(w.Session.Root);await store.SaveAsync("drafts/2026-12.json",fixture.Draft);await w.Roster.OpenMonthAsync("2026-12");w.Navigate("Roster");var roster=(SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content;await roster.Ready;roster.Printing.SelectPrinter=_=>null;
            var path=Path.Combine(w.Session.Root,"이전-PDF.pdf");roster.Printing.SelectPdfPath=_=>path;var source=System.Text.Json.JsonSerializer.Serialize(w.Roster.Draft!.Cells);UiThread.Click(w,"PrintRoster");var preview=UiThread.Find<PrintPreviewPanel>(w,"PrintPreviewPanel");await preview.LastUpdate;Assert.NotNull(preview.Prepared);UiThread.Find<ComboBox>(w,"PdfOutputMethod").SelectedValue="Pdf";UiThread.Click(w,"SavePreviewPdf");await preview.LastOperation;var before=File.ReadAllBytes(path);
            preview.Compose=(_,_)=>throw new InvalidOperationException("가상 배치 실패");UiThread.Find<ComboBox>(w,"PdfPaper").SelectedValue="A3";await preview.LastUpdate;Assert.Null(preview.Prepared);Assert.False(UiThread.Find<Button>(w,"SavePreviewPdf").IsEnabled);UiThread.Click(w,"SavePreviewPdf");await preview.LastOperation;Assert.Equal(before,File.ReadAllBytes(path));Assert.Equal(source,System.Text.Json.JsonSerializer.Serialize(w.Roster.Draft.Cells));UiThread.Click(w,"ClosePrintPreview");await roster.LastOperation;
        }finally{if(AppModal.IsOpen(w))UiThread.Click(w,"ClosePrintPreview");w.Close();}
    });
}
