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
    private static readonly DateOnly FirstMonth=new(1900,1,1),LastMonth=new(2099,12,1);
    private DateOnly month;
    private bool editing;
    public Func<DateTime> TodayProvider {get;set;}=()=>DateTime.Today;
    public Border CalendarCard {get;}
    public event EventHandler? SelectedDateChanged;
    public event EventHandler? TextChanged;
    public DateTime? SelectedDate {get=>(DateTime?)GetValue(SelectedDateProperty);set=>SetValue(SelectedDateProperty,value?.Date);}
    public string Text {get=>input.Text;set=>input.Text=value;}
    public string Placeholder {get=>placeholder.Text;set=>placeholder.Text=value;}
    public bool IsCalendarOpen
    {
        get=>popup.IsOpen;
        set
        {
            if(value)
            {
                var date=DateOnly.FromDateTime(SelectedDate??TodayProvider());
                month=new(date.Year,date.Month,1);
                if(month<FirstMonth)month=FirstMonth;
                if(month>LastMonth)month=LastMonth;
                Render();
            }
            popup.IsOpen=value;
        }
    }
    public static bool TryParse(string text,out DateOnly date)=>DateOnly.TryParseExact(text.Trim(),["yyyy-MM-dd","yyyyMMdd"],CultureInfo.InvariantCulture,DateTimeStyles.None,out date);
    internal ArgumentException Invalid(string message)=>InputFeedback.Invalid(this,message,input);
    internal void AttachValidation()
    {
        if(field.Children.Count==1)field.Children.Add(InputFeedback.Attach(this,input));
    }

    private readonly Button button;
    internal void Describe(string name)
    {
        AutomationProperties.SetName(this,name);
        AutomationProperties.SetName(input,name+" 직접 입력");
        AutomationProperties.SetHelpText(input,"예: 2026-12-01 또는 20261201");
        AutomationProperties.SetName(button,name+" 선택");
    }

    public DateInput()
    {
        AutomationProperties.SetAutomationId(input,"DateText");AutomationProperties.SetName(input,"날짜 직접 입력, 예: 2026-12-01 또는 20261201");
        var grid=new Grid();grid.ColumnDefinitions.Add(new());grid.ColumnDefinitions.Add(new(){Width=new(30)});grid.Children.Add(input);grid.Children.Add(placeholder);
        button=SimpleUi.Decorate(SimpleUi.Button("DateOpen","날짜 선택",()=>IsCalendarOpen=!IsCalendarOpen),"Calendar",true,"GhostButton");button.Margin=new(0);button.MinHeight=0;Grid.SetColumn(button,1);grid.Children.Add(button);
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
        CalendarCard=SimpleUi.Card(calendar);CalendarCard.Width=320;CalendarCard.Padding=new(16);CalendarCard.Margin=new(8);CalendarCard.SetResourceReference(EffectProperty,"PopupShadow");popup.Child=CalendarCard;TonalMotion.SetPopupDuration(popup,170);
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
        calendar.Children.Clear();
        Button Action(string id,string label,System.Action run,string style="DatePopupDay")
        {
            var button=FlowUi.Id(new Button{Content=label},id);
            button.SetResourceReference(StyleProperty,style);
            button.Click+=(_,_)=>run();
            return button;
        }
        var title=new DockPanel{Margin=new(0,0,0,10)};
        var previous=SimpleUi.Decorate(Action("DatePreviousMonth","이전 달",()=>Move(-1)),"ChevronLeft",true);
        previous.IsEnabled=month>FirstMonth;DockPanel.SetDock(previous,Dock.Left);title.Children.Add(previous);
        var next=SimpleUi.Decorate(Action("DateNextMonth","다음 달",()=>Move(1)),"ChevronRight",true);
        next.IsEnabled=month<LastMonth;DockPanel.SetDock(next,Dock.Right);title.Children.Add(next);
        var caption=FlowUi.Id(SimpleUi.Copy(month.ToString("yyyy년 M월",CultureInfo.InvariantCulture),16,true),"DateMonth");
        caption.TextAlignment=TextAlignment.Center;caption.VerticalAlignment=VerticalAlignment.Center;title.Children.Add(caption);
        calendar.Children.Add(title);

        var weekdays=new UniformGrid{Columns=7,Height=22};
        foreach(var (text,index) in new[]{"일","월","화","수","목","금","토"}.Select((value,i)=>(value,i)))
        {
            var label=SimpleUi.Copy(text,12);label.TextAlignment=TextAlignment.Center;
            label.SetResourceReference(TextBlock.ForegroundProperty,index==0?"DatePopupSundayHeading":index==6?"DatePopupSaturdayHeading":"TextSecondary");
            weekdays.Children.Add(label);
        }
        calendar.Children.Add(weekdays);
        var grid=new UniformGrid{Columns=7};
        var today=DateOnly.FromDateTime(TodayProvider());
        var first=month.AddDays(-(int)month.DayOfWeek);
        var count=((int)month.DayOfWeek+DateTime.DaysInMonth(month.Year,month.Month)+6)/7*7;
        for(int i=0;i<count;i++)
        {
            var date=first.AddDays(i);
            string iso=date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
            var day=Action("DateDay_"+iso,date.Day.ToString(CultureInfo.InvariantCulture),()=>Pick(date));
            day.IsEnabled=date.Month==month.Month;
            if(day.IsEnabled&&date==today)day.Tag="Today";
            UiChrome.SetSelected(day,day.IsEnabled&&SelectedDate?.Date==date.ToDateTime(TimeOnly.MinValue));
            day.ToolTip=date==today?"오늘":iso;
            AutomationProperties.SetName(day,date==today?$"{iso} · 오늘":iso);
            grid.Children.Add(day);
        }
        calendar.Children.Add(grid);
        var footer=new DockPanel{Margin=new(0,10,0,0)};
        var clear=Action("DateClear","지우기",()=>Pick(null),"DatePopupAction");
        DockPanel.SetDock(clear,Dock.Right);footer.Children.Add(clear);
        var now=Action("DateToday","오늘",()=>Pick(today),"DatePopupAction");
        now.HorizontalAlignment=HorizontalAlignment.Left;footer.Children.Add(now);calendar.Children.Add(footer);
    }

    private void Move(int offset)
    {
        var next=month.AddMonths(offset);
        if(next<FirstMonth||next>LastMonth)return;
        month=next;Render();
    }
}
