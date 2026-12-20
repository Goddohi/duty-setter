using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Threading;

[assembly: CollectionBehavior(DisableTestParallelization = true)]
namespace DutySetter.App.UiTests;

internal static class UiThread
{
    private static readonly Task<Dispatcher> DispatcherReady=Start();
    private static Task<Dispatcher> Start()
    {
        var ready=new TaskCompletionSource<Dispatcher>();
        var thread=new Thread(()=>{
            var app=new DutySetter.App.App();app.InitializeComponent();app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
            ready.SetResult(Dispatcher.CurrentDispatcher);Dispatcher.Run();
        }) { IsBackground=true };thread.SetApartmentState(ApartmentState.STA);thread.Start();return ready.Task;
    }
    public static async Task Run(Func<Task> action)
    {
        var dispatcher=await DispatcherReady;var completed=new TaskCompletionSource();
        _ = dispatcher.BeginInvoke(async()=>{try{await action();completed.SetResult();}catch(Exception ex){completed.SetException(ex);}});
        await completed.Task;
    }
    public static string Root()=>Path.Combine(Path.GetTempPath(),"한글-근무표-UI시험",Guid.NewGuid().ToString("N"));
    public static T Find<T>(DependencyObject parent,string id) where T:DependencyObject
    {
        if(parent is T value&&AutomationProperties.GetAutomationId(parent)==id)return value;
        foreach(var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())
        {
            try{return Find<T>(child,id);}catch(KeyNotFoundException){}
        }
        throw new KeyNotFoundException(id);
    }
    public static void SelectRadio(DependencyObject root,string id)
    {
        var radio=Find<RadioButton>(root,id);
        var peer=new RadioButtonAutomationPeer(radio);
        ((ISelectionItemProvider)peer.GetPattern(PatternInterface.SelectionItem)).Select();
    }
    public static void Click(DependencyObject root,string id)=>Find<Button>(root,id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
}
