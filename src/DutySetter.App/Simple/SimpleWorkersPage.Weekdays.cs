using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using DutySetter.App.Views;
using DutySetter.Domain.Model;
using DutySetter.Domain.Rules;

namespace DutySetter.App.Simple;

public sealed partial class SimpleWorkersPage
{
    internal void OpenAvailability(string id)
    {
        var row=rows.FirstOrDefault(item=>item.Worker.Id==id&&item.View.Visibility==Visibility.Visible);
        if(row is null)return;
        row.View.BringIntoView();
        OpenWeekdays(row);
    }

    private CustomPopupPlacement[] PlaceWeekdays(Size popup,Size target,Point offset)
    {
        if(weekdayPopup.PlacementTarget is not FrameworkElement anchor||!IsAncestorOf(anchor))
            return [new(new Point(0,target.Height+4),PopupPrimaryAxis.Horizontal)];
        var at=anchor.TranslatePoint(new Point(),this);
        if(at.X>=popup.Width+8)
            return [new(new Point(-popup.Width-8,Math.Clamp(at.Y,0,Math.Max(0,ActualHeight-popup.Height))-at.Y),PopupPrimaryAxis.Vertical)];
        double x=Math.Clamp(at.X+target.Width-popup.Width,0,Math.Max(0,ActualWidth-popup.Width))-at.X;
        double y=Math.Clamp(at.Y+target.Height+4,0,Math.Max(0,ActualHeight-popup.Height))-at.Y;
        if(at.Y+target.Height+4+popup.Height>ActualHeight&&at.Y>=popup.Height+4)y=-popup.Height-4;
        return [new(new Point(x,y),PopupPrimaryAxis.Horizontal)];
    }

    private IReadOnlyList<DayOfWeek>? DaysOf(Row row) => dayChanges.TryGetValue(row.Worker.Id,out var edited)
        ?edited:row.Worker.AvailableDays;
    private DateOnly? WeekOf(Row row)=>weekChanges.TryGetValue(row.Worker.Id,out var start)?start:row.Worker.BiweeklyStart;
    private IReadOnlyList<string>? ShiftsOf(Row row)=>shiftChanges.TryGetValue(row.Worker.Id,out var types)
        ?types:row.Worker.AvailableShiftTypeIds;
    private bool OppositeWeeks(DateOnly? a,DateOnly? b)=>a is { } first&&b is { } other&&
        (Worker.WeekStartDayNumber(first,Session.Current.WeekStart)-Worker.WeekStartDayNumber(other,Session.Current.WeekStart))%14!=0;

    private void UpdateDayChip(Row row)
    {
        var days=DaysOf(row);
        var alternating=WeekOf(row);
        var fixes=fixedDays.Where(r=>r.Enabled).Select(r=>r.Params).OfType<FixedWeekdayParams>().Where(p=>p.WorkerId==row.Worker.Id).ToArray();
        bool fixedTurn=fixes.Length>0;
        string label=days is null?"모든 요일":WeekdayText.Label(days);
        row.DaysChip.Content=alternating is not null?days is null?"격주":$"격주 {days.Count}일":days is {Count:>=6}?$"주{days.Count}일":label;
        row.DaysChip.Background=SimpleUi.Tone(days is null&&alternating is null?"FieldSurface":"SelectionBackground");
        row.DaysChip.Foreground=SimpleUi.Tone(days is null&&alternating is null?"TextControl":"NavigationSelectedText");
        UiChrome.SetIcon(row.DaysChip,fixedTurn?SimpleUi.Glyph("Pin"):"");
        var tracks=Session.Current.Tracks.Where(t=>fixes.Any(p=>p.TrackId==t.Id)).Select(t=>t.Name);
        row.DaysChip.ToolTip=label+(alternating is { } week?$" · {week:M월 d일}이 있는 주부터 격주":"")+
            " · "+ShiftAvailabilityUi.Caption(availableTypes,ShiftsOf(row))+
            (fixedTurn?" · 고정 담당 "+string.Join(" · ",tracks):"");
        AutomationProperties.SetName(row.DaysChip,$"{row.Name.Text} 가능 요일 · {row.DaysChip.ToolTip}");
        var badge=ShiftAvailabilityUi.Badge(availableTypes,row.Worker with {AvailableShiftTypeIds=ShiftsOf(row)},"WorkerShiftBadge_"+row.Worker.Id);
        row.ShiftBadgeSlot.Child=badge;
        if(badge is not null)
        {
            badge.Margin=new(2,0,6,0);
            badge.Measure(new(double.PositiveInfinity,double.PositiveInfinity));
        }
        row.Name.Margin=new(4,0,2+(badge?.DesiredSize.Width??0),0);
    }

