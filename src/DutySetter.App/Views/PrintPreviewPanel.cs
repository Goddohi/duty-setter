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
    private readonly ComboBox form,paper,names,outputMethod;
    private PageOrientation orientation=PageOrientation.Landscape;
    private readonly Image image=new(){HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top};
    private readonly ScrollViewer viewport=new(){HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=SimpleUi.Tone("PaperWell")};
    private readonly TextBlock status=SimpleUi.Copy("",13),pageLabel=SimpleUi.Copy("",13,true),zoomLabel=SimpleUi.Copy("",13,true),headerStatus=SimpleUi.Copy("",13);
    private readonly Button save,print,previous,next;
    private readonly Slider zoom=new(){Minimum=25,Maximum=200,Value=100,Width=120,Margin=new(10,0,6,0)};
    private CancellationTokenSource? rendering;
    private int revision,index;
    private ZoomFit zoomFit=ZoomFit.Page;
    private bool initialized,disposed,busy,fallbackPrint,updatingZoom;
    public Task LastUpdate {get;private set;}=Task.CompletedTask;
    public Task LastOperation {get;private set;}=Task.CompletedTask;
    public PreparedPdf? Prepared {get;private set;}
    public Func<OutputModel,PdfPrintSettings,PdfPrintLayout> Compose {get;set;}=PdfPrintComposer.Compose;
    public event Action? Closed;
    public PrintPreviewPanel(OutputModel model,PrintOutputService output)
    {
        source=model;printing=output;FlowUi.Id(this,"PrintPreviewPanel");
        var root=new Grid();root.RowDefinitions.Add(new(){Height=GridLength.Auto});root.RowDefinitions.Add(new(){Height=new(1,GridUnitType.Star)});root.RowDefinitions.Add(new(){Height=GridLength.Auto});Content=root;
        var heading=new DockPanel{Height=67,Margin=new(24,0,24,0)};
        var close=SimpleUi.Decorate(SimpleUi.Button("ClosePrintPreview","닫기",Close),"Close",true,"GhostButton");close.Width=36;close.Margin=new(0);close.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(close,Dock.Right);heading.Children.Add(close);
        var headingContent=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        headingContent.Children.Add(SimpleUi.AppIcon("PrintPreviewAppIcon"));
        headingContent.Children.Add(SimpleUi.Copy("인쇄 미리보기",20,true));
        var statusBadge=model.Confirmed?SimpleUi.Status("확정","Completed","SuccessBackground","SuccessText"):SimpleUi.Status("초안","Edit","DraftBackground","DraftText");
        statusBadge.Margin=new(12,0,8,0);headingContent.Children.Add(statusBadge);headerStatus.Foreground=SimpleUi.Tone("TextSecondary");headerStatus.VerticalAlignment=VerticalAlignment.Center;headingContent.Children.Add(headerStatus);
        heading.Children.Add(headingContent);
        root.Children.Add(new Border{Child=heading,BorderBrush=SimpleUi.Tone("BorderDefault"),BorderThickness=new(0,0,0,1)});
        var middle=new Grid();middle.ColumnDefinitions.Add(new(){Width=new(252)});middle.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});Grid.SetRow(middle,1);root.Children.Add(middle);
        var settings=new StackPanel{Margin=new(24,24,24,12)};
        form=FlowUi.Choice("PdfForm",[("Wall","벽걸이형"),("Calendar","달력형"),("Person","사람별")],"Wall");
        paper=FlowUi.Choice("PdfPaper",[("A4","A4"),("A3","A3")],"A4");
        names=FlowUi.Choice("PdfNames",[("Full","전체 이름"),("Surname","성만 · 겹치면 구분")],"Full");
        void Choice(string label,ComboBox box)
        {
            settings.Children.Add(SimpleUi.Copy(label,13,true));box.MinWidth=180;box.Margin=new(0,5,0,16);settings.Children.Add(box);
            box.SelectionChanged+=(_,_)=>{if(initialized)LastUpdate=RefreshAsync();};
        }
        Choice("양식",form);Choice("용지",paper);
        settings.Children.Add(SimpleUi.Copy("방향",13,true));
        var group=FlowUi.Id(new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,8,0,19)},"PdfOrientation");
        System.Windows.Automation.AutomationProperties.SetName(group,"방향");
        KeyboardNavigation.SetTabNavigation(group,KeyboardNavigationMode.Once);
        RadioButton Direction(PageOrientation value,string caption)
        {
            var item=FlowUi.Id(new RadioButton{Content=caption,GroupName="PdfOrientation",Margin=new(0,0,24,0),IsChecked=orientation==value},"PdfDirection"+value);
            item.SetResourceReference(StyleProperty,"RelationOption");
            item.Checked+=(_,_)=>{if(orientation==value)return;orientation=value;if(initialized)LastUpdate=RefreshAsync();};
            item.PreviewMouseLeftButtonDown+=(_,e)=>{item.IsChecked=true;item.Focus();e.Handled=true;};
            return item;
        }
        var landscape=Direction(PageOrientation.Landscape,"가로");
        var portrait=Direction(PageOrientation.Portrait,"세로");
        group.Children.Add(landscape);group.Children.Add(portrait);settings.Children.Add(group);
        group.PreviewKeyDown+=(_,e)=>
        {
            if(e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down))return;
            var next=orientation==PageOrientation.Landscape?portrait:landscape;
            next.IsChecked=true;next.Focus();e.Handled=true;
        };
        Choice("이름 표시",names);
        var help=SimpleUi.Copy("벽걸이형은 한 달을 한 장으로 봅니다. 이름이 겹치면 A3 용지를 선택하거나 성만 표시하세요.",13);help.Foreground=SimpleUi.Tone("TextSecondary");settings.Children.Add(help);
        status.Foreground=SimpleUi.Tone("WarningText");status.Margin=new(0,12,0,0);settings.Children.Add(FlowUi.Id(status,"PdfPreviewStatus"));
        middle.Children.Add(new Border{Child=new ScrollViewer{Content=settings,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},BorderBrush=SimpleUi.Tone("BorderDefault"),BorderThickness=new(0,0,1,0)});
        var right=new DockPanel();Grid.SetColumn(right,1);middle.Children.Add(right);
        var toolbar=new Grid{Background=SimpleUi.Tone("TableHeader"),MinHeight=56};
        var pager=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,Margin=new(20,0,20,0)};
        pageLabel.MinWidth=58;pageLabel.VerticalAlignment=VerticalAlignment.Center;pageLabel.TextAlignment=TextAlignment.Center;pager.Children.Add(FlowUi.Id(pageLabel,"PdfPageNumber"));toolbar.Children.Add(pager);
        previous=SimpleUi.Decorate(SimpleUi.Button("PreviousPdfPage","이전 쪽",()=>Move(-1)),"ChevronLeft",true,"IconButton");previous.Margin=new(0);pager.Children.Insert(0,previous);
        next=SimpleUi.Decorate(SimpleUi.Button("NextPdfPage","다음 쪽",()=>Move(1)),"ChevronRight",true,"IconButton");next.Margin=new(0);pager.Children.Add(next);
        var fitPage=SimpleUi.Button("FitPdfPage","쪽 맞춤",()=>{zoomFit=ZoomFit.Page;Display();});
        var fitWidth=SimpleUi.Button("FitPdfWidth","폭에 맞춤",()=>{zoomFit=ZoomFit.Width;Display();});
        void MarkFit(){UiChrome.SetSelected(fitPage,zoomFit==ZoomFit.Page);UiChrome.SetSelected(fitWidth,zoomFit==ZoomFit.Width);}
        MarkFit();fitPage.Click+=(_,_)=>MarkFit();fitWidth.Click+=(_,_)=>MarkFit();
        var fit=SimpleUi.Segments([fitPage,fitWidth]);fit.HorizontalAlignment=HorizontalAlignment.Center;toolbar.Children.Add(fit);
        var scale=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,Margin=new(20,0,20,0)};
        zoom.VerticalAlignment=VerticalAlignment.Center;zoom.SetResourceReference(StyleProperty,"PreviewZoom");scale.Children.Add(FlowUi.Id(zoom,"PdfZoom"));zoomLabel.MinWidth=42;zoomLabel.VerticalAlignment=VerticalAlignment.Center;zoomLabel.TextAlignment=TextAlignment.Right;scale.Children.Add(zoomLabel);toolbar.Children.Add(scale);
        var toolbarFrame=new Border{Child=toolbar,BorderBrush=SimpleUi.Tone("BorderDefault"),BorderThickness=new(0,0,0,1)};
        DockPanel.SetDock(toolbarFrame,Dock.Top);right.Children.Add(toolbarFrame);
        var paperLayer=new Grid{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,Margin=new(24,18,24,18)};
        var paperShadow=new Border{Background=SimpleUi.Tone("Surface"),IsHitTestVisible=false};paperShadow.SetResourceReference(EffectProperty,"PaperShadow");paperLayer.Children.Add(paperShadow);
        paperLayer.Children.Add(FlowUi.Id(image,"PdfPageImage"));viewport.Content=paperLayer;right.Children.Add(FlowUi.Id(viewport,"PdfViewport"));
        zoom.ValueChanged+=(_,_)=>{if(!initialized||updatingZoom)return;zoomFit=ZoomFit.Manual;MarkFit();DisplaySize();};
        viewport.ScrollChanged+=(_,e)=>{if(e.OriginalSource==viewport&&(e.ViewportWidthChange!=0||e.ViewportHeightChange!=0))DisplaySize();};
        var footer=new DockPanel{Margin=new(24,0,24,0),Height=67};
        var method=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        var methodLabel=SimpleUi.Copy("출력 방식",13,true);methodLabel.VerticalAlignment=VerticalAlignment.Center;methodLabel.Margin=new(0,0,12,0);
        outputMethod=FlowUi.Choice("PdfOutputMethod",[("Print","인쇄"),("Pdf","PDF 파일로 저장")],"Print");
        outputMethod.Width=168;outputMethod.Margin=new(0);outputMethod.VerticalAlignment=VerticalAlignment.Center;
        outputMethod.ToolTip="PDF 파일로 저장하면 프린터를 선택하지 않고 한글 글꼴을 포함한 파일을 저장합니다.";
        System.Windows.Automation.AutomationProperties.SetName(outputMethod,"출력 방식");
        save=SimpleUi.Decorate(SimpleUi.Button("SavePreviewPdf","PDF로 저장",()=>LastOperation=ExecuteAsync(SaveAsync),true),"Save");
        print=SimpleUi.Decorate(SimpleUi.Button("PrintPreview","인쇄",()=>LastOperation=ExecuteAsync(PrintAsync),true),"Print");
        var controls=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Right};
        var back=SimpleUi.Button("ClosePrintPreviewFooter","닫기",Close);back.Margin=new(0,0,8,0);controls.Children.Add(back);
        foreach(var button in new[]{save,print}){button.Margin=new(0);controls.Children.Add(button);}
        method.Children.Add(methodLabel);method.Children.Add(outputMethod);DockPanel.SetDock(method,Dock.Left);footer.Children.Add(method);footer.Children.Add(controls);
        outputMethod.SelectionChanged+=(_,_)=>Buttons();
        var footerFrame=new Border{Child=footer,BorderBrush=SimpleUi.Tone("BorderDefault"),BorderThickness=new(0,1,0,0)};
        Grid.SetRow(footerFrame,2);root.Children.Add(footerFrame);
        initialized=true;LastUpdate=RefreshAsync();
    }
    private PdfPrintSettings Options()=>new(Enum.Parse<PdfForm>(FlowUi.Value(form)!),Enum.Parse<PaperKind>(FlowUi.Value(paper)!),orientation,Enum.Parse<PdfNameMode>(FlowUi.Value(names)!),DateOnly.FromDateTime(DateTime.Today));
    private OutputModel Actual(PdfPrintSettings settings)=>source with {Options=source.Options with {Paper=settings.Paper,Orientation=settings.Orientation,Layout=settings.Form==PdfForm.Person?OutputLayout.PersonDay:OutputLayout.Calendar}};
    private async Task RefreshAsync()
    {
        rendering?.Cancel();rendering?.Dispose();rendering=new();var token=rendering.Token;int current=++revision;var options=Options();Prepared=null;fallbackPrint=false;image.Source=null;status.Text="미리보기를 준비하고 있습니다…";status.Visibility=Visibility.Visible;headerStatus.Text="";Buttons();
        try
        {
            var prepared=await Task.Run(()=>{var layout=Compose(Actual(options),options);token.ThrowIfCancellationRequested();var bytes=PdfRenderer.Render(layout.Document);token.ThrowIfCancellationRequested();var pages=WindowsPdfRasterizer.Render(bytes,2,token);return new PreparedPdf(options,layout,bytes,pages);},token);
            if(disposed||current!=revision||token.IsCancellationRequested)return;Prepared=prepared;index=0;status.Text=prepared.Pages.Count+"쪽 · "+(source.Confirmed?"확정":"초안 · 미확정");status.Visibility=Visibility.Collapsed;headerStatus.Text=(source.Confirmed?"확정":"미확정")+" · "+prepared.Pages.Count+"쪽";Display();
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
        double widthRatio=(viewport.ViewportWidth-60)/baseWidth,heightRatio=(viewport.ViewportHeight-40)/baseHeight;
        double percent=zoomFit switch {ZoomFit.Page=>Math.Clamp(Math.Min(widthRatio,heightRatio)*100,5,200),ZoomFit.Width=>Math.Clamp(widthRatio*100,5,200),_=>zoom.Value};
        if(zoomFit!=ZoomFit.Manual)
        {
            updatingZoom=true;
            zoom.Value=Math.Clamp(percent,zoom.Minimum,zoom.Maximum);
            updatingZoom=false;
        }
        image.Width=baseWidth*percent/100;image.Height=baseHeight*percent/100;zoomLabel.Text=Math.Round(percent)+"%";
    }
    private async Task ExecuteAsync(Func<Task> operation)
    {
        if(busy||disposed)return;busy=true;Buttons();try{await operation();}catch(Exception ex){status.Text=ex is FileNotFoundException?"맑은 고딕 글꼴을 확인해 주세요.":ex is InvalidOperationException?ex.Message:"출력하지 못했습니다. 다시 시도해 주세요.";status.Visibility=Visibility.Visible;}finally{busy=false;Buttons();}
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
        var done=new TaskCompletionSource();var prior=Keyboard.FocusedElement;var overlay=AppModal.CreateOverlay();
        var preview=new PrintPreviewPanel(model,printing);var card=AppModal.Surface(preview);card.Margin=new(24);overlay.Children.Add(card);
        void Close()=>TonalMotion.CloseModal(overlay,()=>{preview.Dispose();host.Children.Remove(overlay);prior?.Focus();done.TrySetResult();});
        preview.Closed+=Close;overlay.PreviewKeyDown+=(_,e)=>AppModal.HandleEscape(overlay,e,preview.Close);KeyboardNavigation.SetTabNavigation(overlay,KeyboardNavigationMode.Cycle);host.Children.Add(overlay);TonalMotion.ShowModal(overlay);
        preview.form.Focus();return done.Task;
    }
}
