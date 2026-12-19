using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using DutySetter.Domain.Calendar;
using DutySetter.Domain.Model;
using DutySetter.Domain.Rules;
using DutySetter.App.ViewModels;
using DutySetter.App.Views;
using DutySetter.Output;
using Microsoft.Win32;
namespace DutySetter.App.Simple;

public sealed class SimpleRosterPage : UserControl
{
    private readonly RosterViewModel vm;
    private readonly SettingsViewModel session;
    private readonly StackPanel body=new(),counts=new(),editor=new(),warnings=new(),recovery=new();
    private readonly DockPanel display=new();
    private readonly StackPanel continuity=new();
    private readonly Border settingsBanner;
    private readonly TextBlock settingsNotice=SimpleUi.Text("",13);
    private readonly Button regenerateWithSettings;
    private string? continuityKey;
    private readonly Expander warningSection=new(){Header="확인할 항목",Visibility=Visibility.Collapsed,Margin=new(0,6,0,0)};
    private readonly TextBlock month=SimpleUi.Text("",24,true),message=SimpleUi.Text("",14);
    private readonly ProgressBar progress=new(){IsIndeterminate=true,Height=4,Visibility=Visibility.Collapsed};
    private readonly List<Button> actions=[];
    private readonly Button confirm,cancel;
    private readonly Button listView,calendarView;
    private bool calendar=true,working,rendered;
    private DraftRoster? displayed;
    private readonly Dictionary<DateOnly,Action> refreshDates=new();
    private readonly Dictionary<DateOnly,FrameworkElement> dateElements=new();
    private readonly Dictionary<(string Id,string Text,string References),Button> warningButtons=new();
    private readonly Dictionary<string,(TextBlock Text,Border Track,Border Fill,int Count)> countRows=new();
    public Task Ready{get;}
    public bool IsBusy=>working;
    public Task LastOperation{get;private set;}=Task.CompletedTask;
    public Func<string?> SelectExcelPath{get;set;}
    public PrintOutputService Printing {get;}=new();
    public Func<OutputModel,Task> PrintAction{get;set;}
    public SimpleRosterPage(RosterViewModel vm,SettingsViewModel session)
    {
        PrintAction=model=>PrintPreviewPanel.OpenAsync(Window.GetWindow(this),model,Printing);Printing.PdfSaved+=path=>{vm.Inform("PDF를 저장했습니다.");if(Window.GetWindow(this) is MainWindow owner)owner.ShowToast("PDF를 저장했습니다.",path);};
        this.vm=vm;this.session=session;var root=new DockPanel();Content=root;DockPanel.SetDock(body,Dock.Top);root.Children.Add(body);
        body.Children.Add(FlowUi.Id(SimpleUi.Text("근무표",20,true),"RosterHeading"));
        month.Margin=new(8,6,16,0);
        var bar=new WrapPanel{Margin=new(0,0,0,4)};bar.Children.Add(Button("PreviousMonth","‹",()=>Move(-1)));bar.Children.Add(month);bar.Children.Add(Button("NextMonth","›",()=>Move(1)));
        listView=Button("ListView","목록",()=>{calendar=false;SelectView();Render();return Task.CompletedTask;});calendarView=Button("CalendarView","달력",()=>{calendar=true;SelectView();Render();return Task.CompletedTask;});bar.Children.Add(SimpleUi.Segments([listView,calendarView]));SelectView();
        bar.Children.Add(Button("GenerateRoster","다시 만들기",Generate));bar.Children.Add(Button("ExcelRoster","엑셀",Excel));bar.Children.Add(Button("PrintRoster","인쇄",Print));
        confirm=Button("ConfirmRoster","확정",async()=>{if(vm.Confirmed is null)await vm.ConfirmAsync();else await vm.UnconfirmAsync();});confirm.SetResourceReference(StyleProperty,"PrimaryButton");bar.Children.Add(confirm);body.Children.Add(bar);
        cancel=SimpleUi.Button("CancelGeneration","생성 취소",vm.Cancel);body.Children.Add(cancel);body.Children.Add(progress);body.Children.Add(message);body.Children.Add(continuity);body.Children.Add(recovery);
        var updateSettings=new WrapPanel();
        settingsNotice.VerticalAlignment=VerticalAlignment.Center;
        updateSettings.Children.Add(settingsNotice);
        regenerateWithSettings=Button("RegenerateWithCurrentSettings","새 설정으로 다시 만들기",Generate);
        updateSettings.Children.Add(regenerateWithSettings);
        settingsBanner=SimpleUi.Card(updateSettings);settingsBanner.Padding=new(10,2,4,2);settingsBanner.Margin=new(0,4,0,8);
        body.Children.Add(settingsBanner);
        var split=new Grid();split.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});split.ColumnDefinitions.Add(new(){Width=new(220)});
        warningSection.Content=new ScrollViewer{Content=warnings,MaxHeight=150,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};DockPanel.SetDock(warningSection,Dock.Bottom);root.Children.Add(warningSection);
        var sheet=SimpleUi.Card(display);sheet.Padding=new(0);sheet.Margin=new(0,0,16,0);split.Children.Add(sheet);
        var aside=new StackPanel();aside.Children.Add(counts);var legend=new WrapPanel{Margin=new(0,12,0,12)};legend.Children.Add(SimpleUi.Badge("주  주간","#FFF1D6","#7A4B00",11));legend.Children.Add(SimpleUi.Badge("저  저녁","#E9E3FB","#4B2FA0",11));legend.Children.Add(SimpleUi.Badge("야  야간","#DDE6F5","#1F3A6B",11));aside.Children.Add(legend);aside.Children.Add(SimpleUi.Text("칸을 누르면 다른 사람으로 바꿀 수 있습니다. 다시 만들기는 확인 후 수동 수정까지 전체 교체합니다.",13));aside.Children.Add(editor);var sidebar=new DockPanel();var countTitle=FlowUi.Id(SimpleUi.Text("이번 달 근무 횟수",16,true),"CountsTitle");DockPanel.SetDock(countTitle,Dock.Top);sidebar.Children.Add(countTitle);sidebar.Children.Add(FlowUi.Id(new ScrollViewer{Content=aside,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},"CountsScroll"));var asideCard=SimpleUi.CardAt(sidebar,1);asideCard.Margin=new(0);split.Children.Add(asideCard);root.Children.Add(split);

        SelectExcelPath=()=>{var dialog=new SaveFileDialog{FileName=vm.YearMonth+"-근무표.xlsx",Filter="Excel 파일|*.xlsx",DefaultExt=".xlsx",OverwritePrompt=true};return dialog.ShowDialog()==true?dialog.FileName:null;};
        vm.Changed+=Changed;session.Changed+=UpdateSettingsBanner;
        Unloaded+=(_,_)=>{vm.Changed-=Changed;session.Changed-=UpdateSettingsBanner;};
        Ready=vm.Recovery is null?Run(()=>vm.OpenMonthAsync(vm.YearMonth)):Task.CompletedTask;Changed();
    }
    private void SelectView(){foreach(var b in new[]{listView,calendarView}){bool selected=b==calendarView?calendar:!calendar;b.Background=SimpleUi.Brush(selected?"#2447B8":"#FFFFFF");b.Foreground=SimpleUi.Brush(selected?"#FFFFFF":"#4A5160");}}
    private Button Button(string id,string title,Func<Task> work)
    {var b=SimpleUi.Button(id,title,()=>{if(!working)LastOperation=Run(work);});actions.Add(b);return b;}
    private async Task Run(Func<Task> action)
    {
        working=true;Changed();try{await action();}catch(Exception ex) when(ex is IOException or ArgumentException or InvalidOperationException or UnauthorizedAccessException){vm.Inform("처리하지 못했습니다. "+ex.Message);}finally{working=false;Changed();}
    }
    private async Task Move(int offset)
    {
        var next=DayResolver.MonthStart(vm.YearMonth).AddMonths(offset);if(next.Year is <2000 or >2099)return;
        await vm.OpenMonthAsync(next.ToString("yyyy-MM",CultureInfo.InvariantCulture));editor.Children.Clear();
    }
    public async Task Generate()
    {
        if(session.Dirty&&!await session.SaveAsync()){vm.Inform(session.Message);return;}
        if(!await vm.RefreshForGenerationAsync())return;
        if(vm.NeedsStartBasisReview||!vm.History.Any())
        {
            var opening=vm.NeedsStartBasisReview?SimpleStartPolicy.Recommend(session.Current,vm.YearMonth,vm.Positions!,vm.ReviewQueueIds):vm.Positions!;
            var selected=vm.SelectInitialPositions is { } choose?await choose(opening):await InitialPositionsDialog.OpenAsync(Window.GetWindow(this),session.Current,opening,vm.NeedsStartBasisReview?vm.ReviewQueueIds:null);
            if(selected is null)return;
            bool changed=!selected.QueueNext.OrderBy(p=>p.Key,StringComparer.Ordinal).SequenceEqual(session.Positions.QueueNext.OrderBy(p=>p.Key,StringComparer.Ordinal));
            if(changed&&(!session.Change(session.Current,selected)||!await session.SaveAsync())){vm.Inform(session.Message);return;}
            if(!vm.AcceptPositions(selected))return;
        }
        if(!vm.PositionsConfirmed)
        {
            if(vm.History.Any(h=>h.YearMonth==DayResolver.MonthStart(vm.YearMonth).AddMonths(-1).ToString("yyyy-MM",CultureInfo.InvariantCulture)))
            {
                if(!vm.Confirm("지난달 결과를 바탕으로 다음 차례와 지난달 빠진 차례를 확인해 주세요.\n"+RecoverySummary()+"\n이 상태로 만들까요?"))return;
            }
            if(!vm.AcceptPositions(vm.Positions!))return;
        }
        await vm.GenerateAsync(vm.Draft is not null);
    }
    private async Task Excel()
    {
        if(vm.Draft is null){vm.Inform("먼저 이 달의 근무표를 만들어 주세요.");return;}
        if(SelectExcelPath() is not { } path)return;var model=OutputModel.Create(vm.Draft,vm.Confirmed is not null);await Task.Run(()=>XlsxRenderer.Save(model,path));vm.Inform("엑셀을 저장했습니다.");if(Window.GetWindow(this) is MainWindow owner)owner.ShowToast("엑셀을 저장했습니다.",path);
    }
    private Task Print()=>vm.Draft is null?Task.CompletedTask:PrintAction(OutputModel.Create(vm.Draft,vm.Confirmed is not null));
    private string RecoverySummary()=>string.Join("\n",session.Current.Tracks.Select(track=>{
        string Name(string id)=>session.Current.Workers.FirstOrDefault(w=>w.Id==id)?.Name??"미정";
        var next=vm.Positions?.QueueNext.GetValueOrDefault(track.Id);var debt=vm.Positions?.QueueDeferred.GetValueOrDefault(track.Id)??[];
        var caption=session.Current.ScheduleGrouping==ScheduleGrouping.AllTogether?DisplayNames.Shift(session.Current.ShiftTypes.FirstOrDefault(t=>t.Id==track.QueueShiftTypeId)):track.Name;
        return caption+": 다음 차례: "+(next is null?"저장한 위치":Name(next))+"부터"+(debt.Count==0?"":"\n지난달 빠진 차례 "+debt.Count+"건: "+string.Join(", ",debt.OrderBy(d=>d.FirstSkippedDate).ThenBy(d=>d.QueueIndexAtSkip).Select(d=>$"{Name(d.WorkerId)} ({d.FirstSkippedDate:yyyy-MM-dd})"))+(track.LeaveTurnPolicy==LeaveTurnPolicy.ReturnFirst?" — 먼저 배정합니다.":" — 설정 확인이 필요합니다."));
    }));
    private static string AppliedCard(ResolvedDay day,Settings settings)
    {
        string Caption(DayClass c)=>c switch {DayClass.Weekday=>"평일",DayClass.Saturday=>"토요일",_=>"휴일"};
        if(day.Exception?.Kind==DateExceptionKind.Off)return "휴일";
        if(day.Exception is {Kind:DateExceptionKind.Work} e){var classes=settings.Tracks.Where(t=>e.TrackIds.Contains(t.Id)).SelectMany(t=>t.DayClasses).ToArray();if(classes.Length>0){if(classes.Contains(day.ActualClass))return Caption(day.ActualClass);return string.Join(" · ",classes.Select(Caption).Distinct());}}
        return Caption(day.ActualClass);
    }
    private static bool SameCells(IEnumerable<RosterCell> before,IEnumerable<RosterCell> after)
    {
        // Save sorts the complete roster; order changes are not cell changes. Retain multiplicity
        // because several unfilled demand slots can have identical values.
        var counts=before.GroupBy(c=>c).ToDictionary(g=>g.Key,g=>g.Count());
        foreach(var cell in after){if(!counts.TryGetValue(cell,out int count)||count==0)return false;counts[cell]=count-1;}
        return counts.Values.All(count=>count==0);
    }
    private void UpdateContinuity()
    {
        var key=vm.YearMonth+"|"+(vm.Draft is null)+"|"+(vm.Confirmed is not null)+"|"+vm.TurnSourceMonth+"|"+vm.NeedsStartBasisReview+"|"+string.Join(",",vm.History.Select(h=>h.YearMonth).Order(StringComparer.Ordinal));if(key==continuityKey)return;continuityKey=key;continuity.Children.Clear();
        if(!vm.History.Any()){if(vm.Draft is not null)return;var first=FlowUi.Id(SimpleUi.Text("처음 만드는 근무표입니다. 시작 기준을 정합니다",13),"FirstRosterNotice");var card=SimpleUi.Card(first);card.Background=SimpleUi.Brush("#E8ECF6");card.Padding=new(12);card.Margin=new(0,0,0,8);continuity.Children.Add(card);return;}
        string? review=vm.NeedsStartBasisReview?"근무 조건이 바뀐 교대의 시작 차례를 만들기 전에 확인합니다.":null;
        var following=vm.History.Where(h=>string.CompareOrdinal(h.YearMonth,vm.YearMonth)>0).MinBy(h=>h.YearMonth,StringComparer.Ordinal);
        if(vm.Confirmed is null&&following is not null)
        {
            var nextMonth=DayResolver.MonthStart(following.YearMonth).ToString("yyyy년 M월",CultureInfo.InvariantCulture);
            var start=review??(vm.TurnSourceMonth is null?"저장된 시작 차례로 만들어요.":"앞선 확정본에서 이어갈 수 있는 차례를 사용하고, 나머지는 시작 차례를 확인합니다.");
            var notice=FlowUi.Id(SimpleUi.Text($"이미 확정된 {nextMonth}보다 앞선 달입니다. {start} 이후 확정본의 배정은 유지되며, 이 달을 확정하면 이월 기준을 다시 계산합니다.",13),"EarlierMonthNotice");
            var card=SimpleUi.Card(notice);card.Background=SimpleUi.Brush("#E8ECF6");card.Padding=new(12);card.Margin=new(0,0,0,8);continuity.Children.Add(card);
        }
        var previous=DayResolver.MonthStart(vm.YearMonth).AddMonths(-1);var previousKey=previous.ToString("yyyy-MM",CultureInfo.InvariantCulture);if(vm.History.Any(h=>h.YearMonth==previousKey))return;
        var last=vm.History.Where(h=>string.CompareOrdinal(h.YearMonth,vm.YearMonth)<0).OrderBy(h=>h.YearMonth,StringComparer.Ordinal).LastOrDefault();if(last is null)return;
        var panel=new DockPanel();var jump=Button("GoPreviousUnconfirmed",previous.Month+"월로 이동",()=>vm.OpenMonthAsync(previousKey));jump.MinHeight=32;jump.Padding=new(10,4,10,4);jump.Margin=new(12,0,0,0);DockPanel.SetDock(jump,Dock.Right);panel.Children.Add(jump);
        var gapStart=review??"순번은 저장된 시작 차례 기준으로 정합니다.";
        panel.Children.Add(FlowUi.Id(SimpleUi.Text($"{previous.Month}월이 아직 확정되지 않았습니다. {gapStart} 마지막 확정은 {DayResolver.MonthStart(last.YearMonth).Month}월입니다.",13),"PreviousMonthWarning"));
        var banner=SimpleUi.Card(panel);banner.Background=SimpleUi.Brush("#FFF1D6");banner.Padding=new(12);banner.Margin=new(0,0,0,8);continuity.Children.Add(banner);
    }
    private void Changed()
    {
        month.Text=DayResolver.MonthStart(vm.YearMonth).ToString("yyyy년 M월",CultureInfo.InvariantCulture);message.Text=vm.Confirmed is null?"미확정":"확정됨";
        if(!vm.History.Any()&&vm.Draft is not null)message.Text+=" · 첫 확정 전입니다. 시작 기준은 다시 만들기에서 확인할 수 있습니다.";
        if(vm.Confirmed is null&&vm.Draft?.Snapshot.Settings.Rules.Any(r=>r.Params is WorkRelationParams {Relation:RelationKind.Together,SharedSlot:false})==true)message.Text="이전 방식으로 만든 초안입니다. 다시 만들기를 누르면 같이 근무를 한 자리로 새로 배정합니다. 기존 수정은 확인 후 교체됩니다.";
        foreach(var b in actions)b.IsEnabled=!working&&!vm.Busy&&!vm.ReadOnly;
        confirm.Content=vm.Confirmed is null?"확정":"확정 해제";confirm.IsEnabled=!working&&!vm.Busy&&!vm.ReadOnly&&vm.Draft is not null;
        cancel.Visibility=vm.Generating?Visibility.Visible:Visibility.Collapsed;progress.Visibility=working||vm.Busy?Visibility.Visible:Visibility.Collapsed;
        UpdateContinuity();
        UpdateSettingsBanner();
        recovery.Children.Clear();
        if(vm.Recovery?.NeedsConfirmation==true&&!vm.PositionsConfirmed){recovery.Children.Add(SimpleUi.Text("이어갈 다음 차례 확인",16,true));recovery.Children.Add(FlowUi.Id(SimpleUi.Text(RecoverySummary(),13),"RecoverySummary"));}
        if(!rendered||!ReferenceEquals(displayed,vm.Draft))
        {
            var old=displayed;displayed=vm.Draft;rendered=true;
            DateOnly[]? changed=old is not null&&displayed is not null&&old.YearMonth==displayed.YearMonth&&ReferenceEquals(old.Snapshot.Settings,displayed.Snapshot.Settings)
                ?old.Cells.Select(c=>c.Date).Concat(displayed.Cells.Select(c=>c.Date)).Distinct().Where(date=>!SameCells(old.Cells.Where(c=>c.Date==date),displayed.Cells.Where(c=>c.Date==date))).ToArray():null;
            Render(changed);
        }
    }
    private void UpdateSettingsBanner()
    {
        var previous=vm.Draft?.Snapshot.Settings;
        var current=session.Current;
        if(vm.Confirmed is not null||previous is null||previous.SettingsVersion==current.SettingsVersion)
        {
            settingsBanner.Visibility=Visibility.Collapsed;
            return;
        }
        bool reordered=WorkerOrderChanged(previous,current);
        settingsNotice.Text=reordered?"명단 순서가 바뀌었습니다":"이 근무표를 만든 뒤 근무 설정이 바뀌었습니다.";
        regenerateWithSettings.Content=reordered?"새 순서로 다시 만들기":"새 설정으로 다시 만들기";
        settingsBanner.Visibility=Visibility.Visible;
    }

    private static bool WorkerOrderChanged(Settings before,Settings after)
    {
        static IEnumerable<string> WorkerIds(Settings settings)=>settings.Workers.Where(w=>!w.Archived).OrderBy(w=>w.DisplayOrder).Select(w=>w.Id);
        static bool Reordered(IEnumerable<string> before,IEnumerable<string> after)
        {
            var current=after.ToArray();
            var currentIds=current.ToHashSet();
            var retained=before.Where(currentIds.Contains).ToArray();
            // A person inserted before a retained member changes succession. An appended row leaves the prefix intact.
            return !retained.SequenceEqual(current.Take(retained.Length));
        }
        if(Reordered(WorkerIds(before),WorkerIds(after)))return true;

        // Repairing a saved queue can change the effective order with no change to the displayed list.
        var oldQueues=before.Tracks.Where(t=>t.Form==TrackForm.Queue).ToDictionary(t=>t.Id);
        return after.Tracks.Any(track=>track.Form==TrackForm.Queue&&oldQueues.TryGetValue(track.Id,out var old)&&Reordered(old.QueueWorkerIds,track.QueueWorkerIds));
    }
    private void Render(IReadOnlyList<DateOnly>? changedDates=null)
    {
        if(changedDates is null){display.Children.Clear();refreshDates.Clear();dateElements.Clear();warningButtons.Clear();}else foreach(var date in changedDates)if(refreshDates.TryGetValue(date,out var refresh))refresh();
        if(changedDates is null){counts.Children.Clear();countRows.Clear();}var warningItems=new List<UIElement>();editor.Children.Clear();warningSection.Visibility=Visibility.Collapsed;
        if(vm.Draft is not { } draft){warnings.Children.Clear();display.Children.Add(SimpleUi.Text("이 달의 근무표가 없습니다. 명단과 근무 설정을 저장한 뒤 ‘다시 만들기’를 눌러 주세요."));return;}
        var s=draft.Snapshot.Settings;string Name(string? id)=>s.Workers.FirstOrDefault(w=>w.Id==id)?.Name??"미배정";
        var days=DayResolver.ResolveMonth(vm.YearMonth,s);var first=DayResolver.MonthStart(vm.YearMonth);
        Button Cell(RosterCell c,IReadOnlyList<RosterCell> unit)
        {
            var combined=string.Join("·",unit.Select(member=>Name(member.WorkerId)));var shift=s.ShiftTypes.FirstOrDefault(t=>t.Id==c.ShiftTypeId);var b=SimpleUi.Button($"{c.Date:yyyy-MM-dd}_{c.WorkerId??"미배정"}_{c.ShiftTypeId}",calendar?$"{shift?.ShortLabel} {Name(c.WorkerId)}":Name(c.WorkerId),()=>Edit(c));
            System.Windows.Automation.AutomationProperties.SetName(b,combined);b.Tag=c;b.FontSize=13;b.MinHeight=18;b.Padding=new(2,0,2,0);b.Margin=new(0);b.BorderThickness=new(0);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.Background=SimpleUi.Brush(c.State==CellState.Unfilled?"#FFF0E0":"#00FFFFFF");
            var line=new DockPanel();if(calendar){var label=shift?.ShortLabel??"?";var badge=SimpleUi.Badge(label,label=="저"?"#E9E3FB":label=="야"?"#DDE6F5":"#FFF1D6",label=="저"?"#4B2FA0":label=="야"?"#1F3A6B":"#7A4B00",11);badge.Width=18;badge.Height=18;badge.Padding=new(0);badge.CornerRadius=new(4);((TextBlock)badge.Child).HorizontalAlignment=HorizontalAlignment.Center;badge.Margin=new(0,0,6,0);DockPanel.SetDock(badge,Dock.Left);line.Children.Add(badge);}line.Children.Add(new TextBlock{Text=combined,FontSize=unit.Count>1?11:13,VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap,TextTrimming=TextTrimming.None});b.Content=line;return b;
        }
        void RefreshHost(StackPanel host,IEnumerable<RosterCell> cells)
        {
            var available=host.Children.OfType<Button>().GroupBy(b=>(RosterCell)b.Tag).ToDictionary(g=>g.Key,g=>new Queue<Button>(g));
            var desired=SharedSeats.Group(cells.OrderBy(c=>s.ShiftTypes.Select((t,i)=>(t.Id,i)).FirstOrDefault(t=>t.Id==c.ShiftTypeId).i),s).Select(unit=>{var c=unit[0];var name=string.Join("·",unit.Select(member=>Name(member.WorkerId)));if(available.TryGetValue(c,out var queue)&&queue.Count>0){var old=queue.Dequeue();if(System.Windows.Automation.AutomationProperties.GetName(old)==name)return old;}return Cell(c,unit);}).ToArray();
            for(int i=host.Children.Count-1;i>=0;i--)if(!desired.Contains(host.Children[i]))host.Children.RemoveAt(i);
            for(int i=0;i<desired.Length;i++){if(i<host.Children.Count&&ReferenceEquals(host.Children[i],desired[i]))continue;if(host.Children.Contains(desired[i]))host.Children.Remove(desired[i]);host.Children.Insert(i,desired[i]);}
        }
        string Label(ShiftType type)=>SimpleSettingsMapper.IsSimple(type.Id)?type.Name[(type.Name.IndexOf(' ')+1)..]:type.Name;
        var types=s.ShiftTypes.Where(t=>!t.Archived).GroupBy(Label).Select(g=>g.First()).ToArray();
        if(changedDates is null&&calendar)
        {
            var week=new UniformGrid{Columns=7,Background=SimpleUi.Brush("#F8F9FB")};foreach(var d in new[]{"일","월","화","수","목","금","토"}){var t=SimpleUi.Text(d,13);t.TextAlignment=TextAlignment.Center;t.Margin=new(0,10,0,10);t.Foreground=SimpleUi.Brush(d=="일"?"#B42318":d=="토"?"#1F4AA8":"#5B6270");week.Children.Add(t);}DockPanel.SetDock(week,Dock.Top);display.Children.Add(week);
            var grid=FlowUi.Id(new UniformGrid{Columns=7},"SimpleCalendar");for(int i=0;i<(int)first.DayOfWeek;i++)grid.Children.Add(new Border());
            foreach(var day in days)
            {
                var panel=new StackPanel();var dateText=SimpleUi.Text(day.Date.Day.ToString(CultureInfo.InvariantCulture),13,true);var card=AppliedCard(day,s);dateText.Foreground=SimpleUi.Brush(card=="휴일"?"#B42318":card=="토요일"?"#1F4AA8":"#1B1F27");dateText.Margin=new(0,0,0,2);panel.Children.Add(dateText);
                var host=new StackPanel();panel.Children.Add(host);
                refreshDates[day.Date]=()=>RefreshHost(host,vm.Draft!.Cells.Where(c=>c.Date==day.Date&&c.State is CellState.Shift or CellState.Unfilled));refreshDates[day.Date]();
                if(!day.Working)panel.Children.Add(SimpleUi.Text("휴일",12));
                var border=new Border{Child=panel,Padding=new(4),BorderBrush=SimpleUi.Brush("#EEF0F3"),BorderThickness=new(.5),Background=SimpleUi.Brush(card=="휴일"?"#FFF7F7":card=="토요일"?"#F6F9FF":"#FFFFFF")};border.Focusable=true;dateElements[day.Date]=FlowUi.Id(border,"RosterDate_"+day.Date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));grid.Children.Add(border);
            }int weeks=((int)first.DayOfWeek+days.Count+6)/7;int slots=SharedSeats.Group(draft.Cells.Where(c=>c.State is CellState.Shift or CellState.Unfilled),s).GroupBy(unit=>unit[0].Date).Select(g=>g.Count()).DefaultIfEmpty(0).Max();grid.MinHeight=weeks*(28+18*slots);display.Children.Add(FlowUi.Id(new ScrollViewer{Content=grid,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},"CalendarScroll"));
        }
        else if(changedDates is null)
        {
            var table=FlowUi.Id(new StackPanel(),"SimpleRosterList");
            Grid Row(){var r=new Grid();r.ColumnDefinitions.Add(new(){Width=new(110)});r.ColumnDefinitions.Add(new(){Width=new(65)});foreach(var _ in types)r.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});return r;}
            var header=Row();foreach(var (t,i) in new[]{"날짜","구분"}.Concat(types.Select(Label)).Select((t,i)=>(t,i))){var text=SimpleUi.Text(t,13,true);Grid.SetColumn(text,i);header.Children.Add(text);}table.Children.Add(header);
            foreach(var day in days){var row=FlowUi.Id(Row(),"RosterRow_"+day.Date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));dateElements[day.Date]=row;row.Focusable=true;var card=AppliedCard(day,s);row.Background=SimpleUi.Brush(card=="휴일"?"#FFF7F7":card=="토요일"?"#F6F9FF":"#FFFFFF");row.Children.Add(SimpleUi.Text(day.Date.ToString("MM.dd (ddd)"),13));var tag=FlowUi.Id(SimpleUi.Text(AppliedCard(day,s),12),"DayCard_"+day.Date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));Grid.SetColumn(tag,1);row.Children.Add(tag);var hosts=new List<(ShiftType Type,StackPanel Host)>();foreach(var (type,index) in types.Select((t,i)=>(t,i))){var stack=new StackPanel();hosts.Add((type,stack));Grid.SetColumn(stack,index+2);row.Children.Add(stack);}refreshDates[day.Date]=()=>{foreach(var pair in hosts){RefreshHost(pair.Host,vm.Draft!.Cells.Where(c=>c.Date==day.Date&&s.ShiftTypes.FirstOrDefault(t=>t.Id==c.ShiftTypeId) is { } shift&&Label(shift)==Label(pair.Type)&&c.State is CellState.Shift or CellState.Unfilled));}};refreshDates[day.Date]();table.Children.Add(row);}display.Children.Add(new ScrollViewer{Content=table,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        }
        var totals=draft.Cells.Where(c=>c.State==CellState.Shift&&c.WorkerId is not null).GroupBy(c=>c.WorkerId!).ToDictionary(g=>g.Key,g=>g.Count());int maximum=Math.Max(1,totals.Values.DefaultIfEmpty(0).Max());
        foreach(var person in s.Workers.Where(w=>!w.Archived).OrderBy(w=>w.DisplayOrder))
        {
            int count=totals.GetValueOrDefault(person.Id);
            if(countRows.TryGetValue(person.Id,out var existing))
            {
                if(existing.Count!=count)existing.Text.Text=$"{person.Name}   {count}회";
                existing.Fill.Width=existing.Track.ActualWidth*count/maximum;countRows[person.Id]=(existing.Text,existing.Track,existing.Fill,count);continue;
            }
            var row=new Grid{Margin=new(0,8,0,8)};row.ColumnDefinitions.Add(new(){Width=new(110)});row.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});
            var text=FlowUi.Id(SimpleUi.Text($"{person.Name}   {count}회",13),"Count_"+person.Id);text.Margin=new(0);row.Children.Add(text);
            var track=new Border{Height=8,Background=SimpleUi.Brush("#EEF0F3"),CornerRadius=new(4),VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,8,0)};var fill=new Border{Background=SimpleUi.Brush("#2447B8"),CornerRadius=new(4),HorizontalAlignment=HorizontalAlignment.Left};track.Child=fill;
            var id=person.Id;track.SizeChanged+=(_,_)=>{if(countRows.TryGetValue(id,out var current)){int max=Math.Max(1,countRows.Values.Max(v=>v.Count));current.Fill.Width=current.Track.ActualWidth*current.Count/max;}};
            Grid.SetColumn(track,1);row.Children.Add(track);countRows[id]=(text,track,fill,count);counts.Children.Add(row);
        }
        var shortages=RosterGuidance.Missing(draft);
        var notices=new List<(RuleKind Kind,Button Row)>();
        Button Notice(RuleKind kind,string id,string text,string references,Action? action)
        {
            var key=(id,text,references);
            if(warningButtons.TryGetValue(key,out var cached)){if(cached.Parent is Panel parent&&parent!=warnings)parent.Children.Remove(cached);return cached;}
            var button=SimpleUi.Button(id,text,()=>action?.Invoke());button.SetResourceReference(StyleProperty,"NoticeRow");button.Padding=new(6,4,6,4);button.MinHeight=28;button.Margin=new(0);button.HorizontalContentAlignment=HorizontalAlignment.Left;button.Cursor=action is null?System.Windows.Input.Cursors.Arrow:System.Windows.Input.Cursors.Hand;
            var tip=new ToolTip{Content=SimpleUi.Text(text,13),MaxWidth=520};tip.SetResourceReference(StyleProperty,"HelpBubble");button.ToolTip=tip;warningButtons[key]=button;return button;
        }
        void Jump(DateOnly date,RosterCell? cell)
        {
            if(dateElements.TryGetValue(date,out var element)){element.BringIntoView();element.Focus();}
            if(cell is not null)Edit(cell);
        }
        foreach(var shortage in shortages)
        {
            var target=shortage;var id="Violation_DAILY_STAFFING_"+target.Date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
            if(notices.Any(n=>System.Windows.Automation.AutomationProperties.GetAutomationId(n.Row)==id))id+="_"+target.ShiftId;
            notices.Add((RuleKind.DailyStaffing,Notice(RuleKind.DailyStaffing,id,target.Message,target.ShiftId,()=>Jump(target.Date,vm.Draft?.Cells.FirstOrDefault(c=>c.Date==target.Date&&c.ShiftTypeId==target.ShiftId&&c.State==CellState.Unfilled)))));
        }
        var violations=(vm.Evaluation?.Violations??[]).Where(v=>!(shortages.Count>0&&v.Kind==RuleKind.DailyStaffing&&v.Cells.Any(c=>c.WorkerId is null))).ToArray();
        var focused=vm.LastEditedCell;
        var ordered=violations.OrderByDescending(v=>focused is not null&&v.Dates.Contains(focused.Date)&&(focused.WorkerId is null||v.WorkerIds.Contains(focused.WorkerId))).ThenByDescending(v=>v.Severity==Severity.Required).ThenBy(v=>v.RuleId,StringComparer.Ordinal).ToArray();
        foreach(var v in ordered)
        {
            var reference=v.Cells.FirstOrDefault(c=>dateElements.ContainsKey(c.Date));
            var date=v.Kind==RuleKind.Fairness?null:reference?.Date??v.Dates.Where(dateElements.ContainsKey).Select(d=>(DateOnly?)d).FirstOrDefault();
            var id="Violation_"+v.RuleId+"_"+(date??v.Dates.FirstOrDefault()).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
            if(notices.Any(n=>System.Windows.Automation.AutomationProperties.GetAutomationId(n.Row)==id))id+="_"+notices.Count;
            notices.Add((v.Kind,Notice(v.Kind,id,RosterNoticeFormatter.Message(draft,v),string.Join("|",v.Cells),date is null?null:()=>Jump(date.Value,reference is null?null:vm.Draft?.Cells.FirstOrDefault(c=>c.Date==reference.Date&&c.WorkerId==reference.WorkerId&&c.ShiftTypeId==reference.ShiftTypeId)))));
        }
        void AddGroups(IEnumerable<(RuleKind Kind,Button Row)> rows,Action<UIElement> add)
        {
            foreach(var group in rows.GroupBy(n=>RosterNoticeFormatter.GroupKey(n.Kind)))
            {
                var heading=FlowUi.Id(SimpleUi.Text(RosterNoticeFormatter.GroupName(group.First().Kind),12,true),"NoticeGroup_"+group.Key);heading.Margin=new(6,8,0,2);heading.Foreground=SimpleUi.Brush("#5B6270");add(heading);foreach(var notice in group)add(notice.Row);
            }
        }
        AddGroups(notices.Take(10),warningItems.Add);
        if(notices.Count>10){var more=new Expander{Header=$"나머지 {notices.Count-10}개 보기",FontSize=12,Margin=new(6,4,0,0)};more.Expanded+=(_,_)=>{if(more.Content is not null)return;var list=new StackPanel();AddGroups(notices.Skip(10),item=>{if(item is FrameworkElement {Parent:Panel parent})parent.Children.Remove(item);list.Children.Add(item);});more.Content=list;};warningItems.Add(more);}
        if(RosterGuidance.Hint(draft,shortages) is { } hint)warningItems.Add(FlowUi.Id(SimpleUi.Text(hint,13),"GenerationHint"));
        if(vm.RecalculationRequired)warningItems.Add(Button("RetryRecalculation","저장 복구 재시도",()=>vm.RetryRecalculationAsync()));
        for(int i=warnings.Children.Count-1;i>=0;i--)if(!warningItems.Contains(warnings.Children[i]))warnings.Children.RemoveAt(i);
        for(int i=0;i<warningItems.Count;i++)
        {
            var item=warningItems[i];if(i<warnings.Children.Count&&ReferenceEquals(warnings.Children[i],item))continue;
            if(item is FrameworkElement {Parent:Panel parent})parent.Children.Remove(item);
            warnings.Children.Insert(i,item);
        }
        warningSection.Visibility=warnings.Children.Count>0?Visibility.Visible:Visibility.Collapsed;warningSection.Header=$"확인할 항목 {notices.Count}개";if(vm.LastEditedCell is not null)warningSection.IsExpanded=true;
    }
    private void Edit(RosterCell before)
    {
        if(working||vm.Busy)return;editor.Children.Clear();editor.Children.Add(SimpleUi.Text($"{before.Date:M월 d일} 담당자 변경",16,true));
        if(vm.Confirmed is not null){editor.Children.Add(SimpleUi.Text("확정 해제 후 변경할 수 있습니다."));return;}
        var people=vm.Draft!.Snapshot.Settings.Workers.Where(w=>!w.Archived).OrderBy(w=>w.DisplayOrder);
        var person=FlowUi.Choice("EditWorker",people.Select(w=>(w.Id,w.Name)),before.WorkerId);person.MinWidth=170;editor.Children.Add(person);
        editor.Children.Add(Button("ApplyCell","변경 저장",()=>vm.EditAsync(before,before with {WorkerId=FlowUi.Value(person),State=CellState.Shift,Origin=CellOrigin.Manual})));
        editor.Children.Add(Button("RemoveCell","빈칸으로",()=>vm.EditAsync(before,before with {WorkerId=null,State=CellState.Unfilled,Origin=CellOrigin.Manual})));
    }
}








