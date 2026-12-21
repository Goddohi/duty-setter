using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using DutySetter.App.ViewModels;
using DutySetter.App.Views;
using DutySetter.Domain.Model;
namespace DutySetter.App.Simple;

public sealed class SimpleShiftsPage : SimpleEditor
{
    private sealed record Inputs(SimpleShift Shift,TextBox Start,TextBox End,TextBox Count);
    private sealed class Card(SimpleCard value,StackPanel panel){public SimpleCard Value=value;public StackPanel Panel=panel;public List<Inputs> Inputs=[]; public Dictionary<ShiftPreset,Button> ModeButtons {get;}=new();}
    private readonly List<Card> cards=[];
    private readonly CheckBox night,total,holiday;
    private readonly CheckBox ignoreStatutory;
    private readonly ComboBox method,daily;
    private bool dailyChanged;
    private readonly Grid cardGrid=new();
    private readonly List<RadioButton> scheduleOptions=[];
    private ScheduleGrouping grouping;
    private bool switching;
    private readonly TextBlock groupingHint=SimpleUi.Text("",12);
    private static readonly string[] ModeHints=["날 종류마다 별도 카드와 순번을 사용합니다.","평일은 따로, 토요일·휴일은 카드와 순번을 공유합니다.","평일·토요일은 카드와 순번을 공유하고 휴일은 따로입니다.","모든 날이 하나의 카드와 순번을 공유합니다."];
    public SimpleShiftsPage(SettingsViewModel session,Action<string> navigate):base(session,"근무 설정","평일 · 토요일 · 휴일마다 몇 교대로 돌릴지만 고르세요. 시간과 필요한 인원은 바꿀 수 있습니다.","ShiftsHeading")
    {
        grouping=session.Current.ScheduleGrouping;
        var labelsPanel=(StackPanel)Heading.Children[0];labelsPanel.Children.RemoveAt(1);labelsPanel.Margin=new(0,0,0,4);
        var meta=new Grid();meta.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});meta.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        var options=FlowUi.Id(new UniformGrid{Rows=1,Columns=4,HorizontalAlignment=HorizontalAlignment.Right},"ScheduleSelector");
        var optionRail=SimpleUi.SegmentTrack(options);Grid.SetColumn(optionRail,1);meta.Children.Add(optionRail);
        System.Windows.Input.KeyboardNavigation.SetTabNavigation(options,System.Windows.Input.KeyboardNavigationMode.Once);
        string[] labels=["모두 따로","주말 묶기","평일·토 묶기","모두 같이"];
        for(int i=0;i<labels.Length;i++){var value=(ScheduleGrouping)i;var radio=FlowUi.Id(new RadioButton{Content=labels[i],GroupName="ScheduleGrouping",IsChecked=grouping==value,MinHeight=28,FontSize=12,Margin=new(0,0,0,0)},"ScheduleMode_"+i);radio.SetResourceReference(StyleProperty,"ScheduleOption");radio.Checked+=(_,_)=>SwitchGrouping(value);scheduleOptions.Add(radio);options.Children.Add(radio);}groupingHint.Text=ModeHints[(int)grouping];groupingHint.Margin=new(0,0,12,0);groupingHint.Foreground=SimpleUi.Tone("MutedText");groupingHint.VerticalAlignment=VerticalAlignment.Center;groupingHint.TextWrapping=TextWrapping.NoWrap;groupingHint.TextTrimming=TextTrimming.CharacterEllipsis;
        meta.Children.Add(groupingHint);labelsPanel.Children.Add(meta);Heading.ToolTip="묶인 날은 하나의 카드와 순번을 공유합니다. 묶을 때 먼저 나온 카드의 설정·다음 차례를 사용합니다.";
        RenderCards(SimpleSettingsMapper.GroupCards(SimpleSettingsMapper.Read(session.Current),grouping));Body.Children.Add(cardGrid);
        var rules=SimpleSettingsMapper.ReadRules(session.Current);var rulePanel=new StackPanel();rulePanel.Children.Add(SimpleUi.Copy("기본 규칙",18,true));
        var choices=new WrapPanel();night=Check("NightRest","연속 야간 뒤 하루 쉬기",rules.NightRest);total=Check("TotalBalance","근무 횟수 고르게",rules.TotalBalance);holiday=Check("HolidayBalance","휴일 근무 고르게",rules.HolidayBalance);
        foreach(var (box,key,help) in new[]{
            (night,"NightRest","연속 야간이 끝난 뒤 하루 쉽니다. 예: 화·수 연속 야간은 가능하며, 수요일 야간이 마지막이면 목요일은 쉽니다."),
            (total,"TotalBalance","월 근무 횟수 차이를 줄입니다. 예: A와 B의 전체 근무 횟수를 가깝게 맞춥니다."),
            (holiday,"HolidayBalance","휴일 근무를 골고루 나눕니다. 예: 일요일·공휴일 당직이 한 사람에게 몰리지 않게 합니다.")})
        {
            var pair=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,4,20,8)};
            box.Margin=new(0,0,4,0);box.VerticalAlignment=VerticalAlignment.Center;
            pair.Children.Add(box);Watch(box);
            pair.Children.Add(HelpHint.Create("Help"+key,(string)box.Content,help));
            choices.Children.Add(pair);
        }
        rulePanel.Children.Add(choices);
        method=FlowUi.Choice("AssignmentMethod",[("Auto","필요할 때 자동 조정"),("Strict","명단 순서 엄격")],session.Current.Mode==DutySetter.Domain.Model.ScheduleMode.Fairness?"Auto":"Strict");method.MinWidth=220;method.SelectionChanged+=(_,_)=>Dirty();
        var methodRow=new WrapPanel();var methodTitle=SimpleUi.Text("배정 방식",14);methodTitle.Margin=new(0,10,16,0);methodRow.Children.Add(methodTitle);methodRow.Children.Add(method);
        var dailyOptions=new List<(string,string)>{("One","하루 1교대만(기본)"),("Two","하루 2교대까지")};
        bool legacy=session.Current.AllowMultipleShiftsPerDay&&session.Current.MaxShiftsPerDay!=2;
        if(legacy)dailyOptions.Add(("Existing",$"하루 {session.Current.MaxShiftsPerDay}교대까지(기존값)"));
        daily=FlowUi.Choice("DailyWorkLimit",dailyOptions,legacy?"Existing":session.Current.AllowMultipleShiftsPerDay?"Two":"One");daily.MinWidth=190;daily.SelectionChanged+=(_,_)=>{dailyChanged=true;Dirty();};
        var dailyTitle=SimpleUi.Text("한 사람 하루 근무",14);dailyTitle.Margin=new(16,10,8,0);methodRow.Children.Add(dailyTitle);methodRow.Children.Add(daily);
        var dailyHelp=HelpHint.Create("HelpDailyWorkLimit","한 사람 하루 근무",
            "주간 07–15 후 같은 날 저녁 15–23 근무를 허용할지 정합니다. 1교대는 하루 한 번만, 2교대는 두 번까지입니다.");
        dailyHelp.Margin=new(4,2,0,0);methodRow.Children.Add(dailyHelp);
        rulePanel.Children.Add(methodRow);
        ignoreStatutory=Check("IgnoreStatutoryHolidays","공휴일은 휴일로 판단하지 않기",session.Current.IgnoreStatutoryHolidays);
        ignoreStatutory.Margin=new(0);ignoreStatutory.SetResourceReference(StyleProperty,"HolidaySwitch");Watch(ignoreStatutory);
        var statutoryOption=new StackPanel();
        statutoryOption.Children.Add(SimpleUi.Copy("공휴일은 휴일로 판단하지 않기",14,true));
        var statutoryNote=SimpleUi.Copy("공휴일만 휴일에서 제외합니다 (일요일, 직접 만든 휴일은 휴일입니다)",13);
        statutoryNote.Foreground=SimpleUi.Tone("TextSecondary");statutoryOption.Children.Add(statutoryNote);
        ignoreStatutory.Content=statutoryOption;
        System.Windows.Automation.AutomationProperties.SetName(ignoreStatutory,"공휴일은 휴일로 판단하지 않기");
        var statutoryCard=new Border{Child=ignoreStatutory,CornerRadius=new(10),Padding=new(12,6,12,6),Margin=new(0,6,0,0)};
        void ShadeStatutory()=>statutoryCard.Background=SimpleUi.Tone(ignoreStatutory.IsChecked==true?"SelectionBackground":"SummarySurface");
        ignoreStatutory.Checked+=(_,_)=>ShadeStatutory();ignoreStatutory.Unchecked+=(_,_)=>ShadeStatutory();
        ShadeStatutory();rulePanel.Children.Add(statutoryCard);
        ignoreStatutory.Checked+=(_,_)=>UpdateHolidayScope();ignoreStatutory.Unchecked+=(_,_)=>UpdateHolidayScope();
        UpdateHolidayScope();
        var rulesCard=FlowUi.Id(SimpleUi.Card(rulePanel),"RulesCard");rulesCard.Padding=new(24,16,24,16);Body.Children.Add(rulesCard);
        System.Windows.Automation.AutomationProperties.SetHelpText(method,
            "기존 상세 설정을 저장하면 표시된 교대·규칙·배정 방식으로 바뀝니다. 과거 확정 근무표는 유지됩니다.");
        cardGrid.SizeChanged+=(_,_)=>ArrangeCards();
        Loading=false;
    }
    private void UpdateHolidayScope()
    {
        foreach(var card in cards)
        {
            var heading=(DockPanel)card.Panel.Children[0];
            var caption=(TextBlock)heading.Children[0];
            if(SimpleSettingsMapper.Days(card.Value).Count==1&&card.Value.Day==SimpleDay.Holiday)
                caption.Text=ignoreStatutory?.IsChecked==true?"일요일 · 직접 만든 휴일":"일요일 · 공휴일";
        }
    }
    private void RenderCards(IReadOnlyList<SimpleCard> values)
    {
        cardGrid.Children.Clear();cards.Clear();
        foreach(var value in values)
        {
            var body=new StackPanel();var card=new Card(value,body);cards.Add(card);Render(card);
            var border=SimpleUi.Card(body);border.Padding=new(18,14,18,14);border.MinHeight=318;
            if(values.Count==1){border.MaxWidth=560;border.HorizontalAlignment=HorizontalAlignment.Left;border.MinWidth=320;}
            cardGrid.Children.Add(border);
        }
        ArrangeCards();UpdateHolidayScope();
    }

    private void ArrangeCards()
    {
        int columns=cardGrid.ActualWidth is >0 and <790?1:Math.Max(1,cards.Count);
        int rows=(cards.Count+columns-1)/columns;
        if(cardGrid.ColumnDefinitions.Count!=columns||cardGrid.RowDefinitions.Count!=rows)
        {
            cardGrid.ColumnDefinitions.Clear();cardGrid.RowDefinitions.Clear();
            for(int i=0;i<columns;i++)cardGrid.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});
            for(int i=0;i<rows;i++)cardGrid.RowDefinitions.Add(new(){Height=GridLength.Auto});
        }
        for(int i=0;i<cards.Count;i++)
        {
            var card=(Border)cardGrid.Children[i];
            Grid.SetColumn(card,i%columns);Grid.SetRow(card,i/columns);
            card.Margin=new(0,0,i%columns==columns-1?0:16,16);
        }
    }
    private static TimeOnly Time(TextBox box)=>TimeOnly.TryParseExact(box.Text.Trim(),"HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out var t)
        ?t:throw InputFeedback.Invalid(box,"시간은 07:00처럼 시:분으로 입력하세요.");
    private static int Count(TextBox box)=>int.TryParse(box.Text,NumberStyles.Integer,CultureInfo.InvariantCulture,out var value)&&value is >=1 and <=30
        ?value:throw InputFeedback.Invalid(box,"필요 인원은 1명에서 30명 사이의 숫자로 입력하세요.");
    private SimpleCard[] CaptureCards()=>cards.Select(c=>c.Value with {Shifts=c.Inputs.Select(i=>i.Shift with {Start=Time(i.Start),End=Time(i.End),Count=Count(i.Count)}).ToArray()}).ToArray();
    private void SwitchGrouping(ScheduleGrouping value)
    {
        if(Loading||switching||value==grouping)return;
        try{var expanded=CaptureCards().SelectMany(c=>SimpleSettingsMapper.Days(c).Select(day=>c with {Day=day,Days=[]})).ToArray();grouping=value;groupingHint.Text=ModeHints[(int)grouping];RenderCards(SimpleSettingsMapper.GroupCards(expanded,value));Dirty();}
        catch(Exception ex) when(ex is ArgumentException or FormatException or OverflowException){switching=true;scheduleOptions[(int)grouping].IsChecked=true;switching=false;Session.Inform(ex.Message);}
    }
    private static CheckBox Check(string id,string text,bool value)=>FlowUi.Id(new CheckBox{Content=text,IsChecked=value,Margin=new(0,4,20,8),MinHeight=24},id);
    private void Render(Card card)
    {
        var panel=card.Panel;panel.Children.Clear();card.Inputs.Clear();card.ModeButtons.Clear();var heading=new DockPanel{Margin=new(0,0,0,10)};var hint=SimpleUi.Copy(SimpleSettingsMapper.Days(card.Value).Count>1?"함께 이어지는 순번":card.Value.Day==SimpleDay.Weekday?"월 – 금":card.Value.Day==SimpleDay.Saturday?"토":"일요일 · 공휴일",12);hint.Foreground=SimpleUi.Tone("TextSecondary");hint.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(hint,Dock.Right);heading.Children.Add(hint);heading.Children.Add(SimpleUi.Copy(SimpleSettingsMapper.Caption(card.Value),18,true));panel.Children.Add(heading);
        if(card.Value.Day==SimpleDay.Holiday&&SimpleSettingsMapper.Days(card.Value).Count==1)
        {
            FlowUi.Id(hint,"HolidayScope");
            if(ignoreStatutory?.IsChecked==true)hint.Text="일요일 · 직접 만든 휴일";
        }
        var modes=new UniformGrid{Columns=4,Margin=new(0,0,0,12)};
        foreach(var (preset,label) in new[]{(ShiftPreset.Three,"3교대"),(ShiftPreset.Two,"2교대"),(ShiftPreset.Duty,"당직"),(ShiftPreset.None,"없음")})
        {
            var b=SimpleUi.Button($"Mode_{card.Value.Day}_{preset}",label,()=>
            {
                if(card.Value.Preset==preset)return;
                bool returnFocus=card.Panel.IsKeyboardFocusWithin;
                card.Value=SimpleSettingsMapper.Preset(card.Value.Day,preset) with {Days=card.Value.Days};
                Render(card);Dirty();
                if(returnFocus){card.Panel.UpdateLayout();card.ModeButtons[preset].Focus();}
            });
            card.ModeButtons.Add(preset,b);b.Padding=new(3);b.Margin=new(0);b.FontSize=12;
            UiChrome.SetSelected(b,card.Value.Preset==preset);b.IsTabStop=card.Value.Preset==preset;modes.Children.Add(b);
        }
        var modeRail=SimpleUi.Segments(modes.Children.OfType<Button>().ToArray().Select(b=>{modes.Children.Remove(b);return b;}).ToArray());modeRail.Margin=new(0,0,0,10);panel.Children.Add(modeRail);
        foreach(var (shift,index) in card.Value.Shifts.Select((v,i)=>(v,i)))
        {
            var line=new DockPanel{MinHeight=44,Margin=new(0,2,0,2)};
            var count=SimpleUi.Input($"Count_{card.Value.Day}_{index}",shift.Count.ToString(CultureInfo.InvariantCulture),44);count.Padding=new(4,3,4,3);count.Margin=new(0);count.TextAlignment=TextAlignment.Center;
            var people=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};people.Children.Add(count);
            var unit=SimpleUi.Copy("명",12);unit.Margin=new(4,0,0,0);unit.VerticalAlignment=VerticalAlignment.Center;people.Children.Add(unit);DockPanel.SetDock(people,Dock.Right);line.Children.Add(people);
            var fields=new Grid{VerticalAlignment=VerticalAlignment.Center,Width=114,Margin=new(8,0,10,0)};
            fields.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});fields.ColumnDefinitions.Add(new(){Width=GridLength.Auto});fields.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});
            var start=SimpleUi.Input($"Start_{card.Value.Day}_{index}",shift.Start.ToString("HH:mm"));var end=SimpleUi.Input($"End_{card.Value.Day}_{index}",shift.End.ToString("HH:mm"));
            foreach(var input in new[]{start,end}){input.Width=double.NaN;input.FontSize=13;input.Padding=new(4,3,4,3);input.Margin=new(0);input.TextAlignment=TextAlignment.Center;}
            void EndLabel(){bool overnight=TimeOnly.TryParse(end.Text,out var finish)&&TimeOnly.TryParse(start.Text,out var begin)&&finish<=begin;end.ToolTip=overnight?"다음 날 종료":null;System.Windows.Automation.AutomationProperties.SetName(end,overnight?"다음 날 종료 시각":"종료 시각");}
            start.TextChanged+=(_,_)=>EndLabel();end.TextChanged+=(_,_)=>EndLabel();EndLabel();
            fields.Children.Add(start);var dash=SimpleUi.Copy("–",13);dash.Margin=new(3,0,3,0);dash.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(dash,1);fields.Children.Add(dash);Grid.SetColumn(end,2);fields.Children.Add(end);
            DockPanel.SetDock(fields,Dock.Right);line.Children.Add(fields);

            var title=new DockPanel{VerticalAlignment=VerticalAlignment.Center};
            var role=shift.Label switch {"저"=>"Evening","야"=>"Night","당"=>"Duty",_=>"Day"};
            title.Children.Add(new Border{Width=8,Height=8,CornerRadius=new(4),Background=SimpleUi.Tone(role+"ShiftLine"),Margin=new(0,0,5,0),VerticalAlignment=VerticalAlignment.Center});
            var name=SimpleUi.Copy(shift.Name,13,true);
            name.TextWrapping=TextWrapping.NoWrap;
            name.TextTrimming=TextTrimming.CharacterEllipsis;
            name.Focusable=true;
            name.ToolTip=shift.Name;
            ToolTipService.SetShowsToolTipOnKeyboardFocus(name,true);
            System.Windows.Automation.AutomationProperties.SetName(name,shift.Name);
            title.Children.Add(name);
            line.Children.Add(title);
            panel.Children.Add(line);
            foreach(var input in new[]{start,end,count}){panel.Children.Add(InputFeedback.Attach(input));Watch(input);}
            card.Inputs.Add(new(shift,start,end,count));
        }
        if(card.Value.Shifts.Count==0)panel.Children.Add(SimpleUi.Copy("이 날은 근무를 넣지 않습니다.",14));
        panel.Children.Add(new Border{Height=Math.Max(0,(3-card.Value.Shifts.Count)*48-(card.Value.Shifts.Count==0?22:0))});

        var total=new DockPanel();
        var sum=FlowUi.Id(SimpleUi.Copy($"{card.Value.Shifts.Sum(s=>s.Count)}명",16,true),"RequiredPeople_"+card.Value.Day);
        DockPanel.SetDock(sum,Dock.Right);total.Children.Add(sum);
        var totalLabel=SimpleUi.Copy("하루 필요 인원",13);totalLabel.Foreground=SimpleUi.Tone("TextSecondary");totalLabel.VerticalAlignment=VerticalAlignment.Center;total.Children.Add(totalLabel);panel.Children.Add(new Border{Child=total,CornerRadius=new(10),Padding=new(10,8,10,8),Margin=new(0,10,0,0),Background=SimpleUi.Tone("SummarySurface")});
        void UpdateTotal()
        {
            int value=0;foreach(var input in card.Inputs){if(!int.TryParse(input.Count.Text,NumberStyles.Integer,CultureInfo.InvariantCulture,out int count)||count is <1 or >30){sum.Text="–";return;}value+=count;}
            sum.Text=$"{value}명";
        }
        foreach(var input in card.Inputs)input.Count.TextChanged+=(_,_)=>UpdateTotal();
    }
    protected override bool Apply()
    {
        var values=CaptureCards();
        var current=Session.Current;
        var withHoliday=current with {IgnoreStatutoryHolidays=ignoreStatutory.IsChecked==true};
        var rules=new SimpleRules(night.IsChecked==true,total.IsChecked==true,holiday.IsChecked==true);
        bool auto=FlowUi.Value(method)=="Auto";
        if(withHoliday.IgnoreStatutoryHolidays!=current.IgnoreStatutoryHolidays&&!dailyChanged&&grouping==current.ScheduleGrouping&&
            rules==SimpleSettingsMapper.ReadRules(current)&&auto==(current.Mode==ScheduleMode.Fairness)&&
            SimpleSettingsMapper.GroupCards(SimpleSettingsMapper.Read(current),grouping).Zip(values,
                (old,edited)=>old.Day==edited.Day&&old.Shifts.SequenceEqual(edited.Shifts)).All(same=>same))
            return Session.Change(withHoliday,Session.Positions);
        var mapped=SimpleSettingsMapper.Write(withHoliday,Session.Positions,values,rules,auto,grouping);
        var settings=dailyChanged&&FlowUi.Value(daily)!="Existing"?mapped.Settings with {AllowMultipleShiftsPerDay=FlowUi.Value(daily)=="Two",MaxShiftsPerDay=2}:mapped.Settings;
        return Session.Change(settings,mapped.Positions);
    }
}



