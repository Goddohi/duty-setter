using System.Windows.Controls;
using System.Windows.Documents;
using DutySetter.App.Simple;
using DutySetter.App.Views;
using DutySetter.Output;
using DutySetter.Output.Layout;
using PdfSharp.Drawing;
using UglyToad.PdfPig;
using static DutySetter.App.UiTests.Step5Fixtures;
namespace DutySetter.App.UiTests;
public class PrintButtonTextTests
{
    [Theory][InlineData("Hancom PDF")][InlineData("Microsoft Print to PDF")]
    public Task ActualPrintButtonPdfContainsFixedKoreanNamesDatesAndFonts(string printer)=>UiThread.Run(async()=>{
        var s=Own() with {Workers=Own().Workers.Select((w,i)=>w with {Name="가상"+(char)('A'+i)}).ToArray()};var w=await Window(s,OwnPositions);
        string before=Environment.CurrentDirectory;var foreign=Path.Combine(w.Session.Root,"다른-실행-위치");Directory.CreateDirectory(foreign);Environment.CurrentDirectory=foreign;
        try{
            await Create(w.Roster,OwnPositions);w.Navigate("Roster");var page=(SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content;await page.Ready;
            var exportRoot=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../../artifacts/simple-ui/print-polish/button-pdf"));Directory.CreateDirectory(exportRoot);var path=Path.Combine(exportRoot,printer+".pdf");int dropped=0;var service=page.Printing;service.SelectPdfPath=_=>path;
            service.SelectPrinter=model=>new(printer,model.Options,PageMargins.Default,_=>{dropped++;Blank(path);}){DriverName=printer};
            UiThread.Click(w,"PrintRoster");var preview=UiThread.Find<PrintPreviewPanel>(w,"PrintPreviewPanel");await preview.LastUpdate;UiThread.Click(w,"PrintPreview");await preview.LastOperation;
            using var pdf=PdfDocument.Open(path);var text=string.Concat(pdf.GetPages().Select(p=>p.Text));
            Assert.Contains("가상A",text);Assert.Contains("2026년",text);Assert.Contains("12월",text);Assert.Contains("1",text);Assert.Contains("가상B",text);Assert.Contains("31",text);Assert.Equal(0,dropped);Assert.Contains("/FontFile2",System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(path)));
            Assert.All(pdf.GetPages(),p=>Assert.NotEmpty(p.Letters));
            // An independent empty vector-only PDF, just like the failing driver result, must fail this check.
            var empty=Path.Combine(w.Session.Root,"빈-반례.pdf");Blank(empty);using var missing=PdfDocument.Open(empty);Assert.DoesNotContain("가상A",string.Concat(missing.GetPages().Select(p=>p.Text)));UiThread.Click(w,"ClosePrintPreview");await page.LastOperation;
        }finally{Environment.CurrentDirectory=before;if(AppModal.IsOpen(w))UiThread.Click(w,"ClosePrintPreview");w.Close();}
    });
    [Fact]public Task PrinterDocumentCarriesExplicitTextBeforeAnyPreviewRender()=>UiThread.Run(async()=>{
        var w=await Window();try{await Create(w.Roster,OwnPositions);var model=OutputModel.Create(w.Roster.Draft!,false);var document=FixedDocumentRenderer.Create(PageLayouter.Layout(model));
            var glyphs=document.Pages.SelectMany(p=>((FixedPage)p.Child).Children.OfType<Glyphs>()).ToArray();Assert.NotEmpty(glyphs);Assert.Contains(glyphs,g=>g.UnicodeString.Contains("2026-12-01",StringComparison.Ordinal));Assert.All(glyphs,g=>Assert.NotNull(g.FontUri));
        }finally{w.Close();}
    });
    private static void Blank(string path){using var pdf=new PdfSharp.Pdf.PdfDocument();var page=pdf.AddPage();using(var g=XGraphics.FromPdfPage(page))g.DrawRectangle(XPens.LightGray,20,20,400,200);pdf.Save(path);}
}
