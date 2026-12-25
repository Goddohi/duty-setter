using System.Reflection;
using System.Windows.Controls;
using System.Windows.Threading;
using DutySetter.App.Simple;
using DutySetter.App.Views;
using DutySetter.Output;
using DutySetter.Output.Layout;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class PrintBrandingTests
{
    [Fact]
    public void AppMetadataUsesTheKoreanDisplayNameAndPreservesTheExecutableIdentity()
    {
        var app=typeof(MainWindow).Assembly;
        Assert.Equal("근무표",app.GetCustomAttribute<AssemblyTitleAttribute>()?.Title);
        Assert.Equal("근무표",app.GetCustomAttribute<AssemblyProductAttribute>()?.Product);
        Assert.Equal("DutySetter.App",app.GetName().Name);
    }

    [Fact]
    public Task BothModalHeadersAndThePrintPreviewUseTheWindowIcon()=>UiThread.Run(async()=>
    {
        var w=await Window();w.Show();
        try
        {
            Assert.NotNull(w.Icon);
            var message=AppModal.OpenAsync(w,"가상 확인","가상 메시지");
            Assert.Same(w.Icon,UiThread.Find<Image>(w,"ModalAppIcon").Source);
            UiThread.Click(w,"ModalCancel");await message;
            var editor=AppModal.EditorAsync(w,"가상 편집",new StackPanel(),"SaveBrandingFixture","저장",()=>true);
            Assert.Same(w.Icon,UiThread.Find<Image>(w,"ModalAppIcon").Source);
            UiThread.Click(w,"ModalCancel");await editor;
            var preview=PrintPreviewPanel.OpenAsync(w,OutputModel.Create(PdfMatrixTests.Golden(6).Draft,false),new PrintOutputService());
            Assert.Same(w.Icon,UiThread.Find<Image>(w,"PrintPreviewAppIcon").Source);
            UiThread.Click(w,"ClosePrintPreview");await preview;
        }
        finally
        {
            if(AppModal.IsOpen(w))
            {
                try{UiThread.Click(w,"ClosePrintPreview");}
                catch(KeyNotFoundException){UiThread.Click(w,"ModalCancel");}
            }
            w.Close();
        }
    });

    [Fact]
    public Task PreparedPrintRequestUsesTheDefaultKoreanRosterTitle()=>UiThread.Run(async()=>
    {
        var w=await Window();w.Show();
        try
        {
            var model=OutputModel.Create(PdfMatrixTests.Golden(6).Draft,false);
            Assert.Equal("2026년 12월 근무표",model.Title);
            string? requestedName=null;
            int printedPages=0;
            var service=new PrintOutputService
            {
                SelectPrinter=selected=>
                {
                    requestedName=selected.Title;
                    return new PrintDestination("가상 프린터",selected.Options,PageMargins.Default,document=>printedPages=document.Pages.Count);
                }
            };
            var preview=PrintPreviewPanel.OpenAsync(w,model,service);
            var panel=UiThread.Find<PrintPreviewPanel>(w,"PrintPreviewPanel");
            await panel.LastUpdate;
            var prepared=Assert.IsType<PreparedPdf>(panel.Prepared);
            await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
            UiThread.Click(w,"PrintPreview");await panel.LastOperation;
            Assert.Equal("2026년 12월 근무표",requestedName);
            Assert.Equal(prepared.Pages.Count,printedPages);
            UiThread.Click(w,"ClosePrintPreview");await preview;
        }
        finally{if(AppModal.IsOpen(w))UiThread.Click(w,"ClosePrintPreview");w.Close();}
    });
}
