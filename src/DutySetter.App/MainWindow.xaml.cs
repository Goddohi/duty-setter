using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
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
        Session=new(dataRoot??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DutySetter"));
        Session.SaveTransform=SimpleSettingsMapper.ForSimpleMode;
        Session.ConfirmInputDiscard=message=>ConfirmUnsavedChanges(message);
        Roster=new(Session) { Confirm=message=>ConfirmUnsavedChanges(message), GenerateOperation=SimpleGenerationPolicy.Generate };
        (string Key,string Label)[] pages=[("Workers","1. 명단"),("Holidays","2. 휴일 관리"),("Shifts","3. 근무 설정"),("Roster","4. 근무표")];
        foreach(var (key,label) in pages)
        {
            var button=new Button{Content=label,Style=(Style)FindResource("SideMenu")};
            AutomationProperties.SetAutomationId(button,"Nav"+key);button.Click+=(_,_)=>Navigate(key);Navigation.Children.Add(button);menu[key]=button;
        }
        toastTimer.Tick+=(_,_)=>{toastTimer.Stop();Toast.Visibility=Visibility.Collapsed;toastFile=null;};
        Closed+=(_,_)=>toastTimer.Stop();
        Session.Changed+=UpdateStatus; Roster.Changed+=UpdateStatus;
        if(loadOnShow) Loaded+=async(_,_)=>{await Session.LoadAsync();PrepareDefaults();Navigate("Workers");};
        if(!loadOnShow)PrepareDefaults();Navigate("Workers");
    }
    private void PrepareDefaults()
    {
        if(!Session.IsFirstRun||Session.ReadOnly||Session.Current.ShiftTypes.Count>0)return;
        var mapped=SimpleSettingsMapper.Write(Session.Current with {AllowMultipleShiftsPerDay=false,MaxShiftsPerDay=2},Session.Positions,[SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Three),SimpleSettingsMapper.Preset(SimpleDay.Saturday,ShiftPreset.Two),SimpleSettingsMapper.Preset(SimpleDay.Holiday,ShiftPreset.Two)],new(true,true,true),true);
        Session.Change(mapped.Settings,mapped.Positions);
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
        PageScroll.VerticalScrollBarVisibility=key is "Roster" or "Workers"?ScrollBarVisibility.Disabled:ScrollBarVisibility.Auto;
        PageScroll.HorizontalScrollBarVisibility=key is "Roster" or "Workers"?ScrollBarVisibility.Disabled:ScrollBarVisibility.Auto;
        PageHost.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        PageHost.VerticalContentAlignment=VerticalAlignment.Stretch;
        Preview.Visibility=Visibility.Collapsed;
        PageHost.Content=key switch {"Roster"=>new SimpleRosterPage(Roster,Session),"Workers"=>new SimpleWorkersPage(Session),"Shifts"=>new SimpleShiftsPage(Session,Navigate),"Holidays"=>new SimpleHolidaysPage(Session),_=>throw new ArgumentOutOfRangeException(nameof(key))};
        foreach(var pair in menu){pair.Value.Background=(Brush)FindResource(pair.Key==key?"NavigationSelected":"NavigationBackground");pair.Value.Foreground=(Brush)FindResource(pair.Key==key?"Accent":"TextSecondary");pair.Value.FontWeight=pair.Key==key?FontWeights.Bold:FontWeights.Normal;}
        PageScroll.ScrollToTop();UpdateStatus();
    }
    private void UpdateStatus()
    {
        var flow=currentPage=="Roster";
        SaveButton.Visibility=flow?Visibility.Collapsed:Visibility.Visible;
        SaveButton.Content=Session.HasPendingInputs||Session.Dirty?"변경 내용 저장 · 수정 중":"변경 내용 저장";
        Title=Session.ReadOnly||Roster.ReadOnly?"근무표 · 읽기 전용":"근무표";
        if(lastSessionMessage!=Session.Message){lastSessionMessage=Session.Message;if(!flow)ShowToast(Session.Message);}
        if(lastRosterMessage!=Roster.Message){lastRosterMessage=Roster.Message;if(flow)ShowToast(Roster.Message);}
        SaveButton.IsEnabled=!Session.ReadOnly&&!Session.Busy&&!Roster.Busy; PageHost.IsEnabled=!Session.ReadOnly&&!Session.Busy;
    }
    public void ShowToast(string message,string? file=null)
    {
        toastTimer.Stop();toastFile=file;
        if(string.IsNullOrWhiteSpace(message)){Toast.Visibility=Visibility.Collapsed;return;}
        ToastText.Text=Simple.RosterNoticeFormatter.Clean(message,Session.Current);
        ToastOpen.Visibility=file is null?Visibility.Collapsed:Visibility.Visible;Toast.Visibility=Visibility.Visible;toastTimer.Start();
    }
    private void OpenToastFile_Click(object sender,RoutedEventArgs e){if(toastFile is { } file)OpenExport(file);}
    private async void Save_Click(object sender,RoutedEventArgs e)=>await Session.SaveAsync();
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if(AppModal.IsOpen(this)){e.Cancel=true;return;}
        if(Session.Busy||Roster.Busy||PageHost.Content is OutputPage { IsBusy: true } or SimpleRosterPage {IsBusy:true}){Session.Inform("진행 중인 작업을 마치거나 생성을 취소한 뒤 닫아 주세요.");e.Cancel=true;return;}
        if((!Session.ReadOnly&&Session.Dirty||PageHost.Content is OutputPage { HasPendingInputs: true })&&!ConfirmUnsavedChanges("반영 전 입력 또는 저장하지 않은 변경 내용이 있습니다. 저장하지 않고 닫을까요?"))e.Cancel=true;
        base.OnClosing(e);
    }
}
