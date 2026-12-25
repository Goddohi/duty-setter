using System.Windows.Controls;
using System.Windows.Documents;
using DutySetter.App.Simple;
using DutySetter.App.Views;
using DutySetter.Output.Layout;
using UglyToad.PdfPig;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class PrintQaRegressionTests
{
    [Fact]
    public Task ExplicitPdfMethodSavesSearchablePdfWithAnUnrecognisedDriver()=>WithPreview(async(window,roster,panel)=>
    {
        int dialogs=0,spooled=0;
        var path=Path.Combine(window.Session.Root,"가상-PDF.pdf");
        roster.Printing.SelectPrinter=model=>{dialogs++;return new("가상 변환기",model.Options,PageMargins.Default,_=>spooled++){DriverName="Adobe PDF Converter"};};
        roster.Printing.SelectPdfPath=_=>path;
        var method=UiThread.Find<ComboBox>(window,"PdfOutputMethod");
        Assert.Equal("Print",method.SelectedValue);
        method.SelectedValue="Pdf";window.UpdateLayout();
        var save=UiThread.Find<Button>(window,"SavePreviewPdf");
        Assert.True(save.IsVisible&&save.IsEnabled);
        UiThread.Click(window,"SavePreviewPdf");await panel.LastOperation;
        Assert.Equal(0,dialogs);
        Assert.Equal(0,spooled);
        using var document=PdfDocument.Open(path);
        var page=Assert.Single(document.GetPages());
        Assert.Contains("1가하늘2나도윤",page.Text);
        Assert.Contains("/FontFile2",System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(path)));
        method.SelectedValue="Print";
        UiThread.Click(window,"PrintPreview");await panel.LastOperation;
        Assert.Equal(1,dialogs);
        Assert.Equal(1,spooled);
    });

    [Fact]
    public Task PreparedDocumentFitsTheAsymmetricImageableRectangle()=>WithPreview(async(window,roster,panel)=>
    {
        FixedDocument? job=null;
        roster.Printing.SelectPrinter=model=>new("가상 프린터",model.Options,new(72,54,36,90),document=>job=document);
        UiThread.Click(window,"PrintPreview");await panel.LastOperation;
        var page=Assert.IsType<FixedPage>(Assert.Single(Assert.IsType<FixedDocument>(job).Pages).Child);
        var image=Assert.IsType<Image>(Assert.Single(page.Children));
        double left=FixedPage.GetLeft(image),top=FixedPage.GetTop(image);
        Assert.True(left>=96&&top>=72);
        Assert.True(left+image.Width<=page.Width-48+.001&&top+image.Height<=page.Height-120+.001);
        Assert.Equal(841.89/595.276,image.Width/image.Height,5);
    });

    [Theory]
    [InlineData("가상 문서 저장","Microsoft Print To PDF",true)]
    [InlineData("가상 문서 저장","Hancom PDF",true)]
    [InlineData("가상 PDF 사무실","가상 레이저 드라이버",false)]
    public Task PrintRoutingUsesDriverRatherThanQueueCaption(string caption,string driver,bool pdf)=>WithPreview(async(window,roster,panel)=>
    {
        int spooled=0,saves=0;
        var path=Path.Combine(window.Session.Root,"가상-검색-출력.pdf");
        roster.Printing.SelectPrinter=model=>new(caption,model.Options,PageMargins.Default,_=>spooled++){DriverName=driver};
        roster.Printing.SelectPdfPath=_=>{saves++;return path;};
        UiThread.Click(window,"PrintPreview");await panel.LastOperation;
        Assert.Equal(pdf?1:0,saves);
        Assert.Equal(pdf?0:1,spooled);
        if(pdf)
        {
            using var document=PdfDocument.Open(path);
            Assert.Contains("가하늘",document.GetPage(1).Text);
            Assert.Contains("/FontFile2",System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(path)));
        }
    });

    [Fact]
    public Task AlternativeFontPrintKeepsWallFormAndSurnameDisplay()=>WithPreview(async(window,roster,panel)=>
    {
        var compose=panel.Compose;
        panel.Compose=(_,_)=>throw new FileNotFoundException("가상 글꼴 누락");
        UiThread.Find<ComboBox>(window,"PdfNames").SelectedValue="Surname";await panel.LastUpdate;
        Assert.False(UiThread.Find<Button>(window,"SavePreviewPdf").IsEnabled);
        panel.Compose=compose;
        FixedDocument? printed=null;
        roster.Printing.SelectPrinter=model=>new("가상 프린터",model.Options,PageMargins.Default,document=>printed=document);
        UiThread.Click(window,"PrintPreview");await panel.LastOperation;
        var page=Assert.IsType<FixedPage>(Assert.Single(Assert.IsType<FixedDocument>(printed).Pages).Child);
        var runs=page.Children.OfType<Glyphs>().ToArray();
        Assert.Contains(runs,g=>g.UnicodeString=="12월");
        Assert.Contains(runs,g=>g.UnicodeString=="가");
        Assert.Contains(runs,g=>g.UnicodeString.Contains("가 = 가하늘"));
        Assert.DoesNotContain(runs,g=>g.UnicodeString=="가하늘");
    });

    private static Task WithPreview(Func<DutySetter.App.MainWindow,SimpleRosterPage,PrintPreviewPanel,Task> test)=>UiThread.Run(async()=>
    {
        var fixture=PdfMatrixTests.Golden(6);
        var window=await Window(fixture.Settings,fixture.Positions);window.Show();
        try
        {
            await new DutySetter.Storage.JsonStore(window.Session.Root).SaveAsync("drafts/2026-12.json",fixture.Draft);
            Assert.True(await window.Roster.OpenMonthAsync("2026-12"));
            window.Navigate("Roster");
            var roster=(SimpleRosterPage)((ContentControl)window.FindName("PageHost")).Content;
            await roster.Ready;
            UiThread.Click(window,"PrintRoster");
            var preview=UiThread.Find<PrintPreviewPanel>(window,"PrintPreviewPanel");
            await preview.LastUpdate;
            await test(window,roster,preview);
        }
        finally
        {
            if(AppModal.IsOpen(window))UiThread.Click(window,"ClosePrintPreview");
            window.Close();
        }
    });
}
