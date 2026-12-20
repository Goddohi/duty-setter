using System.Globalization;
using DutySetter.App.Views;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
namespace DutySetter.App.Simple;

/// <summary>Typed ISO/compact dates and an app-drawn calendar; no WPF DatePicker/Calendar.</summary>
public sealed class DateInput : UserControl
{
    public static readonly DependencyProperty SelectedDateProperty=DependencyProperty.Register(nameof(SelectedDate),typeof(DateTime?),typeof(DateInput),new FrameworkPropertyMetadata(null,(d,e)=>((DateInput)d).DateChanged()));
    private readonly TextBox input=new(){BorderThickness=new(0),Background=Brushes.Transparent,Padding=new(8,5,8,5),FontSize=13};
    private readonly TextBlock placeholder=new(){Text="날짜 입력",Foreground=SimpleUi.Tone("Placeholder"),Margin=new(8,0,0,0),VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false,FontSize=13};
    private readonly Popup popup=new(){Placement=PlacementMode.Bottom,StaysOpen=false,AllowsTransparency=true,VerticalOffset=6};
    private readonly StackPanel calendar=new(),field=new();
    private DateOnly month;
    private bool editing;
    public Func<DateTime> TodayProvider {get;set;}=()=>DateTime.Today;
    public Border CalendarCard {get;}
    public event EventHandler? SelectedDateChanged;
    public event EventHandler? TextChanged;
    public DateTime? SelectedDate {get=>(DateTime?)GetValue(SelectedDateProperty);set=>SetValue(SelectedDateProperty,value?.Date);}
    public string Text {get=>input.Text;set=>input.Text=value;}
    public string Placeholder {get=>placeholder.Text;set=>placeholder.Text=value;}
    public bool IsCalendarOpen {get=>popup.IsOpen;set{if(value){month=DateOnly.FromDateTime(SelectedDate??TodayProvider());month=new(month.Year,month.Month,1);Render();}popup.IsOpen=value;}}
    public static bool TryParse(string text,out DateOnly date)=>DateOnly.TryParseExact(text.Trim(),["yyyy-MM-dd","yyyyMMdd"],CultureInfo.InvariantCulture,DateTimeStyles.None,out date);
    internal ArgumentException Invalid(string message)=>InputFeedback.Invalid(this,message,input);
    internal void AttachValidation()
    {
        if(field.Children.Count==1)field.Children.Add(InputFeedback.Attach(this,input));
    }

