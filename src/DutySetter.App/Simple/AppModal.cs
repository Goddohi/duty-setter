using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
namespace DutySetter.App.Simple;

public enum ModalChoice { Save,Discard,Confirm,Cancel }
public static class AppModal
{
    private static readonly Thickness ModalMargin=new(24,48,24,24);
    public static bool IsOpen(Window owner)=>owner.Content is Grid host&&host.Children.OfType<Grid>().Any(g=>AutomationProperties.GetAutomationId(g)=="AppModal");
    public static Task<bool> EditorAsync(Window owner,string title,UIElement content,string saveId,string saveText,Func<bool> apply)
    {
        if(owner.Content is not Grid host)throw new InvalidOperationException("앱의 모달 영역을 찾을 수 없습니다.");
        if(IsOpen(owner))return Task.FromResult(false);
        var done=new TaskCompletionSource<bool>();var prior=Keyboard.FocusedElement;
        var overlay=FlowUiId(new Grid{Background=new SolidColorBrush(Color.FromArgb(150,27,31,39)),Focusable=true},"AppModal");
        Grid.SetColumnSpan(overlay,99);Grid.SetRowSpan(overlay,99);Panel.SetZIndex(overlay,1000);
        var body=new StackPanel();body.Children.Add(FlowUiId(SimpleUi.Text(title,22,true),"ModalTitle"));body.Children.Add(content);
        var error=SimpleUi.Text("",13);error.Foreground=SimpleUi.Brush("#B42318");body.Children.Add(error);
        void Finish(bool saved){host.Children.Remove(overlay);prior?.Focus();done.TrySetResult(saved);}
        var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Margin=new(0,16,0,0)};
        actions.Children.Add(SimpleUi.Button(saveId,saveText,()=>{try{if(apply())Finish(true);}catch(Exception ex) when(ex is ArgumentException or FormatException or OverflowException){error.Text=ex.Message;}},true));
        var cancel=SimpleUi.Button("ModalCancel","취소",()=>Finish(false));actions.Children.Add(cancel);body.Children.Add(actions);
        overlay.Children.Add(AnchoredCard(body,620));
        KeyboardNavigation.SetTabNavigation(overlay,KeyboardNavigationMode.Cycle);overlay.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){Finish(false);e.Handled=true;}};
        host.Children.Add(overlay);cancel.Focus();return done.Task;
    }
    private static T FlowUiId<T>(T value,string id) where T:DependencyObject {AutomationProperties.SetAutomationId(value,id);return value;}
    public static Task<ModalChoice> OpenAsync(Window owner,string title,string message,bool unsaved=false)
    {
        if(owner.Content is not Grid host)throw new InvalidOperationException("앱의 모달 영역을 찾을 수 없습니다.");
        var done=new TaskCompletionSource<ModalChoice>();var prior=Keyboard.FocusedElement;
        var overlay=new Grid{Background=new SolidColorBrush(Color.FromArgb(150,27,31,39)),Focusable=true};Grid.SetColumnSpan(overlay,99);Grid.SetRowSpan(overlay,99);Panel.SetZIndex(overlay,1000);AutomationProperties.SetAutomationId(overlay,"AppModal");
        var body=new StackPanel();var heading=SimpleUi.Text(title,22,true);AutomationProperties.SetAutomationId(heading,"ModalTitle");body.Children.Add(heading);var text=SimpleUi.Text(message,14);text.Foreground=SimpleUi.Brush("#4A5160");text.Margin=new(0,8,0,24);body.Children.Add(text);
        var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
        void Finish(ModalChoice choice){host.Children.Remove(overlay);prior?.Focus();done.TrySetResult(choice);}
        Button Action(string id,string caption,ModalChoice choice,bool primary=false){var b=SimpleUi.Button(id,caption,()=>Finish(choice),primary);b.Margin=new(8,0,0,0);actions.Children.Add(b);return b;}
        if(unsaved){Action("ModalSave","저장하고 이동",ModalChoice.Save,true);Action("ModalDiscard","저장 안 하고 이동",ModalChoice.Discard);}else Action("ModalConfirm","확인",ModalChoice.Confirm,true);
        var cancel=Action("ModalCancel","취소",ModalChoice.Cancel);
        body.Children.Add(actions);overlay.Children.Add(AnchoredCard(body,560));
        KeyboardNavigation.SetTabNavigation(overlay,KeyboardNavigationMode.Cycle);overlay.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){Finish(ModalChoice.Cancel);e.Handled=true;}};
        host.Children.Add(overlay);cancel.Focus();return done.Task;
    }
    private static Border AnchoredCard(UIElement body,double maxWidth)
    {
        var card=SimpleUi.Card(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=580});
        card.MaxWidth=maxWidth;
        card.Width=maxWidth;
        card.Padding=new(28);
        card.Margin=ModalMargin;
        card.HorizontalAlignment=HorizontalAlignment.Center;
        card.VerticalAlignment=VerticalAlignment.Top;
        return card;
    }
    public static bool Confirm(Window owner,string message)
    {
        var task=OpenAsync(owner,"계속 진행할까요?",message);var frame=new DispatcherFrame();_ = task.ContinueWith(_=>owner.Dispatcher.BeginInvoke(()=>frame.Continue=false),TaskScheduler.Default);Dispatcher.PushFrame(frame);return task.Result==ModalChoice.Confirm;
    }
}