    private static void DescribeOverlap(TextBlock note,string? partner,IEnumerable<DayOfWeek>? days,IEnumerable<DayOfWeek>? other,bool oppositeWeeks=false)
    {
        var shared=(days??WeekdayText.Days).Intersect(other??WeekdayText.Days).ToArray();
        note.Text=partner is null?"":oppositeWeeks?$"{partner} 님과 격주 근무 주가 서로 다릅니다. 시작 주를 확인해 주세요.":
            shared.Length==0?$"{partner} 님과 둘 다 가능한 요일이 없습니다. 두 사람의 요일을 확인해 주세요.":
            $"{partner} 님과 둘 다 가능한 요일 · {WeekdayText.Label(shared)}";
        note.Foreground=SimpleUi.Tone(shared.Length==0||oppositeWeeks?"WarningText":"InfoText");
        note.Visibility=partner is null?Visibility.Collapsed:Visibility.Visible;
    }

    private void OpenWeekdays(Row row)
    {
        weekdayPopup.IsOpen=false;
        var chosen=(DaysOf(row)??WeekdayText.Days).ToHashSet();
        var originalShifts=ShiftsOf(row);
        var selectedShifts=availableTypes.Where(type=>originalShifts is null||originalShifts.Contains(type.Id))
            .Select(type=>type.Id).ToHashSet(StringComparer.Ordinal);
        bool Own(RuleConfig rule)=>rule.Enabled&&rule.Params is FixedWeekdayParams p&&p.WorkerId==row.Worker.Id;
        var previous=fixedDays.Where(Own).ToArray();
        var fixes=previous.Select(r=>(FixedWeekdayParams)r.Params)
            .GroupBy(p=>p.TrackId).ToDictionary(group=>group.Key,group=>group.SelectMany(p=>p.Days).ToHashSet());
        var related=relations.Where(r=>r.Enabled).Select(r=>r.Params).OfType<WorkRelationParams>()
            .FirstOrDefault(p=>p.Relation==RelationKind.Together&&(p.WorkerA==row.Worker.Id||p.WorkerB==row.Worker.Id));
        var mate=related is null?null:rows.FirstOrDefault(r=>r.Worker.Id==(related.WorkerA==row.Worker.Id?related.WorkerB:related.WorkerA));
        var existing=Session.Current.Workers.Any(w=>w.Id==row.Worker.Id);
        var tracks=Session.Current.Tracks.Where(t=>t.Form==TrackForm.Queue&&(!existing||t.QueueWorkerIds.Contains(row.Worker.Id))).ToArray();
        var panel=new StackPanel();
        DateOnly? existingWeek=WeekOf(row);
        var weekly=FlowUi.Id(new RadioButton{Content="매주",GroupName="WeekFrequency",IsChecked=existingWeek is null,Margin=new(0,0,12,0)},"FrequencyWeekly");
        var alternating=FlowUi.Id(new RadioButton{Content="격주",GroupName="WeekFrequency",IsChecked=existingWeek is not null},"FrequencyAlternate");
        var start=SimpleUi.Date("BiweeklyStart",existingWeek??DateOnly.FromDateTime(DateTime.Today));start.Margin=new(12,0,0,0);
        var frequency=new DockPanel();
        var options=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        options.Children.Add(weekly);options.Children.Add(alternating);DockPanel.SetDock(options,Dock.Right);frequency.Children.Add(options);
        frequency.Children.Add(SimpleUi.Copy("가능 요일 · 이 요일에만 배정합니다.",13));
        var cycle=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,6,0,0)};
        var cycleLabel=SimpleUi.Copy("선택한 날짜가 있는 주부터 격주",13);cycleLabel.VerticalAlignment=VerticalAlignment.Center;
        cycle.Children.Add(cycleLabel);cycle.Children.Add(start);cycle.Visibility=existingWeek is null?Visibility.Collapsed:Visibility.Visible;
        DateOnly? ReadWeek()=>alternating.IsChecked==true&&DateInput.TryParse(start.Text,out var value)?value:null;
        var heading=new DockPanel();
        void Close(){weekdayPopup.IsOpen=false;row.DaysChip.Focus();}
        var close=SimpleUi.Decorate(SimpleUi.Button("CloseWorkerDays","닫기",Close),"Close",true,"GhostButton");
        close.Width=32;close.MinHeight=32;close.Margin=new(8,0,0,0);DockPanel.SetDock(close,Dock.Right);
        heading.Children.Add(close);
        var headingText=new StackPanel();
        var title=SimpleUi.Copy(row.Name.Text+"의 근무 조건",19,true);headingText.Children.Add(title);
        var summary=FlowUi.Id(SimpleUi.Copy("",14,true),"WorkerAvailabilitySummary");
        summary.Foreground=SimpleUi.Tone("Accent");
        AutomationProperties.SetLiveSetting(summary,AutomationLiveSetting.Polite);headingText.Children.Add(summary);
        heading.Children.Add(headingText);
        Button? apply=null;
        var error=FlowUi.Id(SimpleUi.Copy("",13),"FixedWeekdayError");error.Foreground=SimpleUi.Tone("ErrorText");
        var daysHost=new ContentControl();
        var track=FlowUi.Choice("FixedWeekdayTrack",tracks.Select(t=>(t.Id,t.Name)),tracks.FirstOrDefault()?.Id);
        bool CanFix(string id)=>tracks.FirstOrDefault(t=>t.Id==id)?.QueueShiftTypeId is not { } type||
            availableTypes.Count==0||selectedShifts.Contains(type);
        void ValidateDraft()
        {
            var days=chosen.Count==7?"모든 요일":string.Concat(WeekdayText.Days.Where(chosen.Contains).Select(WeekdayText.Short));
            summary.Text=(ReadWeek() is null?"":"격주 · ")+days+" · "+ShiftAvailabilityUi.Caption(availableTypes,selectedShifts);
            var conflict=tracks.FirstOrDefault(t=>!CanFix(t.Id)&&fixes.GetValueOrDefault(t.Id)?.Count>0);
            string issue=chosen.Count==0?"근무할 수 있는 요일을 한 개 이상 선택하세요.":
                availableTypes.Count>0&&selectedShifts.Count==0?"근무를 하나 이상 선택하세요.":
                alternating.IsChecked==true&&ReadWeek() is null?"격주 근무의 시작 주에 속하는 날짜를 입력해 주세요.":
                fixes.Values.SelectMany(value=>value).Any(day=>!chosen.Contains(day))?"고정 요일은 근무 가능한 요일에서 선택하세요.":
                conflict is not null?$"{ShiftAvailabilityUi.Label(availableTypes,availableTypes.FirstOrDefault(t=>t.Id==conflict.QueueShiftTypeId))} 고정 담당을 확인하세요.":"";
            error.Text=issue;error.Visibility=issue.Length==0?Visibility.Collapsed:Visibility.Visible;
            if(apply is not null)apply.IsEnabled=issue.Length==0;
            if(daysHost.Content is UniformGrid fixedChoices)
                foreach(var (choice,index) in fixedChoices.Children.OfType<ToggleButton>().Select((item,i)=>(item,i)))
                    choice.IsEnabled=choice.IsChecked==true||chosen.Contains(WeekdayText.Days[index])&&
                        FlowUi.Value(track) is { } id&&CanFix(id);
        }
        panel.Children.Add(frequency);panel.Children.Add(cycle);
        var overlap=FlowUi.Id(SimpleUi.Copy("",13,true),"WeekdayOverlap");
        AutomationProperties.SetLiveSetting(overlap,AutomationLiveSetting.Polite);
        var overlapLine=new DockPanel();
        var overlapIcon=SimpleUi.Icon("Info",15);overlapIcon.Margin=new(0,0,8,0);DockPanel.SetDock(overlapIcon,Dock.Left);
        overlapLine.Children.Add(overlapIcon);overlapLine.Children.Add(overlap);
        var overlapCard=new Border{Child=overlapLine,Padding=new(12,8,12,8),CornerRadius=new(8),Margin=new(0,16,0,0)};
        void RefreshOverlap()
        {
            var mateDays=mate is null?null:DaysOf(mate);
            bool opposite=mate is not null&&OppositeWeeks(ReadWeek(),WeekOf(mate));
            DescribeOverlap(overlap,mate?.Name.Text,chosen,mateDays,opposite);
            bool conflict=mate is not null&&(opposite||!chosen.Intersect(mateDays??WeekdayText.Days).Any());
            if(!conflict&&mate is not null&&availableTypes.Count>0)
            {
                var teammate=mate.Worker with {AvailableShiftTypeIds=ShiftsOf(mate)};
                if(!selectedShifts.Any(id=>ShiftEligibility.Allows(Session.Current,teammate,id)&&
                    ShiftEligibility.Allows(Session.Current,row.Worker with {AvailableShiftTypeIds=null},id)))
                {
                    overlap.Text=$"{mate.Name.Text} 님과 둘 다 가능한 근무가 없습니다.";
                    overlap.Foreground=SimpleUi.Tone("WarningText");conflict=true;
                }
            }
            overlapCard.Visibility=overlap.Visibility;
            overlapCard.Background=SimpleUi.Tone(conflict?"PendingBackground":"SelectionBackground");
            overlapIcon.Glyph=SimpleUi.Glyph(conflict?"Warning":"Info");
            overlapIcon.Foreground=overlap.Foreground;
            ValidateDraft();
        }
        var available=Choices("Available_",chosen,RefreshOverlap);panel.Children.Add(available);
        var presets=new WrapPanel();
        foreach(var (id,label,days) in new (string,string,DayOfWeek[])[]
        {
            ("Weekdays","평일 전체",WeekdayText.Days[..5]),("Mwf","월수금",[DayOfWeek.Monday,DayOfWeek.Wednesday,DayOfWeek.Friday]),
            ("Tt","화목",[DayOfWeek.Tuesday,DayOfWeek.Thursday]),("All","모든 요일",WeekdayText.Days)
        })
        {
            var b=SimpleUi.Button("DaysPreset_"+id,label,()=>
            {
                foreach(var (choice,i) in available.Children.OfType<ToggleButton>().Select((choice,i)=>(choice,i)))
                    choice.IsChecked=days.Contains(WeekdayText.Days[i]);
            });
            b.MinHeight=28;b.Padding=new(8,0,8,0);presets.Children.Add(b);
        }
        panel.Children.Add(presets);
        if(availableTypes.Count>0)
        {
            var shiftHeader=new DockPanel{Margin=new(0,18,0,6)};
            var choices=new WrapPanel();
            var all=SimpleUi.Button("SelectAllWorkerShifts","모두 선택",()=>
            {
                foreach(var choice in choices.Children.OfType<ToggleButton>())choice.IsChecked=true;
            });
            all.SetResourceReference(StyleProperty,"GhostButton");all.FontSize=13;all.MinHeight=26;all.Padding=new(8,0,8,0);
            all.Margin=new(0);DockPanel.SetDock(all,Dock.Right);
            shiftHeader.Children.Add(all);
            var label=SimpleUi.Copy("가능 근무",14,true);label.VerticalAlignment=VerticalAlignment.Center;shiftHeader.Children.Add(label);
            panel.Children.Add(shiftHeader);
            var labels=availableTypes.Select(type=>(Type:type,Name:ShiftAvailabilityUi.Label(availableTypes,type))).ToArray();
            bool equalWidths=labels.Length==3&&labels.All(item=>item.Name.Length<=8);
            foreach(var (type,name) in labels)
            {
                var caption=new TextBlock{Text=name,TextWrapping=TextWrapping.Wrap,MaxWidth=360,Margin=new(0,5,0,5)};
                var choice=FlowUi.Id(new ToggleButton{Content=caption,IsChecked=selectedShifts.Contains(type.Id)},"AvailableShift_"+type.Id);
                choice.SetResourceReference(StyleProperty,"AvailableShiftChoice");
                if(equalWidths)choice.Width=130;
                AutomationProperties.SetName(choice,name);
                choice.Checked+=(_,_)=>{selectedShifts.Add(type.Id);RefreshOverlap();};
                choice.Unchecked+=(_,_)=>{selectedShifts.Remove(type.Id);RefreshOverlap();};
                choices.Children.Add(choice);
            }
            panel.Children.Add(choices);
        }
        var priority=SimpleUi.Copy("조건이 맞지 않으면 다음 가능한 자리에 먼저 배정합니다.",12);
        priority.Margin=new(0,8,0,0);panel.Children.Add(priority);
        panel.Children.Add(overlapCard);RefreshOverlap();
        weekly.Checked+=(_,_)=>{cycle.Visibility=Visibility.Collapsed;RefreshOverlap();};
        alternating.Checked+=(_,_)=>{cycle.Visibility=Visibility.Visible;RefreshOverlap();};
        start.TextChanged+=(_,_)=>RefreshOverlap();
        var fixedPanel=new StackPanel();
        var fixedHeader=new DockPanel();fixedPanel.Children.Add(fixedHeader);
        var reset=SimpleUi.Button("ResetFixedWeekdays","초기화",()=>{if(FlowUi.Value(track) is { } id){fixes[id].Clear();ShowFixed();}});
        reset.SetResourceReference(StyleProperty,"GhostButton");reset.MinHeight=26;reset.Padding=new(8,0,8,0);
        DockPanel.SetDock(reset,Dock.Right);fixedHeader.Children.Add(reset);
        var fixedTitle=SimpleUi.Copy("요일 고정 담당",14,true);fixedTitle.VerticalAlignment=VerticalAlignment.Center;
        fixedHeader.Children.Add(fixedTitle);
        var scope=FlowUi.Id(SimpleUi.Copy("(이 근무표 기준으로 고정합니다)",12),"FixedWeekdayScope");
        scope.Foreground=SimpleUi.Tone("TextSecondary");scope.Margin=new(0,2,0,8);fixedPanel.Children.Add(scope);
        fixedPanel.Children.Add(track);
        fixedPanel.Children.Add(daysHost);
        void ShowFixed()
        {
            if(FlowUi.Value(track) is not { } id)return;
            if(!fixes.TryGetValue(id,out var days))fixes[id]=days=[];
            daysHost.Content=Choices("Fixed_"+id+"_",days,ValidateDraft);ValidateDraft();
        }
        track.SelectionChanged+=(_,_)=>ShowFixed();ShowFixed();
        fixedPanel.Children.Add(SimpleUi.Copy("고정 담당이 휴가이거나 근무할 수 없으면 순번에서 대신 배정합니다.",12));
        if(tracks.Length>0)panel.Children.Add(FlowUi.Id(new Border{Child=fixedPanel,Background=SimpleUi.Tone("SummarySurface"),
            CornerRadius=new(12),Padding=new(16),Margin=new(0,18,0,0)},"FixedWeekdayCard"));
        var footer=new StackPanel{Margin=new(0,18,0,0)};
        footer.Children.Add(FlowUi.Id(SimpleUi.Copy("공휴일도 달력상 요일 기준입니다.",12),"WeekdayCalendarBasis"));
        footer.Children.Add(error);
        var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Margin=new(0,16,0,0)};
        actions.Children.Add(SimpleUi.Button("CancelWorkerDays","취소",Close));
        apply=SimpleUi.Button("ApplyWorkerDays","적용",()=>
        {
            ValidateDraft();
            if(error.Text.Length>0)return;
            var editedTracks=tracks.Select(t=>t.Id).ToHashSet();
            bool Edited(RuleConfig rule)=>Own(rule)&&editedTracks.Contains(((FixedWeekdayParams)rule.Params).TrackId);
            var retained=fixedDays.Where(r=>!Edited(r)).ToList();
            foreach(var (id,days) in fixes.Where(pair=>pair.Value.Count>0))
            {
                var existingRules=previous.Where(r=>((FixedWeekdayParams)r.Params).TrackId==id).ToArray();
                var newDays=days.ToHashSet();
                foreach(var old in existingRules)
                {
                    var parameters=(FixedWeekdayParams)old.Params;
                    var unchanged=parameters.Days.Where(days.Contains).ToArray();
                    newDays.ExceptWith(unchanged);
                    if(unchanged.Length>0)retained.Add(old with {Params=parameters with {Days=unchanged}});
                }
                if(newDays.Count>0)
                {
                    string ruleId=$"fixed-{id}-{row.Worker.Id}";
                    while(retained.Any(r=>r.RuleId==ruleId))ruleId+="-days";
                    retained.Add(new(ruleId,RuleKind.FixedWeekday,true,Severity.Required,
                        new FixedWeekdayParams(row.Worker.Id,WeekdayText.Days.Where(newDays.Contains).ToArray(),id)));
                }
            }
            var current=Session.Current;
            var conflicts=FixedWeekdayRules.CapacityConflicts(current with {Rules=retained.Concat(relations).ToArray()});
            if(conflicts.FirstOrDefault(c=>c.Rules.Any(Edited)) is { } conflict)
            {
                error.Text=$"{conflict.Track.Name}의 {WeekdayText.Short(conflict.Day)}요일 고정 담당은 필요 인원 {conflict.Capacity}자리를 넘을 수 없습니다.";
                error.Visibility=Visibility.Visible;return;
            }
            dayChanges[row.Worker.Id]=chosen.Count==7?null:WeekdayText.Days.Where(chosen.Contains).ToArray();
            weekChanges[row.Worker.Id]=ReadWeek();
            if(availableTypes.Count>0)
                shiftChanges[row.Worker.Id]=selectedShifts.Count==availableTypes.Count?null:availableTypes.Where(type=>selectedShifts.Contains(type.Id))
                    .Select(type=>type.Id).ToArray();
            fixedDays.Clear();fixedDays.AddRange(retained);
            UpdateDayChip(row);Dirty();Close();
        },true);
        actions.Children.Add(apply);ValidateDraft();
        footer.Children.Add(actions);
        var structure=new DockPanel();DockPanel.SetDock(heading,Dock.Top);DockPanel.SetDock(footer,Dock.Bottom);
        heading.Margin=new(0,0,0,12);structure.Children.Add(heading);structure.Children.Add(footer);
        structure.Children.Add(FlowUi.Id(new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},"WeekdayEditorScroll"));
        var card=SimpleUi.Card(structure);
        double availableHeight=Math.Max(ActualHeight,(Window.GetWindow(this)?.ActualHeight??0)-100);
        card.Width=512;card.MaxHeight=Math.Clamp(availableHeight,320,710);
        card.Padding=new(24,16,24,16);card.Margin=new(8);card.SetResourceReference(EffectProperty,"PopupShadow");
        card.SetResourceReference(Border.CornerRadiusProperty,"ModalRadius");
        KeyboardNavigation.SetTabNavigation(card,KeyboardNavigationMode.Cycle);
        card.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){if(track.IsDropDownOpen)track.IsDropDownOpen=false;else Close();e.Handled=true;}};
        weekdayPopup.PlacementTarget=row.DaysChip;weekdayPopup.Child=card;weekdayPopup.IsOpen=true;
        available.Children[0].Focus();
    }

    private static UniformGrid Choices(string id,HashSet<DayOfWeek> days,Action changed)
    {
        var grid=new UniformGrid{Rows=1,Columns=7,Margin=new(0,8,0,10)};
        foreach(var day in WeekdayText.Days)
        {
            var choice=FlowUi.Id(new ToggleButton{Content=WeekdayText.Short(day),IsChecked=days.Contains(day)},id+day);
            choice.SetResourceReference(StyleProperty,"DayChoice");
            AutomationProperties.SetName(choice,WeekdayText.Short(day)+"요일");
            choice.Checked+=(_,_)=>{days.Add(day);changed();};
            choice.Unchecked+=(_,_)=>{days.Remove(day);changed();};
            grid.Children.Add(choice);
        }
        return grid;
    }
}
