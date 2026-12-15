using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
namespace DutySetter.App.Simple;

/// <summary>Typed ISO/compact dates and an app-drawn calendar; no WPF DatePicker/Calendar.</summary>
public sealed class DateInput : UserControl
{
    public static readonly DependencyProperty SelectedDateProperty=DependencyProperty.Register(nameof(SelectedDate),typeof(DateTime?),typeof(DateInput),new FrameworkPropertyMetadata(null,(d,e)=>((DateInput)d).DateChanged()));
    private readonly TextBox input=new(){BorderThickness=new(0),Background=Brushes.Transparent,Padding=new(8,5,8,5),FontSize=13};
    private readonly TextBlock placeholder=new(){Text="계속 근무",Foreground=SimpleUi.Brush("#8A919E"),Margin=new(8,0,0,0),VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false,FontSize=12};
    private readonly Popup popup=new(){Placement=PlacementMode.Bottom,StaysOpen=false,AllowsTransparency=true,VerticalOffset=6};
    private readonly StackPanel calendar=new();
    private DateOnly month;
    private bool editing;
    public Func<DateTime> TodayProvider {get;set;}=()=>DateTime.Today;
    public Border CalendarCard {get;}
    public event EventHandler? SelectedDateChanged;
    public event EventHandler? TextChanged;
    public DateTime? SelectedDate {get=>(DateTime?)GetValue(SelectedDateProperty);set=>SetValue(SelectedDateProperty,value?.Date);}
    public string Text {get=>input.Text;set=>input.Text=value;}
    public bool IsCalendarOpen {get=>popup.IsOpen;set{if(value){month=DateOnly.FromDateTime(SelectedDate??TodayProvider());month=new(month.Year,month.Month,1);Render();}popup.IsOpen=value;}}
    public static bool TryParse(string text,out DateOnly date)=>DateOnly.TryParseExact(text.Trim(),["yyyy-MM-dd","yyyyMMdd"],CultureInfo.InvariantCulture,DateTimeStyles.None,out date);
    public DateInput()
    {
        AutomationProperties.SetAutomationId(input,"DateText");AutomationProperties.SetName(input,"날짜 직접 입력, 예: 2026-12-01 또는 20261201");
        var grid=new Grid();grid.ColumnDefinitions.Add(new());grid.ColumnDefinitions.Add(new(){Width=new(30)});grid.Children.Add(input);grid.Children.Add(placeholder);
        var button=SimpleUi.Button("DateOpen","",()=>IsCalendarOpen=!IsCalendarOpen);button.ToolTip="날짜 선택";AutomationProperties.SetName(button,"날짜 선택");button.Margin=new(0);button.MinHeight=0;button.Padding=new(6);button.BorderThickness=new(0);button.Background=Brushes.Transparent;
        button.Content=new System.Windows.Shapes.Path{Width=16,Height=16,Stretch=Stretch.Uniform,Stroke=SimpleUi.Brush("#5B6270"),StrokeThickness=1.5,Data=Geometry.Parse("M3,5 L21,5 L21,21 L3,21 Z M3,10 L21,10 M8,2 L8,7 M16,2 L16,7 M7,14 L10,14 M14,14 L17,14 M7,18 L10,18")};Grid.SetColumn(button,1);grid.Children.Add(button);
        var frame=new Border{Child=grid,Background=Brushes.White,BorderBrush=SimpleUi.Brush("#D5D9E0"),BorderThickness=new(1),CornerRadius=new(6)};
        var root=new Grid();root.Children.Add(frame);root.Children.Add(popup);Content=root;popup.PlacementTarget=frame;
        CalendarCard=new(){Child=calendar,Width=300,Background=Brushes.White,CornerRadius=new(12),Padding=new(16),BorderThickness=new(1),BorderBrush=SimpleUi.Brush("#E3E6EB"),Margin=new(8),Effect=new DropShadowEffect{BlurRadius=14,Opacity=.16,ShadowDepth=3}};popup.Child=CalendarCard;
        input.TextChanged+=(_,_)=>{placeholder.Visibility=string.IsNullOrEmpty(Text)?Visibility.Visible:Visibility.Collapsed;editing=true;try{if(string.IsNullOrWhiteSpace(Text))SelectedDate=null;else if(TryParse(Text,out var date))SelectedDate=date.ToDateTime(TimeOnly.MinValue);}finally{editing=false;}TextChanged?.Invoke(this,EventArgs.Empty);};
        input.GotKeyboardFocus+=(_,_)=>frame.BorderBrush=SimpleUi.Brush("#2447B8");input.LostKeyboardFocus+=(_,_)=>{frame.BorderBrush=SimpleUi.Brush("#D5D9E0");if(TryParse(Text,out var date))Text=date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);};
        PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){IsCalendarOpen=false;e.Handled=true;}else if(e.Key==Key.Down&&(Keyboard.Modifiers&ModifierKeys.Alt)!=0){IsCalendarOpen=true;e.Handled=true;}};
        IsEnabledChanged+=(_,_)=>{if(!IsEnabled)IsCalendarOpen=false;};Unloaded+=(_,_)=>popup.IsOpen=false;
    }
    private void DateChanged(){if(!editing){var text=SelectedDate?.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)??"";if(Text!=text)Text=text;}SelectedDateChanged?.Invoke(this,EventArgs.Empty);}
    private void Pick(DateOnly? date){SelectedDate=date?.ToDateTime(TimeOnly.MinValue);Text=date?.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)??"";popup.IsOpen=false;input.Focus();}
    private void Render()
    {
        calendar.Children.Clear();var title=new DockPanel{Margin=new(0,0,0,12)};
        Button Small(string id,string label,Action action){var b=SimpleUi.Button(id,label,action);b.MinHeight=32;b.Margin=new(0);b.Padding=new(8,4,8,4);return b;}
        var previous=Small("DatePreviousMonth","‹",()=>{if(month.Year>1900||month.Month>1){month=month.AddMonths(-1);Render();}});DockPanel.SetDock(previous,Dock.Left);title.Children.Add(previous);
        var next=Small("DateNextMonth","›",()=>{if(month.Year<2099||month.Month<12){month=month.AddMonths(1);Render();}});DockPanel.SetDock(next,Dock.Right);title.Children.Add(next);var caption=SimpleUi.Text(month.ToString("yyyy년 M월",CultureInfo.InvariantCulture),16,true);caption.TextAlignment=TextAlignment.Center;caption.Margin=new(0,4,0,0);AutomationProperties.SetAutomationId(caption,"DateMonth");title.Children.Add(caption);calendar.Children.Add(title);
        var grid=new UniformGrid{Columns=7};foreach(var (text,index) in new[]{"일","월","화","수","목","금","토"}.Select((v,i)=>(v,i))){var t=SimpleUi.Text(text,12);t.TextAlignment=TextAlignment.Center;t.Foreground=SimpleUi.Brush(index==0?"#B42318":index==6?"#1F4AA8":"#5B6270");grid.Children.Add(t);}
        for(int i=0;i<(int)month.DayOfWeek;i++)grid.Children.Add(new Border());var today=DateOnly.FromDateTime(TodayProvider());
        for(int day=1;day<=DateTime.DaysInMonth(month.Year,month.Month);day++){var date=new DateOnly(month.Year,month.Month,day);var b=Small("DateDay_"+date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),day.ToString(CultureInfo.InvariantCulture),()=>Pick(date));b.Height=34;b.Margin=new(1);b.BorderThickness=new(date==today?1:0);b.BorderBrush=SimpleUi.Brush("#2447B8");if(SelectedDate?.Date==date.ToDateTime(TimeOnly.MinValue)){b.Background=SimpleUi.Brush("#2447B8");b.Foreground=Brushes.White;}b.ToolTip=date==today?"오늘":date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);grid.Children.Add(b);}calendar.Children.Add(grid);
        var footer=new DockPanel{Margin=new(0,12,0,0)};var clear=Small("DateClear","지우기",()=>Pick(null));DockPanel.SetDock(clear,Dock.Right);footer.Children.Add(clear);var now=Small("DateToday","오늘",()=>Pick(today));now.Foreground=SimpleUi.Brush("#2447B8");now.HorizontalAlignment=HorizontalAlignment.Left;footer.Children.Add(now);calendar.Children.Add(footer);
    }
}
