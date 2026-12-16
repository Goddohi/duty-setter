using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media.Imaging;
using DutySetter.App.Simple;
using DutySetter.App.Views;
using DutySetter.Output;
using DutySetter.Output.Pdf;
using static DutySetter.App.UiTests.Step5Fixtures;
namespace DutySetter.App.UiTests;
public class PdfRedesignTests
{
    [Fact]
    public Task PrinterReceivesTheSamePdfPageImageAsThePreview()=>UiThread.Run(async()=>
    {
        var window=await Window();
        try
        {
            await Create(window.Roster,OwnPositions);
            window.Navigate("Roster");
            var roster=(SimpleRosterPage)((ContentControl)window.FindName("PageHost")).Content;
            await roster.Ready;
            FixedDocument? printJob=null;
            roster.Printing.SelectPrinter=model=>new("시험용 프린터",model.Options,DutySetter.Output.Layout.PageMargins.Default,job=>printJob=job);
            UiThread.Click(window,"PrintRoster");
            var panel=UiThread.Find<PrintPreviewPanel>(window,"PrintPreviewPanel");
            await panel.LastUpdate;
            var raster=Assert.Single(panel.Prepared!.Pages);
            UiThread.Click(window,"PrintPreview");
            await panel.LastOperation;
            var page=Assert.Single(Assert.IsType<FixedDocument>(printJob).Pages);
            var image=Assert.IsType<Image>(Assert.Single(Assert.IsType<FixedPage>(page.Child).Children));
            var source=Assert.IsAssignableFrom<BitmapSource>(image.Source);
            using var stream=new MemoryStream(raster.Png);
            var preview=BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
            Assert.Equal(preview.PixelWidth,source.PixelWidth);
            Assert.Equal(preview.PixelHeight,source.PixelHeight);
            Assert.Equal(Pixels(preview),Pixels(source));
        }
        finally
        {
            if(AppModal.IsOpen(window))UiThread.Click(window,"ClosePrintPreview");
            window.Close();
        }
    });

    private static byte[] Pixels(BitmapSource source)
    {
        int stride=(source.PixelWidth*source.Format.BitsPerPixel+7)/8;
        var pixels=new byte[stride*source.PixelHeight];
        source.CopyPixels(pixels,stride,0);
        return pixels;
    }
    [Fact]public Task PrintButtonOpensApplicationPreviewBeforeAnyNativeDialog()=>UiThread.Run(async()=>{
        var w=await Window();try{await Create(w.Roster,OwnPositions);w.Navigate("Roster");var page=(SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content;await page.Ready;int native=0;page.Printing.SelectPrinter=_=>{native++;return null;};UiThread.Click(w,"PrintRoster");
            for(int i=0;i<200&&!AppModal.IsOpen(w)&&!page.LastOperation.IsCompleted;i++)await Task.Delay(10);
            Assert.True(AppModal.IsOpen(w));Assert.Equal(0,native);Assert.Equal("Wall",UiThread.Find<ComboBox>(w,"PdfForm").SelectedValue);Assert.Equal("A4",UiThread.Find<ComboBox>(w,"PdfPaper").SelectedValue);Assert.Equal("Landscape",UiThread.Find<ComboBox>(w,"PdfOrientation").SelectedValue);UiThread.Click(w,"ClosePrintPreview");await page.LastOperation;
        }finally{if(AppModal.IsOpen(w))UiThread.Click(w,"ClosePrintPreview");w.Close();}
    });
    [Theory][InlineData(PdfForm.Wall)][InlineData(PdfForm.Calendar)][InlineData(PdfForm.Person)]
    public void PrintFormsHaveRealTextAndNames(PdfForm form)
    {
        var s=Own() with {Workers=Own().Workers.Select((w,i)=>w with {Name="가상"+(char)('A'+i)}).ToArray()};var cells=new[]{Cell(1,"A","weekday","week"),Cell(2,"B","weekday","week")};var draft=new DraftRoster("2026-12",cells,new(s,OwnPositions,[],42,new([],[])),OwnPositions,[],[],new(OutputLayout.Calendar,PaperKind.A4,PageOrientation.Landscape,null,new Dictionary<string,string>()));
        var layout=PdfPrintComposer.Compose(OutputModel.Create(draft,false),new(form,PaperKind.A4,PageOrientation.Landscape,PdfNameMode.Full,new(2026,12,20)));Assert.NotEmpty(layout.Document.Pages);Assert.Contains(layout.Document.Pages.SelectMany(p=>p.Texts),t=>t.Text.Contains("가상A",StringComparison.Ordinal));
        Assert.All(layout.Document.Pages,p=>Assert.NotEmpty(p.Texts));
    }
    [Fact]public Task WindowsRendererReadsTheActualPdfRatherThanAnApproximateWpfDrawing()=>UiThread.Run(async()=>{
        var w=await Window();try{await Create(w.Roster,OwnPositions);var path=Path.Combine(w.Session.Root,"실제-PDF.pdf");DutySetter.Output.Pdf.PdfRenderer.Save(DutySetter.Output.Layout.PageLayouter.Layout(OutputModel.Create(w.Roster.Draft!,false)),path);var bytes=File.ReadAllBytes(path);var pages=await Task.Run(()=>WindowsPdfRasterizer.Render(bytes));Assert.NotEmpty(pages);Assert.All(pages,p=>{Assert.Equal(new byte[]{137,80,78,71,13,10,26,10},p.Png.Take(8));Assert.True(p.Width>500&&p.Height>500);});
        }finally{w.Close();}
    });
}
