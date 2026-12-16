using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DutySetter.App.Simple;
using DutySetter.App.Views;
using DutySetter.Storage;
using static DutySetter.App.UiTests.Step5Fixtures;
namespace DutySetter.App.UiTests;
public class PdfPreviewCaptureTests
{
    [Fact]public Task ActualPdfPreviewScreensAndNavigationCapture()=>UiThread.Run(async()=>{
        var fixture=PdfMatrixTests.Golden(30);var w=await Window(fixture.Settings,fixture.Positions);w.Width=1280;w.Height=820;w.Show();
        try{
            await new JsonStore(w.Session.Root).SaveAsync("drafts/2026-12.json",fixture.Draft);await w.Roster.OpenMonthAsync("2026-12");w.Navigate("Roster");var roster=(SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content;await roster.Ready;roster.Printing.SelectPrinter=_=>null;UiThread.Click(w,"PrintRoster");var panel=UiThread.Find<PrintPreviewPanel>(w,"PrintPreviewPanel");await panel.LastUpdate;await Capture(w,"preview-wall");
            var viewport=UiThread.Find<ScrollViewer>(w,"PdfViewport");var pageImage=UiThread.Find<Image>(w,"PdfPageImage");Assert.True(pageImage.ActualWidth>0&&pageImage.ActualHeight>0);Assert.Equal(0,viewport.ScrollableWidth);Assert.Equal(0,viewport.ScrollableHeight);
            UiThread.Find<ComboBox>(w,"PdfForm").SelectedValue="Calendar";UiThread.Find<ComboBox>(w,"PdfNames").SelectedValue="Surname";await panel.LastUpdate;await Capture(w,"preview-calendar");
            UiThread.Find<ComboBox>(w,"PdfOutputMethod").SelectedValue="Pdf";await Capture(w,"preview-output-method-pdf");
            UiThread.Find<ComboBox>(w,"PdfOutputMethod").SelectedValue="Print";
            UiThread.Find<ComboBox>(w,"PdfForm").SelectedValue="Person";UiThread.Find<ComboBox>(w,"PdfNames").SelectedValue="Full";await panel.LastUpdate;Assert.True(panel.Prepared!.Pages.Count>1);var frozen=panel.Prepared.Bytes;UiThread.Click(w,"NextPdfPage");Assert.StartsWith("2 /",UiThread.Find<TextBlock>(w,"PdfPageNumber").Text);UiThread.Find<Slider>(w,"PdfZoom").Value=150;Assert.Same(frozen,panel.Prepared.Bytes);await Capture(w,"preview-person-page2-zoom");UiThread.Click(w,"PreviousPdfPage");UiThread.Click(w,"FitPdfWidth");await Capture(w,"preview-person");UiThread.Click(w,"ClosePrintPreview");await roster.LastOperation;
        }finally{if(AppModal.IsOpen(w))UiThread.Click(w,"ClosePrintPreview");w.Close();}
    });
    private static async Task Capture(MainWindow window,string name)
    {
        await window.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);window.UpdateLayout();var surface=(FrameworkElement)window.Content;var bitmap=new RenderTargetBitmap((int)Math.Ceiling(surface.ActualWidth),(int)Math.Ceiling(surface.ActualHeight),96,96,PixelFormats.Pbgra32);bitmap.Render(surface);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../../artifacts/pdf-redesign/screens"));Directory.CreateDirectory(root);using var stream=File.Create(Path.Combine(root,name+".png"));encoder.Save(stream);
    }
}
