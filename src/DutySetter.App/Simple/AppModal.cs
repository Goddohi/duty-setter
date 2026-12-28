using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Documents;
using System.Windows.Threading;
using DutySetter.Domain.Calendar;
namespace DutySetter.App.Simple;

public enum ModalChoice { Save,Discard,Confirm,Cancel }
public static class AppModal
{
    private const double ModalWidth=544;
    public static bool IsOpen(Window owner)=>owner.Content is Grid host&&host.Children.OfType<Grid>().Any(g=>AutomationProperties.GetAutomationId(g)=="AppModal");
    public static Task<bool> EditorAsync(Window owner,string title,UIElement content,string saveId,string saveText,Func<bool> apply,string saveIcon="Save")
    {
        if(owner.Content is not Grid host)throw new InvalidOperationException("앱의 모달 영역을 찾을 수 없습니다.");
        if(IsOpen(owner))return Task.FromResult(false);
        var done=new TaskCompletionSource<bool>();var prior=Keyboard.FocusedElement;
        var overlay=CreateOverlay();
        var body=new DockPanel();
        var heading=Heading(title);heading.Margin=new(0,0,0,8);DockPanel.SetDock(heading,Dock.Top);body.Children.Add(heading);
        var error=SimpleUi.Copy("",13);error.Foreground=SimpleUi.Tone("ErrorText");
        void Finish(bool saved)=>TonalMotion.CloseModal(overlay,()=>{host.Children.Remove(overlay);prior?.Focus();done.TrySetResult(saved);});
        var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
        var cancel=ActionButton("ModalCancel","취소",()=>Finish(false));actions.Children.Add(cancel);
        var save=ActionButton(saveId,saveText,()=>{try{if(apply())Finish(true);}catch(Exception ex) when(ex is ArgumentException or FormatException or OverflowException){error.Text=ex.Message;}},true);
        actions.Children.Add(SimpleUi.Decorate(save,saveIcon));
        body.Children.Add(Footer(actions));
        DockPanel.SetDock(error,Dock.Bottom);body.Children.Add(error);
        body.Children.Add(new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=Math.Clamp(owner.ActualHeight-390,215,410)});
        overlay.Children.Add(Card(body,owner,anchored:true));
        KeyboardNavigation.SetTabNavigation(overlay,KeyboardNavigationMode.Cycle);overlay.PreviewKeyDown+=(_,e)=>HandleEscape(overlay,e,()=>Finish(false));
        host.Children.Add(overlay);TonalMotion.ShowModal(overlay);cancel.Focus();return done.Task;
    }
    private static T FlowUiId<T>(T value,string id) where T:DependencyObject {AutomationProperties.SetAutomationId(value,id);return value;}
    public static Task<ModalChoice> OpenAsync(Window owner,string title,string message,bool unsaved=false,string confirmText="확인",string? confirmIcon=null,bool destructive=false,string? alternativeText=null)
    {
        if(owner.Content is not Grid host)throw new InvalidOperationException("앱의 모달 영역을 찾을 수 없습니다.");
        var done=new TaskCompletionSource<ModalChoice>();var prior=Keyboard.FocusedElement;
        var overlay=CreateOverlay();
        var body=new StackPanel();body.Children.Add(Heading(title));
        var text=FlowUiId(SimpleUi.Copy(message),"ModalMessage");text.Foreground=SimpleUi.Tone("TextSecondary");text.Margin=new(0,8,0,0);
        int heading=message.IndexOf("\n"+RegenerationPreview.TurnHeading+"\n",StringComparison.Ordinal);
        if(heading>=0)
        {
            int start=heading+RegenerationPreview.TurnHeading.Length+1;
            text.Inlines.Clear();
            text.Inlines.Add(new Run(message[..start]));
            foreach(var line in message[(start+1)..].Split('\n'))
            {
                bool same=line.EndsWith(RegenerationPreview.Unchanged,StringComparison.Ordinal);
                text.Inlines.Add(new Run("\n"+line)
                {
                    Foreground=SimpleUi.Tone(same?"MutedText":"TextPrimary"),
                    FontWeight=same?FontWeights.Normal:FontWeights.Bold
                });
            }
        }
        // Keep confirmation and cancel in view even for long lists in a short window.
        double maxHeight=owner.ActualHeight>0?Math.Clamp(owner.ActualHeight-230,130,360):360;
        body.Children.Add(new ScrollViewer{Content=text,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=maxHeight});
        var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
        void Finish(ModalChoice choice)=>TonalMotion.CloseModal(overlay,()=>{host.Children.Remove(overlay);prior?.Focus();done.TrySetResult(choice);});
        void Action(string id,string caption,ModalChoice choice,bool primary=false)=>actions.Children.Add(ActionButton(id,caption,()=>Finish(choice),primary));
        if(unsaved){Action("ModalSave","저장하고 이동",ModalChoice.Save,true);Action("ModalDiscard","저장 안 하고 이동",ModalChoice.Discard);}
        var cancel=alternativeText is null
            ?ActionButton("ModalCancel","취소",()=>Finish(ModalChoice.Cancel))
            :ActionButton("ModalDiscard",alternativeText,()=>Finish(ModalChoice.Discard));
        actions.Children.Add(cancel);
        if(!unsaved)
        {
            var primary=ActionButton("ModalConfirm",confirmText,()=>Finish(ModalChoice.Confirm),true);
            if(confirmIcon is not null)SimpleUi.Decorate(primary,confirmIcon);
            if(destructive)primary.SetResourceReference(FrameworkElement.StyleProperty,"DestructiveButton");
            actions.Children.Add(primary);
        }
        body.Children.Add(Footer(actions));overlay.Children.Add(Card(body,owner,anchored:false));
        KeyboardNavigation.SetTabNavigation(overlay,KeyboardNavigationMode.Cycle);overlay.PreviewKeyDown+=(_,e)=>HandleEscape(overlay,e,()=>Finish(ModalChoice.Cancel));
        host.Children.Add(overlay);TonalMotion.ShowModal(overlay);cancel.Focus();return done.Task;
    }
    private static DockPanel Heading(string title)
    {
        var heading=new DockPanel();
        var icon=SimpleUi.AppIcon("ModalAppIcon");
        DockPanel.SetDock(icon,Dock.Left);heading.Children.Add(icon);
        heading.Children.Add(FlowUiId(SimpleUi.Copy(title,20,true),"ModalTitle"));
        return heading;
    }

    internal static void HandleEscape(Grid overlay,KeyEventArgs e,Action dismiss)
    {
        if(e.Key!=Key.Escape)return;
        var inputs=Descendants(overlay).ToArray();
        if(inputs.OfType<ComboBox>().FirstOrDefault(box=>box.IsDropDownOpen) is { } list)
        {
            list.IsDropDownOpen=false;
            list.Focus();
        }
        else if(inputs.OfType<DateInput>().FirstOrDefault(date=>date.IsCalendarOpen) is { } calendar)
            calendar.IsCalendarOpen=false;
        else dismiss();
        e.Handled=true;
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)=>
        LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>().SelectMany(child=>Descendants(child).Prepend(child));

    internal static Grid CreateOverlay()
    {
        var overlay=FlowUiId(new Grid{Background=SimpleUi.Tone("Overlay"),Focusable=true},"AppModal");
        Grid.SetColumnSpan(overlay,99);Grid.SetRowSpan(overlay,99);Panel.SetZIndex(overlay,1000);return overlay;
    }

    private static Button ActionButton(string id,string caption,Action action,bool primary=false)
    {
        var button=SimpleUi.Button(id,caption,action,primary);button.Margin=new(8,0,0,0);button.MinWidth=80;return button;
    }

    private static Border Footer(UIElement content)
    {
        var footer=new Border{Child=content,Margin=new(0,28,0,0)};
        DockPanel.SetDock(footer,Dock.Bottom);return footer;
    }

    internal static Grid Surface(UIElement body)
    {
        var layer=new Grid();
        var shadow=new Border{Background=SimpleUi.Tone("Surface"),IsHitTestVisible=false};
        shadow.SetResourceReference(Border.CornerRadiusProperty,"ModalRadius");
        shadow.SetResourceReference(UIElement.EffectProperty,"ModalShadow");layer.Children.Add(shadow);
        var surface=new Border{Child=body};surface.SetResourceReference(FrameworkElement.StyleProperty,"ModalSurface");layer.Children.Add(surface);
        return layer;
    }

    private static Grid Card(UIElement body,Window owner,bool anchored)
    {
        var card=Surface(new Border{Child=body,Padding=new(28)});
        card.Width=ModalWidth;card.MaxWidth=ModalWidth;
        card.Margin=anchored?new(24,Math.Clamp(owner.ActualHeight*.24,48,190),24,24):new(24);
        card.HorizontalAlignment=HorizontalAlignment.Center;
        card.VerticalAlignment=anchored?VerticalAlignment.Top:VerticalAlignment.Center;
        return card;
    }
    public static bool Confirm(Window owner,string message)
    {
        bool regenerating=message.StartsWith("기존 초안의 ",StringComparison.Ordinal)||message.StartsWith("월 전체 확정본을 해제",StringComparison.Ordinal);
        string title=regenerating&&owner is MainWindow window?$"{DayResolver.MonthStart(window.Roster.YearMonth).Month}월 근무표를 다시 만들까요?":"계속 진행할까요?";
        var task=OpenAsync(owner,title,message,confirmText:regenerating?"다시 만들기":"확인",confirmIcon:regenerating?"Refresh":null);
        var frame=new DispatcherFrame();_ = task.ContinueWith(_=>owner.Dispatcher.BeginInvoke(()=>frame.Continue=false),TaskScheduler.Default);Dispatcher.PushFrame(frame);return task.Result==ModalChoice.Confirm;
    }
}
