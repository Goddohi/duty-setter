using System.Windows;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using DutySetter.App.ViewModels;
using DutySetter.App.Views;
using DutySetter.App.Simple;
namespace DutySetter.App;
public partial class MainWindow : Window
{
    public SettingsViewModel Session { get; }
    public RosterViewModel Roster { get; }
    private Func<string,bool>? confirmOverride;
    public Func<string,bool> ConfirmUnsavedChanges { get=>confirmOverride??(message=>AppModal.Confirm(this,message));set=>confirmOverride=value; }
    public void UseAppDialogs()=>confirmOverride=null;
    public Task LastNavigation {get;private set;}=Task.CompletedTask;
    private readonly Dictionary<string,Button> menu = new();
    private string currentPage = "Workers";
    private readonly System.Windows.Threading.DispatcherTimer toastTimer=new(){Interval=TimeSpan.FromSeconds(3)};
    private string? lastSessionMessage,lastRosterMessage,toastFile;
    public Action<string> OpenExport {get;set;}=path=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path){UseShellExecute=true});
    public MainWindow() : this(null,true) { }
    public MainWindow(string? dataRoot,bool loadOnShow=true)
    {
        InitializeComponent();
        var version = typeof(MainWindow).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        VersionLabel.Text = version is null ? "근무표" : $"근무표 {version}";
        TonalMotion.ObserveInput(this);
        NavigationColumn.Width=new((double)FindResource("NavigationWidth"));
        Session=new(dataRoot??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DutySetter"));
        Session.SaveTransform=SimpleSettingsMapper.ForSave;
        Session.ConfirmInputDiscard=message=>ConfirmUnsavedChanges(message);
        Roster=new(Session) { Confirm=message=>ConfirmUnsavedChanges(message), GenerateOperation=SimpleGenerationPolicy.Generate };
        (string Key,string Label,string Icon)[] pages=[("Workers","명단","People"),("Holidays","휴일 관리","CalendarDay"),("Shifts","근무 설정","Settings"),("Roster","근무표","Calendar")];
        foreach(var (key,label,icon) in pages)
        {
            var button=new Button{Content=label,Style=(Style)FindResource("SideMenu")};
            UiChrome.SetIcon(button,SimpleUi.Glyph(icon));
            AutomationProperties.SetAutomationId(button,"Nav"+key);button.Click+=(_,_)=>Navigate(key);Navigation.Children.Add(button);menu[key]=button;
        }
        toastTimer.Tick+=(_,_)=>HideToast();
        Toast.MouseEnter+=(_,_)=>toastTimer.Stop();Toast.IsKeyboardFocusWithinChanged+=(_,_)=>ResumeToast();Toast.MouseLeave+=(_,_)=>ResumeToast();
        SizeChanged+=(_,_)=>UpdateWorkspace();
        SourceInitialized+=(_,_)=>FitWorkArea();
        DpiChanged+=(_,_)=>Dispatcher.InvokeAsync(FitWorkArea);
        Closed+=(_,_)=>toastTimer.Stop();
        Session.Changed+=UpdateStatus; Roster.Changed+=UpdateStatus;
        if(loadOnShow) Loaded+=async(_,_)=>{await Session.LoadAsync();PrepareDefaults();Navigate("Workers");};
        else { PrepareDefaults(); Navigate("Workers"); }
    }
    private void PrepareDefaults()
    {
        if(!Session.IsFirstRun||Session.ReadOnly||Session.Current.ShiftTypes.Count>0)return;
        var mapped=SimpleSettingsMapper.Write(Session.Current with {AllowMultipleShiftsPerDay=false,MaxShiftsPerDay=2},Session.Positions,[SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Three),SimpleSettingsMapper.Preset(SimpleDay.Saturday,ShiftPreset.Two),SimpleSettingsMapper.Preset(SimpleDay.Holiday,ShiftPreset.Two)],new(true,true,true),true);
        Session.InitializeDefaults(mapped.Settings,mapped.Positions);
    }
    internal void OpenWorkerAvailability(string id)=>LastNavigation=NavigateToWorkerAvailability(id);

    private async Task NavigateToWorkerAvailability(string id)
    {
        await NavigateAsync("Workers");
        await Dispatcher.InvokeAsync(()=>
        {
            if(PageHost.Content is SimpleWorkersPage workers)workers.OpenAvailability(id);
        },System.Windows.Threading.DispatcherPriority.Loaded);
    }

    public void Navigate(string key)
    {
        if(!menu.ContainsKey(key))throw new ArgumentException("명단, 휴일 관리, 근무 설정, 근무표 중에서 선택하세요.",nameof(key));
        LastNavigation=NavigateAsync(key);
    }
    private async Task NavigateAsync(string key)
    {
        if(AppModal.IsOpen(this))return;
        if(Session.Busy)return;
        if(PageHost.Content is SimpleRosterPage {IsBusy:true}){Roster.Inform("현재 작업이 끝난 뒤 이동해 주세요.");return;}
        if(Roster.Busy){Session.Inform("진행 중인 작업을 마치거나 생성을 취소한 뒤 이동해 주세요.");return;}
        if(PageHost.Content is OutputPage { IsBusy: true }) return;
        if(PageHost.Content is OutputPage { HasPendingInputs: true } && !ConfirmUnsavedChanges("출력 화면의 반영 전 입력을 버리고 이동할까요?")) return;
        if(confirmOverride is not null)
        {if(!Session.ConfirmDiscardPendingInputs("저장하지 않은 변경 내용을 버리고 이동할까요?"))return;}
        else if(PageHost.Content is not null&&(Session.HasPendingInputs||Session.Dirty&&!Session.IsFirstRun))
        {
            var choice=await AppModal.OpenAsync(this,"저장하지 않은 변경 내용","변경 내용을 저장한 뒤 이동할 수 있습니다. 저장하지 않으면 이번 입력은 사라집니다.",true);
            if(choice==ModalChoice.Cancel)return;
            if(choice==ModalChoice.Save){if(!await Session.SaveAsync())return;}
            else if(choice==ModalChoice.Discard){if(!await Session.RevertAsync())return;PrepareDefaults();}
        }
        Session.DetachEditor();
        currentPage=key;
        WorkspaceHintText.Text=key switch {"Workers"=>"손잡이를 끌거나 Alt+위/아래로 순서를 바꿉니다. 현재 다음 차례 사람은 유지됩니다.",
            "Holidays"=>"휴일 체크를 끄면 해당 날짜를 근무일로 처리합니다. 직접 추가한 날짜만 삭제할 수 있습니다.","Shifts"=>"변경한 설정은 근무표를 새로 만들 때 적용됩니다.",_=>""};
        WorkspaceHint.Visibility=key=="Roster"?Visibility.Collapsed:Visibility.Visible;
        PageScroll.VerticalScrollBarVisibility=key=="Shifts"?ScrollBarVisibility.Auto:ScrollBarVisibility.Disabled;
        PageScroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;
        PageHost.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        PageHost.VerticalContentAlignment=VerticalAlignment.Stretch;
        Preview.Visibility=Visibility.Collapsed;
        PageHost.Content=key switch {"Roster"=>new SimpleRosterPage(Roster,Session,Navigate),"Workers"=>new SimpleWorkersPage(Session),"Shifts"=>new SimpleShiftsPage(Session,Navigate),"Holidays"=>new SimpleHolidaysPage(Session),_=>throw new ArgumentOutOfRangeException(nameof(key))};
        foreach(var pair in menu)UiChrome.SetSelected(pair.Value,pair.Key==key);
        UpdateWorkspace();
        PageScroll.ScrollToTop();UpdateStatus();
    }
    private void UpdateWorkspace()
    {
        double side=ActualWidth>0&&ActualWidth<1180?16:32;
        bool compact=ActualWidth>0&&(ActualWidth<1070||ActualHeight<610);
        bool shortHolidays=currentPage=="Holidays"&&ActualHeight is >0 and <500;
        NavigationColumn.Width=new(compact?156:(double)FindResource("NavigationWidth"));
        WorkspaceHint.Margin=new(0,12,200,0);
        if(PageHost.Content is SimpleRosterPage schedule)
        {
            bool stack=compact||ActualHeight is >0 and <670;
            schedule.SetCompactLayout(stack);
            PageScroll.VerticalScrollBarVisibility=stack?ScrollBarVisibility.Auto:ScrollBarVisibility.Disabled;
        }
        if(PageHost.Content is SimpleHolidaysPage holidays)holidays.SetCompactHeight(shortHolidays);
        bool roster=currentPage=="Roster";
        Workspace.Margin=new(side,shortHolidays?12:roster?24:28,side,shortHolidays?10:roster&&Roster.Confirmed is not null?80:24);
        Toast.Margin=new(24,0,side,roster?24:72);
    }
    private void FitWorkArea()
    {
        if(WindowState!=WindowState.Normal||PresentationSource.FromVisual(this)?.CompositionTarget is not { } target)return;
        var screen=MonitorFromWindow(new WindowInteropHelper(this).Handle,2);
        var info=new MonitorInfo {Size=Marshal.SizeOf<MonitorInfo>()};
        if(screen==0||!GetMonitorInfo(screen,ref info))return;
        var area=target.TransformFromDevice.Transform(new Vector(info.Work.Right-info.Work.Left,info.Work.Bottom-info.Work.Top));
        MinWidth=Math.Min(800,area.X);MinHeight=Math.Min(420,area.Y);
        if(Width>area.X)Width=area.X;
        if(Height>area.Y)Height=area.Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect {public int Left,Top,Right,Bottom;}
    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo {public int Size;public NativeRect Monitor,Work;public uint Flags;}
    [DllImport("user32.dll",ExactSpelling=true)]
    private static extern nint MonitorFromWindow(nint hwnd,uint flags);
    [DllImport("user32.dll",EntryPoint="GetMonitorInfoW")]
    [return:MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(nint monitor,ref MonitorInfo info);

    private void UpdateStatus()
    {
        var flow=currentPage=="Roster";
        UpdateWorkspace();
        SaveButton.Visibility=flow&&!Session.CanRetryLoad?Visibility.Collapsed:Visibility.Visible;
        SaveButton.Content=Session.CanRetryLoad?"설정 다시 불러오기":
            Session.HasPendingInputs||Session.Dirty?"변경 내용 저장 · 수정 중":"변경 내용 저장";
        Title=Session.ReadOnly||Roster.ReadOnly?"근무표 · 읽기 전용":"근무표";
        if(lastSessionMessage!=Session.Message){lastSessionMessage=Session.Message;if(!flow)ShowToast(Session.Message);}
        if(lastRosterMessage!=Roster.Message){lastRosterMessage=Roster.Message;if(flow)ShowToast(Roster.Message);}
        SaveButton.IsEnabled=(!Session.ReadOnly||Session.CanRetryLoad)&&!Session.Busy&&!Roster.Busy;
        PageHost.IsEnabled=!Session.ReadOnly&&!Session.Busy;
    }
    public void ShowToast(string message,string? file=null)
    {
        toastTimer.Stop();toastFile=file;
        if(string.IsNullOrWhiteSpace(message)){Toast.Visibility=Visibility.Collapsed;return;}
        ToastText.Text=Simple.RosterNoticeFormatter.Clean(message,Session.Current);
        bool successful=file is not null||message.StartsWith("저장했습니다",StringComparison.Ordinal)||message.StartsWith("확정했습니다",StringComparison.Ordinal);
        ToastIcon.Glyph=SimpleUi.Glyph(successful?"Completed":"Info");ToastIcon.Foreground=SimpleUi.Tone(successful?"SuccessText":"InfoText");
        ToastOpen.Visibility=file is null?Visibility.Collapsed:Visibility.Visible;Toast.Visibility=Visibility.Visible;ResumeToast();
        if(System.Windows.Automation.Peers.UIElementAutomationPeer.FromElement(ToastText) is { } peer)
            peer.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
    private void ResumeToast(){if(Toast.IsVisible&&!Toast.IsMouseOver&&!Toast.IsKeyboardFocusWithin)toastTimer.Start();else toastTimer.Stop();}
    private void HideToast(){toastTimer.Stop();Toast.Visibility=Visibility.Collapsed;toastFile=null;}
    private void CloseToast_Click(object sender,RoutedEventArgs e)=>HideToast();
    private void OpenToastFile_Click(object sender,RoutedEventArgs e){if(toastFile is { } file)OpenExport(file);}
    private async void Save_Click(object sender,RoutedEventArgs e)
    {
        if(!Session.CanRetryLoad){await Session.SaveAsync();return;}
        // Never write the empty startup view over settings we could not read.
        await Session.LoadAsync();
        if(Session.ReadOnly){ShowToast(Session.Message);return;}
        PrepareDefaults();
        Navigate(currentPage);
    }
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if(AppModal.IsOpen(this)){e.Cancel=true;return;}
        if(Session.Busy||Roster.Busy||PageHost.Content is OutputPage { IsBusy: true } or SimpleRosterPage {IsBusy:true}){Session.Inform("진행 중인 작업을 마치거나 생성을 취소한 뒤 닫아 주세요.");e.Cancel=true;return;}
        if((!Session.ReadOnly&&Session.Dirty||PageHost.Content is OutputPage { HasPendingInputs: true })&&!ConfirmUnsavedChanges("반영 전 입력 또는 저장하지 않은 변경 내용이 있습니다. 저장하지 않고 닫을까요?"))e.Cancel=true;
        base.OnClosing(e);
    }
}
