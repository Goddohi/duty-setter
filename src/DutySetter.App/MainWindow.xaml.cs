using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using DutySetter.App.ViewModels;
using DutySetter.App.Views;
namespace DutySetter.App;
public partial class MainWindow : Window
{
    public SettingsViewModel Session { get; }
    public RosterViewModel Roster { get; }
    public Func<string,bool> ConfirmUnsavedChanges { get; set; } = message => MessageBox.Show(message,"변경 내용 확인",MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)==MessageBoxResult.OK;
    private readonly Dictionary<string,Button> menu = new();
    private string currentPage = "FirstRun";
    public MainWindow() : this(null,true) { }
    public MainWindow(string? dataRoot,bool loadOnShow=true)
    {
        InitializeComponent();
        Session=new(dataRoot??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DutySetter"));
        Session.ConfirmInputDiscard=message=>ConfirmUnsavedChanges(message);
        Roster=new(Session) { Confirm=message=>ConfirmUnsavedChanges(message) };
        (string Key,string Label)[] pages=[("Generate","근무표 만들기"),("Roster","근무표 검토·수정"),("Output","확정·출력"),("FirstRun","처음 시작하기"),("Workers","명단"),("Shifts","근무 종류"),("Days","근무하는 날"),("Queue","명단·순번"),("Pattern","근무·휴무 패턴"),("Policy","기본 배정 방식"),("Rules","휴가·규칙"),("Holidays","공휴일"),("Exceptions","특정 날짜 예외"),("Relations","같이 / 분리 근무")];
        foreach(var (key,label) in pages)
        {
            var button=new Button{Content=label,MinHeight=42,HorizontalContentAlignment=HorizontalAlignment.Left,Padding=new(12,6,8,6),BorderThickness=new(0),Margin=new(0,1,0,1)};
            AutomationProperties.SetAutomationId(button,"Nav"+key);button.Click+=(_,_)=>Navigate(key);Navigation.Children.Add(button);menu[key]=button;
        }
        Session.Changed+=UpdateStatus; Roster.Changed+=UpdateStatus; DataPath.Text="저장 위치: "+Session.Root;
        if(loadOnShow) Loaded+=async(_,_)=>{await Session.LoadAsync();Navigate(Session.IsFirstRun?"FirstRun":"Generate");};
        Navigate("FirstRun");
    }
    public void Navigate(string key)
    {
        if(Roster.Busy){Session.Inform("진행 중인 작업을 마치거나 생성을 취소한 뒤 이동해 주세요.");return;}
        if(PageHost.Content is OutputPage { IsBusy: true }) return;
        if(PageHost.Content is OutputPage { HasPendingInputs: true } && !ConfirmUnsavedChanges("출력 화면의 반영 전 입력을 버리고 이동할까요?")) return;
        if (!Session.ConfirmDiscardPendingInputs("반영 전 입력이 있습니다. 입력을 버리고 이동할까요? 저장하려면 취소 후 ‘변경 내용 저장’을 누르세요.")) return;
        Session.DetachEditor();
        currentPage=key;
        Preview.Visibility=Visibility.Collapsed;
        PageHost.Content=key switch {"Output"=>new OutputPage(Roster,Navigate),"Generate"=>new GeneratePage(Roster,Session,Navigate),"Roster"=>new RosterPage(Roster,Navigate),"Workers"=>new WorkersPage(Session),"Shifts"=>new ShiftTypesPage(Session),"Days"=>new DayClassesPage(Session),"Queue"=>new QueueEditor(Session),"Pattern"=>new PatternPage(Session),"Policy"=>new SchedulePolicyPage(Session),"Rules"=>new RulesPage(Session),"Holidays"=>new HolidaysPage(Session),"Exceptions"=>new DateExceptionsPage(Session),"Relations"=>new WorkRelationsPage(Session),_=>new FirstRunPage(Session)};
        foreach(var pair in menu){pair.Value.Background=(Brush)FindResource(pair.Key==key?"NavigationSelected":"NavigationBackground");pair.Value.FontWeight=pair.Key==key?FontWeights.Bold:FontWeights.Normal;}
        PageScroll.ScrollToTop();UpdateStatus();
    }
    private void UpdateStatus()
    {
        var flow=currentPage is "Generate" or "Roster" or "Output";
        SectionTitle.Text=flow?"근무표":"설정";
        SaveButton.Visibility=flow?Visibility.Collapsed:Visibility.Visible;
        if(flow)
        {
            Status.Text=Roster.Message; SaveState.Text=Roster.ReadOnly?"읽기 전용 · 원본 보존":Roster.Generating?"생성 중 · 취소 가능":Roster.Busy?"처리 중…":Roster.Confirmed is not null?"확정됨":Roster.Draft is not null?"초안 · 이 PC에 저장됨":"달 선택·시작 차례 확인";
        }
        else
        {
        Status.Text=Session.Message;SaveState.Text=Session.ReadOnly?"읽기 전용 · 원본 보존":Session.Busy?"저장 중…":Session.Dirty?"아직 저장하지 않은 변경 내용":Session.IsFirstRun?"처음 시작하기":"이 PC에 저장됨";
        }
        SaveButton.IsEnabled=!Session.ReadOnly&&!Session.Busy&&!Roster.Busy; PageHost.IsEnabled=!Session.ReadOnly&&!Session.Busy;
    }
    private async void Save_Click(object sender,RoutedEventArgs e)=>await Session.SaveAsync();
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if(Session.Busy||Roster.Busy||PageHost.Content is OutputPage { IsBusy: true }){Session.Inform("진행 중인 작업을 마치거나 생성을 취소한 뒤 닫아 주세요.");e.Cancel=true;return;}
        if((Session.Dirty||PageHost.Content is OutputPage { HasPendingInputs: true })&&!ConfirmUnsavedChanges("반영 전 입력 또는 저장하지 않은 변경 내용이 있습니다. 저장하지 않고 닫을까요?"))e.Cancel=true;
        base.OnClosing(e);
    }
}
