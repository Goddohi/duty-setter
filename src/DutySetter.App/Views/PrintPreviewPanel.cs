using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DutySetter.App.Simple;
using DutySetter.Domain.Model;
using DutySetter.Output;
using DutySetter.Output.Pdf;
namespace DutySetter.App.Views;
public sealed record PreparedPdf(PdfPrintSettings Settings,PdfPrintLayout Layout,byte[] Bytes,IReadOnlyList<PdfRasterPage> Pages);
public sealed class PrintPreviewPanel : UserControl,IDisposable
{
    private enum ZoomFit { Page,Width,Manual }
    private readonly OutputModel source;
    private readonly PrintOutputService printing;
    private readonly ComboBox form,paper,orientation,names,outputMethod;
    private readonly Image image=new(){Margin=new(24),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top};
    private readonly ScrollViewer viewport=new(){HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=SimpleUi.Brush("#9AA0AA")};
    private readonly TextBlock status=SimpleUi.Text("",13),pageLabel=SimpleUi.Text("",13),zoomLabel=SimpleUi.Text("",12);
    private readonly Button save,print,previous,next;
    private readonly Slider zoom=new(){Minimum=25,Maximum=200,Value=100,Width=120,Margin=new(10,0,6,0)};
    private CancellationTokenSource? rendering;
    private int revision,index;
    private ZoomFit zoomFit=ZoomFit.Page;
    private bool initialized,disposed,busy,fallbackPrint;
    public Task LastUpdate {get;private set;}=Task.CompletedTask;
    public Task LastOperation {get;private set;}=Task.CompletedTask;
    public PreparedPdf? Prepared {get;private set;}
    public Func<OutputModel,PdfPrintSettings,PdfPrintLayout> Compose {get;set;}=PdfPrintComposer.Compose;
    public event Action? Closed;
    public PrintPreviewPanel(OutputModel model,PrintOutputService output)
    {
        source=model;printing=output;FlowUi.Id(this,"PrintPreviewPanel");
        var root=new Grid();root.RowDefinitions.Add(new(){Height=GridLength.Auto});root.RowDefinitions.Add(new(){Height=new(1,GridUnitType.Star)});root.RowDefinitions.Add(new(){Height=GridLength.Auto});Content=root;
        var heading=new DockPanel{Margin=new(24,18,18,12)};var close=SimpleUi.Button("ClosePrintPreview","닫기",Close);close.Margin=new(0);DockPanel.SetDock(close,Dock.Right);heading.Children.Add(close);heading.Children.Add(SimpleUi.Text("인쇄 미리보기",22,true));root.Children.Add(heading);
        var middle=new Grid();middle.ColumnDefinitions.Add(new(){Width=new(230)});middle.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});Grid.SetRow(middle,1);root.Children.Add(middle);
        var settings=new StackPanel{Margin=new(24,8,20,12)};
        form=FlowUi.Choice("PdfForm",[("Wall","벽걸이형"),("Calendar","달력형"),("Person","사람별")],"Wall");
        paper=FlowUi.Choice("PdfPaper",[("A4","A4"),("A3","A3")],"A4");orientation=FlowUi.Choice("PdfOrientation",[("Landscape","가로"),("Portrait","세로")],"Landscape");names=FlowUi.Choice("PdfNames",[("Full","전체 이름"),("Surname","성만 · 겹치면 구분")],"Full");
        foreach(var (label,box) in new[]{("양식",form),("용지",paper),("방향",orientation),("이름 표시",names)}){box.MinWidth=180;box.Margin=new(0,0,0,16);settings.Children.Add(SimpleUi.Label(label,box));box.SelectionChanged+=(_,_)=>{if(initialized)LastUpdate=RefreshAsync();};}
        var help=SimpleUi.Text("벽걸이형은 한 달을 한 장으로 봅니다. 이름이 많은 경우 큰 용지를 선택해 주세요. 성만 표시하면 아래에 약어를 함께 적습니다.",12);help.Foreground=SimpleUi.Brush("#8A919E");settings.Children.Add(help);settings.Children.Add(FlowUi.Id(status,"PdfPreviewStatus"));middle.Children.Add(settings);
        var right=new DockPanel();Grid.SetColumn(right,1);middle.Children.Add(right);var toolbar=new WrapPanel{Background=SimpleUi.Brush("#F4F5F7"),Margin=new(0,0,0,0)};
        previous=SimpleUi.Button("PreviousPdfPage","‹",()=>Move(-1));next=SimpleUi.Button("NextPdfPage","›",()=>Move(1));toolbar.Children.Add(previous);pageLabel.Margin=new(8,12,8,0);toolbar.Children.Add(FlowUi.Id(pageLabel,"PdfPageNumber"));toolbar.Children.Add(next);
        toolbar.Children.Add(SimpleUi.Button("FitPdfPage","쪽 맞춤",()=>{zoomFit=ZoomFit.Page;Display();}));
        toolbar.Children.Add(SimpleUi.Button("FitPdfWidth","폭에 맞춤",()=>{zoomFit=ZoomFit.Width;Display();}));zoom.VerticalAlignment=VerticalAlignment.Center;toolbar.Children.Add(FlowUi.Id(zoom,"PdfZoom"));zoomLabel.Margin=new(0,12,0,0);toolbar.Children.Add(zoomLabel);DockPanel.SetDock(toolbar,Dock.Top);right.Children.Add(toolbar);viewport.Content=FlowUi.Id(image,"PdfPageImage");right.Children.Add(FlowUi.Id(viewport,"PdfViewport"));
        zoom.ValueChanged+=(_,_)=>{if(!initialized)return;zoomFit=ZoomFit.Manual;DisplaySize();};viewport.SizeChanged+=(_,_)=>DisplaySize();
        var footer=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Margin=new(24,14,24,18)};
        var methodLabel=SimpleUi.Text("출력 방식",13);methodLabel.VerticalAlignment=VerticalAlignment.Center;methodLabel.Margin=new(0,0,8,0);
        outputMethod=FlowUi.Choice("PdfOutputMethod",[("Print","인쇄"),("Pdf","PDF 파일로 저장")],"Print");
        outputMethod.Width=148;outputMethod.Margin=new(0,0,12,0);outputMethod.VerticalAlignment=VerticalAlignment.Center;
        outputMethod.ToolTip="PDF 파일로 저장하면 프린터를 선택하지 않고 한글 글꼴을 포함한 파일을 저장합니다.";
        System.Windows.Automation.AutomationProperties.SetName(outputMethod,"출력 방식");
        save=SimpleUi.Button("SavePreviewPdf","PDF로 저장",()=>LastOperation=ExecuteAsync(SaveAsync),true);
        print=SimpleUi.Button("PrintPreview","인쇄",()=>LastOperation=ExecuteAsync(PrintAsync),true);
        footer.Children.Add(methodLabel);footer.Children.Add(outputMethod);footer.Children.Add(save);footer.Children.Add(print);
        outputMethod.SelectionChanged+=(_,_)=>Buttons();
        Grid.SetRow(footer,2);root.Children.Add(footer);
        initialized=true;LastUpdate=RefreshAsync();
    }
    private PdfPrintSettings Options()=>new(Enum.Parse<PdfForm>(FlowUi.Value(form)!),Enum.Parse<PaperKind>(FlowUi.Value(paper)!),Enum.Parse<PageOrientation>(FlowUi.Value(orientation)!),Enum.Parse<PdfNameMode>(FlowUi.Value(names)!),DateOnly.FromDateTime(DateTime.Today));
    private OutputModel Actual(PdfPrintSettings settings)=>source with {Options=source.Options with {Paper=settings.Paper,Orientation=settings.Orientation,Layout=settings.Form==PdfForm.Person?OutputLayout.PersonDay:OutputLayout.Calendar}};
    private async Task RefreshAsync()
    {
        rendering?.Cancel();rendering?.Dispose();rendering=new();var token=rendering.Token;int current=++revision;var options=Options();Prepared=null;fallbackPrint=false;image.Source=null;status.Text="미리보기를 준비하고 있습니다…";Buttons();
        try
        {
            var prepared=await Task.Run(()=>{var layout=Compose(Actual(options),options);token.ThrowIfCancellationRequested();var bytes=PdfRenderer.Render(layout.Document);token.ThrowIfCancellationRequested();var pages=WindowsPdfRasterizer.Render(bytes,2,token);return new PreparedPdf(options,layout,bytes,pages);},token);
            if(disposed||current!=revision||token.IsCancellationRequested)return;Prepared=prepared;index=0;status.Text=prepared.Pages.Count+"쪽 · "+(source.Confirmed?"확정":"초안 · 미확정");Display();
        }
        catch(OperationCanceledException){ }
        catch(FileNotFoundException){if(current==revision){fallbackPrint=true;status.Text="맑은 고딕 글꼴을 확인해 주세요. PDF 저장은 사용할 수 없으며 프린터에서는 대체 글꼴로 인쇄할 수 있습니다.";}}
        catch(Exception){if(current==revision)status.Text="미리보기를 만들지 못했습니다. 용지나 이름 표시를 바꾼 뒤 다시 시도해 주세요.";}
        finally{if(!disposed&&current==revision)Buttons();}
    }
    private void Buttons()
    {
        bool savePdf=FlowUi.Value(outputMethod)=="Pdf";
        outputMethod.IsEnabled=!busy;
        save.Visibility=savePdf?Visibility.Visible:Visibility.Collapsed;
        print.Visibility=savePdf?Visibility.Collapsed:Visibility.Visible;
        save.IsEnabled=savePdf&&!busy&&Prepared is not null;
        print.IsEnabled=!savePdf&&!busy&&(Prepared is not null||fallbackPrint);
        print.Content=fallbackPrint?"대체 글꼴로 인쇄":"인쇄";
        previous.IsEnabled=Prepared is not null&&index>0;
        next.IsEnabled=Prepared is not null&&index+1<Prepared.Pages.Count;
    }
    private void Move(int delta){if(Prepared is null)return;index=Math.Clamp(index+delta,0,Prepared.Pages.Count-1);Display();}
    private void Display()
    {
        if(Prepared is null)return;image.Source=FixedDocumentRenderer.DecodePdfPage(Prepared.Pages[index]);pageLabel.Text=$"{index+1} / {Prepared.Pages.Count}";DisplaySize();Buttons();viewport.ScrollToTop();
    }
    private void DisplaySize()
    {
        if(Prepared is null)return;
        var page=Prepared.Layout.Document.Pages[index];
        double baseWidth=page.Width*4/3,baseHeight=page.Height*4/3;
        double widthRatio=(viewport.ActualWidth-64)/baseWidth,heightRatio=(viewport.ActualHeight-56)/baseHeight;
        double percent=zoomFit switch {ZoomFit.Page=>Math.Clamp(Math.Min(widthRatio,heightRatio)*100,5,200),ZoomFit.Width=>Math.Clamp(widthRatio*100,5,200),_=>zoom.Value};
        image.Width=baseWidth*percent/100;image.Height=baseHeight*percent/100;zoomLabel.Text=Math.Round(percent)+"%";
    }
    private async Task ExecuteAsync(Func<Task> operation)
    {
        if(busy||disposed)return;busy=true;Buttons();try{await operation();}catch(Exception ex){status.Text=ex is FileNotFoundException?"맑은 고딕 글꼴을 확인해 주세요.":ex is InvalidOperationException?ex.Message:"출력하지 못했습니다. 다시 시도해 주세요.";}finally{busy=false;Buttons();}
    }
    private Task SaveAsync()=>Prepared is { } document?printing.SavePreparedPdfAsync(Actual(document.Settings),document.Bytes):Task.CompletedTask;
    private Task PrintAsync()
    {
        if(Prepared is { } document)return printing.PrintPreparedAsync(Actual(document.Settings),document);
        if(!fallbackPrint)return Task.CompletedTask;
        var settings=Options();
        return printing.PrintWithFallbackFontAsync(Actual(settings),settings);
    }
    private void Close(){if(!busy)Closed?.Invoke();}
    public void Dispose(){disposed=true;rendering?.Cancel();rendering?.Dispose();rendering=null;Prepared=null;image.Source=null;}
    public static Task OpenAsync(Window owner,OutputModel model,PrintOutputService printing)
    {
        if(owner.Content is not Grid host)throw new InvalidOperationException("미리보기를 열 수 없습니다.");
        var done=new TaskCompletionSource();var prior=Keyboard.FocusedElement;var overlay=FlowUi.Id(new Grid{Background=SimpleUi.Brush("#991B1F27"),Margin=new(0)},"AppModal");Grid.SetColumnSpan(overlay,99);Grid.SetRowSpan(overlay,99);Panel.SetZIndex(overlay,1000);
        var preview=new PrintPreviewPanel(model,printing);var card=SimpleUi.Card(preview);card.Margin=new(24);card.Padding=new(0);card.MaxWidth=1440;overlay.Children.Add(card);
        void Close(){preview.Dispose();host.Children.Remove(overlay);prior?.Focus();done.TrySetResult();}
        preview.Closed+=Close;overlay.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){preview.Close();e.Handled=true;}};KeyboardNavigation.SetTabNavigation(overlay,KeyboardNavigationMode.Cycle);host.Children.Add(overlay);return done.Task;
    }
}