    public DateInput()
    {
        AutomationProperties.SetAutomationId(input,"DateText");AutomationProperties.SetName(input,"날짜 직접 입력, 예: 2026-12-01 또는 20261201");
        var grid=new Grid();grid.ColumnDefinitions.Add(new());grid.ColumnDefinitions.Add(new(){Width=new(30)});grid.Children.Add(input);grid.Children.Add(placeholder);
        var button=SimpleUi.Decorate(SimpleUi.Button("DateOpen","날짜 선택",()=>IsCalendarOpen=!IsCalendarOpen),"Calendar",true,"GhostButton");button.Margin=new(0);button.MinHeight=0;Grid.SetColumn(button,1);grid.Children.Add(button);
        TonalMotion.SetEmbeddedField(input,true);
        var underline=new Border{Height=2,CornerRadius=new(1),Margin=new(4,0,4,0),VerticalAlignment=VerticalAlignment.Bottom,Visibility=Visibility.Collapsed,IsHitTestVisible=false};
        underline.SetResourceReference(Border.BackgroundProperty,"FocusBorder");
        Grid.SetColumnSpan(underline,2);grid.Children.Add(underline);
        var frame=FlowUi.Id(new Border{Child=grid,MinHeight=36},"DateInputFrame");
        frame.SetResourceReference(Border.BorderThicknessProperty,"ChromeBorderThickness");
        frame.SetResourceReference(Border.CornerRadiusProperty,"FieldRadius");
        frame.SetResourceReference(Border.BackgroundProperty,"FieldSurface");
        frame.SetResourceReference(Border.BorderBrushProperty,"BorderInput");
        placeholder.SetResourceReference(TextBlock.ForegroundProperty,"Placeholder");
        var root=new Grid();root.Children.Add(frame);root.Children.Add(popup);popup.PlacementTarget=frame;
        field.Children.Add(root);Content=field;
        CalendarCard=SimpleUi.Card(calendar);CalendarCard.Width=300;CalendarCard.Padding=new(16);CalendarCard.Margin=new(8);CalendarCard.SetResourceReference(EffectProperty,"PopupShadow");popup.Child=CalendarCard;TonalMotion.SetPopupDuration(popup,170);
        input.TextChanged+=(_,_)=>{placeholder.Visibility=string.IsNullOrEmpty(Text)?Visibility.Visible:Visibility.Collapsed;editing=true;try{if(string.IsNullOrWhiteSpace(Text))SelectedDate=null;else if(TryParse(Text,out var date))SelectedDate=date.ToDateTime(TimeOnly.MinValue);}finally{editing=false;}TextChanged?.Invoke(this,EventArgs.Empty);};
        void RefreshField()
        {
            bool active=frame.IsKeyboardFocusWithin||popup.IsOpen;
            frame.SetResourceReference(Border.BackgroundProperty,active?"FieldFocused":frame.IsMouseOver?"FieldHover":"FieldSurface");
            frame.SetResourceReference(Border.BorderBrushProperty,active?"FocusBorder":"BorderInput");
            underline.Visibility=active?Visibility.Visible:Visibility.Collapsed;
        }
        frame.IsKeyboardFocusWithinChanged+=(_,_)=>RefreshField();
        frame.MouseEnter+=(_,_)=>RefreshField();frame.MouseLeave+=(_,_)=>RefreshField();
        popup.Opened+=(_,_)=>RefreshField();popup.Closed+=(_,_)=>RefreshField();
        input.LostKeyboardFocus+=(_,_)=>{if(TryParse(Text,out var date))Text=date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);};
        PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){IsCalendarOpen=false;e.Handled=true;}else if(e.Key==Key.Down&&(Keyboard.Modifiers&ModifierKeys.Alt)!=0){IsCalendarOpen=true;e.Handled=true;}};
        IsEnabledChanged+=(_,_)=>{if(!IsEnabled)IsCalendarOpen=false;};Unloaded+=(_,_)=>popup.IsOpen=false;
    }
    private void DateChanged(){if(!editing){var text=SelectedDate?.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)??"";if(Text!=text)Text=text;}SelectedDateChanged?.Invoke(this,EventArgs.Empty);}
    private void Pick(DateOnly? date){SelectedDate=date?.ToDateTime(TimeOnly.MinValue);Text=date?.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)??"";popup.IsOpen=false;input.Focus();}
    private void Render()
    {
        calendar.Children.Clear();var title=new DockPanel{Margin=new(0,0,0,12)};
        Button Small(string id,string label,Action action){var b=SimpleUi.Button(id,label,action);b.MinHeight=32;b.Margin=new(0);b.Padding=new(8,4,8,4);return b;}
        var previous=SimpleUi.Decorate(Small("DatePreviousMonth","이전 달",()=>{if(month.Year>1900||month.Month>1){month=month.AddMonths(-1);Render();}}),"ChevronLeft",true,"IconButton");DockPanel.SetDock(previous,Dock.Left);title.Children.Add(previous);
        var next=SimpleUi.Decorate(Small("DateNextMonth","다음 달",()=>{if(month.Year<2099||month.Month<12){month=month.AddMonths(1);Render();}}),"ChevronRight",true,"IconButton");DockPanel.SetDock(next,Dock.Right);title.Children.Add(next);var caption=SimpleUi.Text(month.ToString("yyyy년 M월",CultureInfo.InvariantCulture),16,true);caption.TextAlignment=TextAlignment.Center;caption.Margin=new(0,4,0,0);AutomationProperties.SetAutomationId(caption,"DateMonth");title.Children.Add(caption);calendar.Children.Add(title);
        var grid=new UniformGrid{Columns=7};foreach(var (text,index) in new[]{"일","월","화","수","목","금","토"}.Select((v,i)=>(v,i))){var t=SimpleUi.Text(text,12);t.TextAlignment=TextAlignment.Center;t.Foreground=SimpleUi.Tone(index==0?"SundayText":index==6?"SaturdayText":"TextSecondary");grid.Children.Add(t);}
        for(int i=0;i<(int)month.DayOfWeek;i++)grid.Children.Add(new Border());var today=DateOnly.FromDateTime(TodayProvider());
        for(int day=1;day<=DateTime.DaysInMonth(month.Year,month.Month);day++){var date=new DateOnly(month.Year,month.Month,day);var b=Small("DateDay_"+date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),day.ToString(CultureInfo.InvariantCulture),()=>Pick(date));b.Height=34;b.Margin=new(1);b.BorderThickness=new(date==today?1:0);b.BorderBrush=SimpleUi.Tone("FocusBorder");if(SelectedDate?.Date==date.ToDateTime(TimeOnly.MinValue)){b.Background=SimpleUi.Tone("Accent");b.Foreground=SimpleUi.Tone("OnAccent");}b.ToolTip=date==today?"오늘":date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);grid.Children.Add(b);}calendar.Children.Add(grid);
        var footer=new DockPanel{Margin=new(0,12,0,0)};var clear=Small("DateClear","지우기",()=>Pick(null));DockPanel.SetDock(clear,Dock.Right);footer.Children.Add(clear);var now=Small("DateToday","오늘",()=>Pick(today));now.Foreground=SimpleUi.Tone("Accent");now.HorizontalAlignment=HorizontalAlignment.Left;footer.Children.Add(now);calendar.Children.Add(footer);
    }
}
