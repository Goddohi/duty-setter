using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Automation;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Threading;
using DutySetter.Domain.Calendar;
using DutySetter.Domain.Model;
using DutySetter.Domain.Rules;
using DutySetter.App.ViewModels;
using DutySetter.App.Views;
using DutySetter.Output;
using DutySetter.Engine;
using Microsoft.Win32;
namespace DutySetter.App.Simple;

public sealed partial class SimpleRosterPage : UserControl
{
    private readonly RosterViewModel vm;
    private readonly SettingsViewModel session;
    private readonly StackPanel body=new(),counts=new(),editor=new(),warnings=new(),recovery=new();
    private readonly Popup editorPopup=FlowUi.Id(new Popup{Placement=PlacementMode.Custom,AllowsTransparency=true,StaysOpen=true},"CellEditorPopup");
    private readonly DockPanel display=new();
    private readonly StackPanel preflight=new(){Visibility=Visibility.Collapsed};
    private readonly TextBlock lockedSeatSummary=FlowUi.Id(SimpleUi.Copy("",13,true),"LockedSeatSummary");
    private readonly Border lockedSeatBanner;
    private string? preflightMonth;
    private readonly StackPanel continuity=new(),toolbarActions=new(){Orientation=Orientation.Horizontal};
    private readonly StackPanel emptyContent=new(){HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
    private readonly Border settingsBanner,sheet,asideCard,emptyState,viewOptions;
    private readonly Grid split=new(),toolbar=new(){Margin=new(0,8,0,8)};
    private bool compactLayout;
    private readonly ColumnDefinition statsColumn=new();
    private readonly Button retry,needsWorkers,needsShifts,undoDelete;
    private readonly TextBlock emptyHint,firstRosterNotice;
    private readonly Action<string>? navigate;
    private Button? printButton;
    private sealed record CellEdit(DraftRoster Draft,RosterCell Cell,int Occurrence)
    {
        public Button? Seat { get; set; }
    }
    private CellEdit? activeEdit;
    private IReadOnlyDictionary<string,string> currentNames=new Dictionary<string,string>();
    private Settings? namedSettings;
    private readonly Border pending=SimpleUi.Status("미확정","Clock","PendingBackground","PendingText");
    private readonly Border completed=SimpleUi.Status("확정","Completed","SuccessBackground","SuccessText");
    private readonly TextBlock settingsNotice=FlowUi.Id(SimpleUi.Copy("",14,true),"RosterSettingsNotice"),settingsDetail=SimpleUi.Copy("",13);
    private readonly TextBlock peopleCount=SimpleUi.Copy("",12),emptyTitle=SimpleUi.Copy("",20,true);
    private readonly TextBlock asideHint=SimpleUi.Copy("",13);
    private readonly WrapPanel legend=new();
    private readonly Button regenerateWithSettings,generate;
    private string? continuityKey,recoveryKey;
    private MonthlyQueueBasis? recoveryBasis;
    private IReadOnlyList<RosterCell> recoveryBasisLocks=[];
    private Settings? recoveryBasisSettings;
    private string? recoveryBasisMonth;
    private readonly Expander warningSection=new(){Header="확인할 항목",Visibility=Visibility.Collapsed,Margin=new(0,8,0,0)};
    private readonly TextBlock month=SimpleUi.Copy("",19,true),message=FlowUi.Id(SimpleUi.Copy("",13),"RosterLoadMessage");
    private readonly ProgressBar progress=new(){IsIndeterminate=true,Height=4,Visibility=Visibility.Collapsed};
    private readonly List<Button> actions=[];
    private readonly Button confirm,cancel,listView,calendarView;
    private bool calendar=true,working,rendered,movingMonth;
    private DraftRoster? displayed;
    private readonly Dictionary<DateOnly,Action> refreshDates=new();
    private readonly Dictionary<DateOnly,double> calendarHeights=new();
    private Action? resizeCalendar;
    private readonly Dictionary<DateOnly,FrameworkElement> dateElements=new();
    private readonly Dictionary<DateOnly,Action> refreshDateShade=new();
    private DateOnly? selectedDate;
    private Button? selectedSlot;

    private void SelectCalendarDate(DateOnly date,Button? slot=null)
    {
        if(activeEdit is { } edit&&(edit.Cell.Date!=date||!ReferenceEquals(selectedSlot,slot)))ClearEditor();
        var previous=selectedDate;selectedDate=date;
        if(selectedSlot is not null)UiChrome.SetSelected(selectedSlot,false);
        selectedSlot=slot;
        if(calendar&&slot is not null)UiChrome.SetSelected(slot,true);
        if(previous is { } old&&old!=date&&refreshDateShade.TryGetValue(old,out var refresh))refresh();
        if(refreshDateShade.TryGetValue(date,out var select))select();
    }
    private sealed record CountRow(Grid View,TextBlock Total,Border Track,Border Fill,TextBlock Split,Grid? TypeMeter)
    {
        public int Count {get;set;}
        public int[] TypeCounts {get;set;}=[];
    }
    private readonly Dictionary<string,CountRow> countRows=new();
    private (Worker Person,string Note)[] countPeople=[];
    private int countMaximum=1;
    public Task Ready{get;}
    public bool IsBusy=>working;
    public Task LastOperation{get;private set;}=Task.CompletedTask;
    public Func<string?> SelectExcelPath{get;set;}
    public PrintOutputService Printing {get;}=new();
    public Func<OutputModel,Task> PrintAction{get;set;}

    public SimpleRosterPage(RosterViewModel vm,SettingsViewModel session,Action<string>? navigate=null)
    {
        PrintAction=model=>PrintPreviewPanel.OpenAsync(Window.GetWindow(this),model,Printing);
        Printing.PdfSaved+=path=>{vm.Inform("PDF를 저장했습니다.");if(Window.GetWindow(this) is MainWindow owner)owner.ShowToast("PDF를 저장했습니다.",path);};
        this.vm=vm;
        this.session=session;
        this.navigate=navigate;
        var root=new DockPanel();
        Content=root;
        DockPanel.SetDock(body,Dock.Top);
        root.Children.Add(body);

        var heading=new StackPanel{Orientation=Orientation.Horizontal};
        heading.Children.Add(FlowUi.Id(SimpleUi.Copy("근무표",26,true),"RosterHeading"));
        foreach(var badge in new[]{pending,completed}){badge.Margin=new(12,0,0,0);heading.Children.Add(badge);}
        body.Children.Add(heading);

        toolbar.RowDefinitions.Add(new(){Height=GridLength.Auto});
        toolbar.RowDefinitions.Add(new(){Height=GridLength.Auto});
        toolbar.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        toolbar.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});
        toolbar.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        var left=new StackPanel{Orientation=Orientation.Horizontal};
        toolbar.Children.Add(left);
        left.Children.Add(ToolButton("PreviousMonth","이전 달","ChevronLeft",()=>Move(-1),true));
        month.MinWidth=128;month.TextAlignment=TextAlignment.Center;month.VerticalAlignment=VerticalAlignment.Center;month.Margin=new(8,0,8,0);
        left.Children.Add(month);
        left.Children.Add(ToolButton("NextMonth","다음 달","ChevronRight",()=>Move(1),true));
        var viewDivider=SimpleUi.Divider();left.Children.Add(viewDivider);
        listView=ToolButton("ListView","목록","List",()=>{calendar=false;SelectView();Render();return Task.CompletedTask;});
        calendarView=ToolButton("CalendarView","달력","Calendar",()=>{calendar=true;SelectView();Render();return Task.CompletedTask;});
        listView.MinWidth=80;calendarView.MinWidth=80;
        viewOptions=SimpleUi.Segments([listView,calendarView]);left.Children.Add(viewOptions);SelectView();

        Grid.SetColumn(toolbarActions,2);toolbarActions.HorizontalAlignment=HorizontalAlignment.Right;toolbar.Children.Add(toolbarActions);
        generate=ToolButton("GenerateRoster","다시 만들기","Refresh",Generate);
        toolbarActions.Children.Add(generate);
        toolbarActions.Children.Add(ToolButton("ExcelRoster","엑셀","Download",Excel));
        printButton=ToolButton("PrintRoster","인쇄","Print",Print);toolbarActions.Children.Add(printButton);
        toolbarActions.Children.Add(SimpleUi.Divider());
        confirm=ToolButton("ConfirmRoster","확정","Check",async()=>{if(vm.Confirmed is null)await vm.ConfirmAsync();else await vm.UnconfirmAsync();});
        confirm.Margin=new(0);toolbarActions.Children.Add(confirm);
        var delete=ToolButton("DeleteRoster","이 달 근무표 지우기","Delete",DeleteRoster,true);
        delete.SetResourceReference(StyleProperty,"DeleteButton");
        delete.Width=36;delete.Margin=new(8,0,0,0);toolbarActions.Children.Add(delete);
        toolbar.SizeChanged+=(_,e)=>PlaceToolbar(compactLayout||e.NewSize.Width<850);
        body.Children.Add(toolbar);
        cancel=SimpleUi.Button("CancelGeneration","생성 취소",vm.Cancel);body.Children.Add(cancel);body.Children.Add(progress);
        message.Foreground=SimpleUi.Tone("WarningText");message.Margin=new(0,0,0,8);
        var loadNotice=new DockPanel();
        retry=ToolButton("RetryRecalculation","저장 복구 재시도","Refresh",()=>vm.RetryRecalculationAsync());
        DockPanel.SetDock(retry,Dock.Right);loadNotice.Children.Add(retry);
        loadNotice.Children.Add(message);body.Children.Add(loadNotice);body.Children.Add(continuity);

        regenerateWithSettings=ToolButton("RegenerateWithCurrentSettings","새 설정으로 다시 만들기","Refresh",Generate);
        regenerateWithSettings.Foreground=SimpleUi.Tone("InfoText");regenerateWithSettings.BorderBrush=SimpleUi.Tone("InfoBorder");regenerateWithSettings.Margin=new(16,0,0,0);
        settingsBanner=FlowUi.Id(NoticeCard(settingsNotice,settingsDetail,regenerateWithSettings),"RosterSettingsBanner");
        body.Children.Add(settingsBanner);body.Children.Add(recovery);
        lockedSeatBanner=SimpleUi.Card(lockedSeatSummary);
        lockedSeatBanner.Background=SimpleUi.Tone("SummarySurface");lockedSeatBanner.Padding=new(12,6,12,6);
        lockedSeatBanner.Margin=new(0,0,0,8);body.Children.Add(lockedSeatBanner);body.Children.Add(preflight);

        split.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});
        statsColumn.Width=new((double)FindResource("StatisticsWidth"));split.ColumnDefinitions.Add(statsColumn);
        split.RowDefinitions.Add(new(){Height=new(1,GridUnitType.Star)});
        split.RowDefinitions.Add(new(){Height=GridLength.Auto});
        warningSection.Content=new ScrollViewer{Content=warnings,MaxHeight=92,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
        AutomationProperties.SetAutomationId(warningSection,"RosterWarnings");
        warningSection.SetResourceReference(StyleProperty,"WarningExpander");
        DockPanel.SetDock(warningSection,Dock.Bottom);root.Children.Add(warningSection);

        sheet=SimpleUi.Card(display);sheet.Padding=new(0);sheet.Margin=new(0,0,16,0);sheet.ClipToBounds=true;split.Children.Add(sheet);
        var sidebar=new DockPanel();
        var countHeader=new DockPanel{Margin=new(0,0,0,12)};
        peopleCount.Foreground=SimpleUi.Tone("TextSecondary");peopleCount.VerticalAlignment=VerticalAlignment.Center;
        DockPanel.SetDock(peopleCount,Dock.Right);countHeader.Children.Add(peopleCount);
        countHeader.Children.Add(FlowUi.Id(SimpleUi.Copy("이번 달 근무 횟수",16,true),"CountsTitle"));
        DockPanel.SetDock(countHeader,Dock.Top);sidebar.Children.Add(countHeader);
        var editorCard=SimpleUi.Card(editor);
        editorCard.Width=272;editorCard.Padding=new(16);editorCard.Margin=new(8);
        editorCard.SetResourceReference(EffectProperty,"PopupShadow");
        editorPopup.Child=editorCard;editorPopup.CustomPopupPlacementCallback=PlaceEditor;
        TonalMotion.SetPopupDuration(editorPopup,170);
        KeyboardNavigation.SetTabNavigation(editor,KeyboardNavigationMode.Cycle);
        editor.KeyDown+=(_,e)=>{if(e.Key==Key.Escape){CancelEdit();e.Handled=true;}};
        var statsFooter=new StackPanel{Margin=new(0,8,0,0)};
        countDetailsLink=SimpleUi.Button("OpenCountDetails","근무 횟수 자세히 보기",OpenCountDetails);
        countDetailsLink.SetResourceReference(StyleProperty,"GhostButton");
        countDetailsLink.HorizontalAlignment=HorizontalAlignment.Right;
        statsFooter.Children.Add(countDetailsLink);
        statsFooter.Children.Add(new Border{Child=legend,Background=SimpleUi.Tone("SummarySurface"),CornerRadius=new(8),Padding=new(9,6,4,2)});
        var tip=new DockPanel{Margin=new(0,10,0,0)};
        var tipIcon=SimpleUi.Icon("Info",14);tipIcon.Margin=new(0,2,6,0);tipIcon.Foreground=SimpleUi.Tone("TextSecondary");tipIcon.VerticalAlignment=VerticalAlignment.Top;
        DockPanel.SetDock(tipIcon,Dock.Left);tip.Children.Add(tipIcon);
        asideHint.Foreground=SimpleUi.Tone("TextSecondary");tip.Children.Add(asideHint);statsFooter.Children.Add(tip);
        DockPanel.SetDock(statsFooter,Dock.Bottom);sidebar.Children.Add(statsFooter);
        sidebar.Children.Add(FlowUi.Id(new ScrollViewer{Content=counts,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},"CountsScroll"));
        asideCard=SimpleUi.CardAt(sidebar,1);asideCard.Margin=new(0);asideCard.Padding=new(20);split.Children.Add(asideCard);
        Grid.SetColumnSpan(countDetailsCard,2);split.Children.Add(countDetailsCard);

        var emptyIcon=SimpleUi.Icon("Calendar",36);emptyIcon.Foreground=SimpleUi.Tone("NavigationSelectedText");
        var mark=new Grid();mark.Children.Add(emptyIcon);
        var add=SimpleUi.Icon("Add",12);add.Foreground=SimpleUi.Tone("OnAccent");
        mark.Children.Add(new Border{Child=add,Background=SimpleUi.Tone("Accent"),Width=21,Height=21,CornerRadius=new(11),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom,Margin=new(0,0,9,9)});
        emptyContent.Margin=new(0,0,0,40);
        emptyContent.Children.Add(new Border{Child=mark,Width=80,Height=80,CornerRadius=new(16),Background=SimpleUi.Tone("SelectionBackground"),Margin=new(0,0,0,24)});
        emptyTitle.TextAlignment=TextAlignment.Center;emptyContent.Children.Add(emptyTitle);
        emptyHint=SimpleUi.Copy("저장한 명단과 근무 설정으로 첫 배정을 시작하세요.");
        emptyHint.Margin=new(0,8,0,24);emptyHint.Foreground=SimpleUi.Tone("TextSecondary");emptyContent.Children.Add(emptyHint);
        firstRosterNotice=FlowUi.Id(SimpleUi.Copy("첫 근무표는 교대별 시작 차례를 확인한 뒤 만듭니다.",13),"FirstRosterNotice");
        firstRosterNotice.Foreground=SimpleUi.Tone("TextSecondary");firstRosterNotice.TextAlignment=TextAlignment.Center;
        firstRosterNotice.Margin=new(0,-12,0,20);emptyContent.Children.Add(firstRosterNotice);
        needsWorkers=SimpleUi.Decorate(SimpleUi.Button("RosterNeedsWorkers","명단으로 이동",()=>navigate?.Invoke("Workers")),"People");
        needsShifts=SimpleUi.Decorate(SimpleUi.Button("RosterNeedsShifts","근무 설정으로 이동",()=>navigate?.Invoke("Shifts")),"Settings");
        undoDelete=Button("UndoDeleteRoster","지우기 되돌리기",()=>vm.UndoDeletionAsync());
        undoDelete.HorizontalAlignment=HorizontalAlignment.Center;undoDelete.Margin=new(0,0,0,12);
        emptyContent.Children.Add(undoDelete);
        emptyContent.Children.Add(needsWorkers);emptyContent.Children.Add(needsShifts);
        emptyState=SimpleUi.Card(emptyContent);emptyState.Margin=new(0);Grid.SetColumnSpan(emptyState,2);split.Children.Add(emptyState);
        DockPanel.SetDock(editorPopup,Dock.Top);root.Children.Add(editorPopup);root.Children.Add(split);
        viewDivider.SetBinding(VisibilityProperty,new System.Windows.Data.Binding(nameof(Visibility)){Source=viewOptions});

        SelectExcelPath=()=>{var dialog=new SaveFileDialog{FileName=vm.YearMonth+"-근무표.xlsx",Filter="Excel 파일|*.xlsx",DefaultExt=".xlsx",OverwritePrompt=true};return dialog.ShowDialog()==true?dialog.FileName:null;};
        vm.Changed+=Changed;session.Changed+=UpdateSettingsBanner;
        Unloaded+=(_,_)=>{ClearEditor();vm.Changed-=Changed;session.Changed-=UpdateSettingsBanner;};
        Ready=!vm.HasCurrentRecovery&&!vm.RecalculationRequired?Run(()=>vm.OpenMonthAsync(vm.YearMonth)):Task.CompletedTask;Changed();
    }

    private void PlaceToolbar(bool narrow)
    {
        Grid.SetRow(toolbarActions,narrow?1:0);
        Grid.SetColumn(toolbarActions,narrow?0:2);
        Grid.SetColumnSpan(toolbarActions,narrow?3:1);
        toolbarActions.Margin=narrow?new(0,8,0,0):new(0);
    }

    public void SetCompactLayout(bool compact)
    {
        compactLayout=compact;
        PlaceToolbar(compact||toolbar.ActualWidth>0&&toolbar.ActualWidth<850);
        statsColumn.Width=compact?new(0):new((double)FindResource("StatisticsWidth"));
        Grid.SetColumn(asideCard,compact?0:1);Grid.SetRow(asideCard,compact?1:0);
        asideCard.Margin=compact?new(0,12,0,0):new(0);
        asideCard.Height=compact?280:double.NaN;
        sheet.Margin=compact?new(0):new(0,0,16,0);
        sheet.Height=compact?340:double.NaN;
        emptyState.MinHeight=compact?340:0;
    }

    private Button ToolButton(string id,string caption,string icon,Func<Task> work,bool iconOnly=false)
    {
        var button=Button(id,caption,work);
        button.Margin=new(0,0,8,0);
        return SimpleUi.Decorate(button,icon,iconOnly,iconOnly?"IconButton":null);
    }

    private void SelectView()
    {
        UiChrome.SetSelected(listView,!calendar);
        UiChrome.SetSelected(calendarView,calendar);
        listView.IsTabStop=!calendar;
        calendarView.IsTabStop=calendar;
    }


    private Button Button(string id,string title,Func<Task> work)
    {var b=SimpleUi.Button(id,title,()=>{if(!working)LastOperation=Run(work,id=="PrintRoster"?printButton:null,monthNavigation:id is "NextMonth" or "PreviousMonth" or "GoPreviousUnconfirmed");});actions.Add(b);return b;}
    private async Task Run(Func<Task> action,Button? restoreFocus=null,bool monthNavigation=false)
    {
        // Keep navigation locked, but never insert the progress row between the toolbar and calendar.
        movingMonth=monthNavigation;
        working=true;editorPopup.IsOpen=false;Changed();
        try{await action();}
        catch(Exception ex) when(ex is IOException or ArgumentException or InvalidOperationException or UnauthorizedAccessException){vm.Inform("처리하지 못했습니다. "+ex.Message);}
        finally
        {
            working=false;movingMonth=false;Changed();
            if(activeEdit is not null)RestoreEditorAnchor();
            if(restoreFocus is {IsEnabled:true,IsVisible:true})restoreFocus.Focus();
        }
    }
    private async Task Move(int offset)
    {
        var next=DayResolver.MonthStart(vm.YearMonth).AddMonths(offset);if(next.Year is <2000 or >2099)return;
        if(await vm.OpenMonthAsync(next.ToString("yyyy-MM",CultureInfo.InvariantCulture)))ClearEditor();
    }
    public Task Generate()=>Generate(editContinuation:false);

    private async Task Generate(bool editContinuation,IReadOnlyList<WeekdayPreflight.Notice>? acknowledged=null)
    {
        if(session.Dirty&&!await session.SaveAsync()){vm.Inform(session.Message);return;}
        if(!await vm.RefreshForGenerationAsync())return;
        var savedOpening=vm.Positions!;
        var savedBasis=vm.TurnSourceMonth is null?session.Positions:savedOpening;
        var turnDifferences=vm.Recovery?.QueueTurnDifferences;
        var source=session.Current;
        var generationMonth=vm.YearMonth;
        var dateLocks=vm.Draft?.Cells.Where(c=>c.IsDateLocked).ToArray()??[];
        bool checkWeekdays=dateLocks.Length>0||source.Workers.Any(w=>w.HasAvailabilityLimit||w.AvailableShiftTypeIds is not null)||
            source.Rules.Any(r=>r.Kind==RuleKind.FixedWeekday);
        Task<IReadOnlyList<WeekdayPreflight.Notice>> Check(StartPositions positions)=>
            Task.Run<IReadOnlyList<WeekdayPreflight.Notice>>(()=>DateLockNotices(source,dateLocks)
                .Concat(WeekdayPreflight.Check(source,generationMonth,positions,CancellationToken.None,dateLocks)).ToArray());
        if(acknowledged is null&&checkWeekdays)
        {
            var checks=await Check(savedOpening);
            if(checks.Count>0){ShowPreflight(checks,()=>Generate(editContinuation,checks));return;}
        }
        HidePreflight();
        StartPositions? thisRun=null;
        StartPositions? initialSelection=null;
        Dictionary<string,string>? initialSavedNext=null;
        if(editContinuation)
        {
            var opening=vm.NeedsStartBasisReview?RecommendedStart():savedOpening;
            thisRun=await InitialPositionsDialog.ContinueAsync(Window.GetWindow(this),session.Current,opening,vm.YearMonth,savedBasis,dateLocks,
                turnDifferences,vm.NeedsStartBasisReview?vm.ReviewQueueIds:null);
            if(thisRun is null)return;
        }
        else if(vm.NeedsStartBasisReview||vm.Draft is null&&!vm.History.Any())
        {
            var opening=vm.NeedsStartBasisReview?RecommendedStart():savedOpening;
            var effective=new MonthlyQueueBasis(session.Current,vm.YearMonth,dateLocks).Resolve(opening,
                preserveLeaveTurns:session.Current.Workers.Any(w=>w.HasAvailabilityLimit||w.AvailableShiftTypeIds is not null));
            var selected=vm.SelectInitialPositions is { } choose?await choose(effective):await InitialPositionsDialog.OpenAsync(
                Window.GetWindow(this),session.Current,opening,vm.YearMonth,vm.NeedsStartBasisReview?vm.ReviewQueueIds:null,savedBasis,dateLocks,turnDifferences);
            if(selected is null)return;
            var savedNext=selected.QueueNext.ToDictionary(pair=>pair.Key,pair=>pair.Value);
            foreach(var pair in effective.QueueNext)
            {
                var original=opening.QueueNext.GetValueOrDefault(pair.Key);
                var selectedId=savedNext.GetValueOrDefault(pair.Key);
                if(pair.Value==original||selectedId!=pair.Value&&selectedId!=original)continue;
                // Accepting a month-only correction must leave the configured turn alone.
                if(session.Positions.QueueNext.TryGetValue(pair.Key,out var configured))savedNext[pair.Key]=configured;
                else savedNext.Remove(pair.Key);
            }
            initialSelection=selected;
            initialSavedNext=savedNext;
        }
        else
        {
            var previous=DayResolver.MonthStart(vm.YearMonth).AddMonths(-1).ToString("yyyy-MM",CultureInfo.InvariantCulture);
            bool previousConfirmed=vm.History.Any(h=>h.YearMonth==previous);
            if(!vm.PositionsConfirmed&&previousConfirmed&&session.Current.Tracks.Any(t=>t.Form==TrackForm.Queue))
            {
                thisRun=await InitialPositionsDialog.ContinueAsync(Window.GetWindow(this),session.Current,savedOpening,vm.YearMonth,
                    dateLocks:dateLocks,turnDifferences:turnDifferences);
                if(thisRun is null)return;
            }
            else if(!vm.PositionsConfirmed)
            {
                if(previousConfirmed&&!vm.Confirm("지난달 결과를 바탕으로 시작 위치를 확인해 주세요. 이 상태로 만들까요?"))return;
                if(!vm.AcceptPositions(vm.Positions!))return;
            }
        }
        async Task Finish()
        {
            HidePreflight();
            if(vm.YearMonth!=generationMonth||!ReferenceEquals(source,session.Current))return;
            StartPositions? saveOpening=null;
            if(initialSelection is not null&&initialSavedNext is not null)
            {
                bool changed=!initialSavedNext.OrderBy(p=>p.Key,StringComparer.Ordinal).SequenceEqual(session.Positions.QueueNext.OrderBy(p=>p.Key,StringComparer.Ordinal));
                if(changed)saveOpening=initialSelection with {QueueNext=initialSavedNext};
                thisRun=initialSelection;
            }
            if(await vm.GenerateAsync(vm.Draft is not null,thisRun,saveOpening))ClearEditor();
        }
        var selectedOpening=initialSelection??thisRun;
        if(checkWeekdays&&selectedOpening is not null&&!selectedOpening.QueueNext.OrderBy(p=>p.Key,StringComparer.Ordinal)
            .SequenceEqual(savedOpening.QueueNext.OrderBy(p=>p.Key,StringComparer.Ordinal)))
        {
            var checks=await Check(selectedOpening);
            if(checks.Count>0&&!checks.SequenceEqual(acknowledged??[])){ShowPreflight(checks,Finish);return;}
        }
        await Finish();
    }
    private void HidePreflight()
    {
        preflightMonth=null;preflight.Visibility=Visibility.Collapsed;preflight.Children.Clear();
    }

    private void ShowPreflight(IReadOnlyList<WeekdayPreflight.Notice> notices,Func<Task> continueGeneration)
    {
        HidePreflight();preflightMonth=vm.YearMonth;
        preflight.Visibility=Visibility.Visible;
        var items=new StackPanel();items.Children.Add(SimpleUi.Copy($"만들기 전 점검 · {notices.Count}건",16,true));
        foreach(var notice in notices)
        {
            int index=items.Children.Count;
            var button=SimpleUi.Button("PreflightAction_"+index,notice.Action,()=>navigate?.Invoke(notice.Page));
            items.Children.Add(NoticeCard(FlowUi.Id(SimpleUi.Copy(notice.Title,14,true),"PreflightTitle_"+index),
                FlowUi.Id(SimpleUi.Copy(notice.Detail,13),"PreflightDetail_"+index),button,true));
        }
        var proceed=SimpleUi.Button("ContinueAfterPreflight","확인하고 만들기",()=>
        {
            if(!working)LastOperation=Run(continueGeneration);
        },true);
        var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};
        actions.Children.Add(SimpleUi.Button("DismissPreflight","닫기",HidePreflight));
        if(session.Current.Workers.Any(worker=>!worker.Archived&&worker.AvailableShiftTypeIds is not null))
            actions.Children.Add(SimpleUi.Button("RecheckAvailability","다시 점검",()=>
            {
                if(!working)LastOperation=Run(Generate);
            }));
        actions.Children.Add(proceed);items.Children.Add(actions);
        var card=SimpleUi.Card(new ScrollViewer{Content=items,MaxHeight=258,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        preflight.Children.Add(card);
    }

    private async Task Excel()
    {
        if(vm.Draft is null){vm.Inform("먼저 이 달의 근무표를 만들어 주세요.");return;}
        if(SelectExcelPath() is not { } path)return;var model=OutputModel.Create(vm.Draft,vm.Confirmed is not null);await Task.Run(()=>XlsxRenderer.Save(model,path));vm.Inform("엑셀을 저장했습니다.");if(Window.GetWindow(this) is MainWindow owner)owner.ShowToast("엑셀을 저장했습니다.",path);
    }
    private Task Print()=>vm.Draft is null?Task.CompletedTask:PrintAction(OutputModel.Create(vm.Draft,vm.Confirmed is not null));
    private async Task DeleteRoster()
    {
        if(Window.GetWindow(this) is not { } owner)return;
        if(await vm.DeleteMonthAsync(async message=>await AppModal.OpenAsync(owner,
            $"{month.Text} 근무표를 지울까요?",message,confirmText:"근무표 지우기",confirmIcon:"Delete",destructive:true)==ModalChoice.Confirm))
        {
            HidePreflight();
            ClearEditor();
        }
    }
    private StartPositions RecommendedStart()=>SimpleStartPolicy.Recommend(session.Current,vm.YearMonth,vm.Positions!,vm.ReviewQueueIds,
        vm.Draft?.Cells.Where(c=>c.IsDateLocked).ToArray());
    private string WorkerName(string id)=>currentNames.GetValueOrDefault(id)??"미정";
    private string? ExplainStart(DraftRoster draft, string track, string selected, string actual, MonthlyQueueBasis basis)
    {
        var first=draft.Cells.Where(c=>c.TrackId==track && c.WorkerId==actual && c.State==CellState.Shift &&
            !c.CountsAsFixed && !c.FulfillsDeferredTurn).MinBy(c=>c.Date);
        if(first is null || first.Origin==CellOrigin.Manual)return null;
        var settings=draft.Snapshot.Settings;
        var person=settings.Workers.FirstOrDefault(w=>w.Id==selected);
        if(person is null)return null;
        if(!EngineContext.EligibleForShift(settings,person,first.Date,first.ShiftTypeId!))
        {
            var reason=person.Archived||!EmploymentPeriod.Contains(person,first.Date)?"근무 기간":
                !person.CanWorkOn(first.Date,settings.WeekStart)?"근무 가능 요일":"가능 근무 유형";
            return $"{basis.Label(selected)}의 {reason} 조건에 따라 {basis.Label(actual)} 님이 먼저 맡았습니다.";
        }
        var prior=vm.History.Where(h=>string.CompareOrdinal(h.YearMonth,draft.YearMonth)<0).ToArray();
        if(first.Origin==CellOrigin.Adjusted)
        {
            var nextMonth=EngineContext.Month(DayResolver.MonthStart(draft.YearMonth).AddMonths(1));
            var following=vm.History.FirstOrDefault(h=>h.YearMonth==nextMonth);
            if(following is not null && FollowingBoundary.AdjustmentReason(draft,first,selected,following,prior) is { } conflict)
            {
                var rule=following.Snapshot.Settings.Rules.FirstOrDefault(r=>r.RuleId==conflict.RuleId);
                var reason=rule?.Params switch
                {
                    RestAfterShiftParams rest=>$"근무 후 {rest.RestDays}일 휴식 규칙",
                    MinRestParams min=>$"최소 휴식 {min.Minutes}분 규칙",
                    ForbiddenNextParams=>"다음 날 금지 근무 순서",
                    MaxConsecutiveParams or ShiftMaxConsecutiveParams=>"연속 근무 상한",
                    _=>"근무 시간 겹침 방지 규칙"
                };
                return $"다음 달 확정 근무표의 {reason}에 따라 {basis.Label(selected)} 대신 {basis.Label(actual)} 님이 먼저 맡았습니다.";
            }
        }
        var context=EngineContext.Create(new(draft.YearMonth,settings,History:prior),settings,
            draft.Snapshot.OpeningPositions,draft.Snapshot.OpeningBaselines);
        var prefix=new PartialRoster(draft.Cells.Where(c=>c.Date<=first.Date && c!=first).ToArray());
        var candidate=new Candidate(first.Date,selected,first.ShiftTypeId!,track);
        var blocked=settings.Rules.Where(r=>r.Enabled && r.Severity==Severity.Required &&
            r.Kind is RuleKind.ShiftSpecific or RuleKind.MinRestHours or RuleKind.MaxConsecutiveWork or RuleKind.Unavailable)
            .FirstOrDefault(r=>!RosterEvaluator.CreateRule(r).CanAssign(prefix,candidate,context).Allowed);
        string? cause=blocked?.Params switch
        {
            RestAfterShiftParams rest=>$"{DisplayNames.Shift(settings.ShiftTypes.FirstOrDefault(t=>t.Id==rest.ShiftTypeId))} 후 {rest.RestDays}일 휴식 규칙",
            ForbiddenNextParams pair=>$"{DisplayNames.Shift(settings.ShiftTypes.FirstOrDefault(t=>t.Id==pair.FromShiftTypeId))} 다음 날 휴식 규칙",
            MinRestParams min=>$"최소 휴식 {min.Minutes}분 규칙",
            MaxConsecutiveParams=>"연속 근무 상한",
            AllowedWorkersParams=>"근무 유형 제한",
            _ when blocked?.Kind==RuleKind.Unavailable=>"휴가·근무 불가일",
            _=>null
        };
        return cause is null?null:$"{basis.Label(selected)}의 {cause} 때문에 {basis.Label(actual)} 님이 먼저 맡았습니다.";
    }

    private void UpdateRecoveryCard()
    {
        var opening=vm.Positions;
        var settings=session.Current;
        recovery.IsEnabled=!working&&!vm.Busy;
        var unavailable=vm.ReadOnly||session.ReadOnly?"읽기 전용입니다. 저장 파일을 확인하고 다시 열어 주세요.":
            vm.RecalculationRequired?"저장 복구 재시도를 눌러 차례를 다시 불러오세요.":
            vm.Confirmed is not null?$"{month.Text}은 이미 확정되어 시작 차례가 고정됩니다. 바꾸려면 ‘확정 해제’를 누르세요.":
            !settings.Tracks.Any(track=>track.Form==TrackForm.Queue)?"순번으로 배정하는 근무가 없습니다. 근무 설정에서 교대를 추가해 주세요.":
            opening is null||!vm.HasCurrentRecovery?vm.Busy?"시작 차례를 불러오고 있습니다.":
                "근무표 만들기 또는 다시 만들기를 눌러 현재 설정의 시작 차례를 확인하세요.":null;
        Button ChangeButton(bool enabled)
        {
            var change=SimpleUi.Button("ChangeNextPositions","변경",()=>
            {
                if(!working&&!vm.Busy)LastOperation=Run(()=>Generate(editContinuation:true));
            });
            change.SetResourceReference(StyleProperty,"GhostButton");
            change.Foreground=SimpleUi.Tone(enabled?"Accent":"DisabledText");change.Margin=new(4,0,0,0);
            change.IsEnabled=enabled;
            DockPanel.SetDock(change,Dock.Right);
            return change;
        }
        if(unavailable is not null)
        {
            if(recoveryKey==unavailable)return;
            recoveryKey=unavailable;recovery.Children.Clear();
            var row=new DockPanel();
            row.Children.Add(ChangeButton(false));
            var heading=SimpleUi.Copy("다음 차례",15,true);
            heading.VerticalAlignment=VerticalAlignment.Center;heading.Margin=new(0,0,16,0);
            DockPanel.SetDock(heading,Dock.Left);row.Children.Add(heading);
            var note=FlowUi.Id(SimpleUi.Copy(unavailable,13),"StartTurnNotice");
            note.Foreground=SimpleUi.Tone("TextSecondary");note.VerticalAlignment=VerticalAlignment.Center;
            row.Children.Add(note);
            var frame=SimpleUi.Card(row);frame.Padding=new(16,4,16,4);frame.Margin=new(0,0,0,8);
            recovery.Children.Add(frame);
            return;
        }
        var locks=vm.Draft?.Cells.Where(c=>c.IsDateLocked).ToArray()??[];
        if(!ReferenceEquals(recoveryBasisSettings,settings)||recoveryBasisMonth!=vm.YearMonth||!locks.SequenceEqual(recoveryBasisLocks))
        {
            recoveryBasis=new(settings,vm.YearMonth,locks,vm.Recovery?.SkippedQueueWorkers);
            recoveryBasisLocks=locks;
            recoveryBasisSettings=settings;
            recoveryBasisMonth=vm.YearMonth;
        }
        var basis=recoveryBasis!;
        bool needsReview=vm.TurnSourceMonth is not null&&vm.Recovery?.NeedsConfirmation==true&&!vm.PositionsConfirmed;
        bool gap=continuity.Children.OfType<Border>().Any(b=>Equals(b.Tag,"MissingPrevious"));
        var turns=settings.Tracks.Where(track=>track.Form==TrackForm.Queue).Select(track=>basis.Resolve(track,opening!)).ToArray();
        var draft=vm.Draft;
        string? FirstAssigned(string trackId)
        {
            if(draft is null)return null;
            var shifts=SharedSeats.Group(draft.Cells.Where(cell=>cell.TrackId==trackId&&cell.State==CellState.Shift&&cell.WorkerId is not null),draft.Snapshot.Settings)
                .Where(unit=>unit.All(cell=>!cell.CountsAsFixed&&!cell.FulfillsDeferredTurn)).ToArray();
            if(shifts.Length==0)return null;
            var first=shifts.Min(unit=>unit[0].Date);
            var configured=draft.Snapshot.OpeningPositions.QueueNext.GetValueOrDefault(trackId);
            var people=shifts.Where(unit=>unit[0].Date==first).SelectMany(unit=>unit).Select(cell=>cell.WorkerId!).ToArray();
            return configured is not null&&people.Contains(configured)?configured:people[0];
        }
        var assigned=turns.ToDictionary(turn=>turn.Track.Id,turn=>FirstAssigned(turn.Track.Id));
        var explanations=new Dictionary<string,string>();
        bool changedStart=false;
        if(draft is not null)
            foreach(var (id,actual) in assigned)
            {
                if(actual is null||!draft.Snapshot.OpeningPositions.QueueNext.TryGetValue(id,out var selected)||actual==selected)continue;
                if(ExplainStart(draft,id,selected,actual,basis) is { } explanation)explanations[id]=explanation;
                else changedStart=true;
            }
        bool differentDefault=turns.Any(turn=>!explanations.ContainsKey(turn.Track.Id)&&assigned[turn.Track.Id] is { } current&&current!=turn.Next);
        bool canChange=turns.Any(turn=>turn.Candidates.Count>0);
        bool edited=draft?.Cells.Any(cell=>cell.Origin==CellOrigin.Manual)==true;
        string? reason=!canChange?turns.All(turn=>turn.FixedOnly)?"모든 자리가 고정 배정입니다. 명단에서 요일 고정 담당을 확인하세요.":
            "순번에 배정할 사람이 없습니다. 명단의 가능 요일과 근무 설정을 확인하세요.":
            vm.NeedsStartBasisReview?"근무 조건이 바뀌었습니다. 다시 만들기 전에 교대별 시작 차례를 확인하세요.":
            changedStart?"첫 담당자가 선택한 시작 차례와 다릅니다. ‘변경’에서 다시 만들 때의 시작 차례를 확인하세요.":
            differentDefault?"이번 초안의 첫 담당자가 다시 만들기 기본값과 다릅니다. ‘변경’에서 시작 차례를 선택하세요.":
            needsReview?"지난달 차례와 배정 기록이 다릅니다. 이어갈 차례를 확인하세요.":
            settingsBanner.Visibility==Visibility.Visible?"근무 설정이 바뀌었습니다. 새 설정으로 만들 때의 차례를 확인하세요.":null;
        if(explanations.Count>0)
            reason=string.Join("\n",new[]{reason}.OfType<string>().Concat(explanations.Values.Distinct()));
        if(edited)
            reason=(reason is null?"담당자를 수정했습니다. ":reason+" ")+"이 달을 확정할 때 다음 달 차례를 다시 계산합니다.";
        bool detailed=vm.TurnSourceMonth is not null||turns.Any(turn=>turn.Skipped is not null||turn.FixedOnly)||
            reason is not null||draft is not null&&gap;
        string NextText(MonthlyQueueBasis.Queue turn)=>basis.Caption(turn.Track)+" · "+
            (turn.Next is { } who?basis.Label(who)+"부터":turn.FixedOnly?MonthlyQueueBasis.NoCandidate(turn):"이 달에 근무할 사람 없음");
        var recommendations=vm.NeedsStartBasisReview?RecommendedStart():null;
        var defaults=recommendations is null?turns:turns.Select(turn=>basis.Resolve(turn.Track,recommendations)).ToArray();
        var cardTurns=turns.Zip(defaults,(saved,preferred)=>(
            Track:saved.Track,Default:preferred,
            Saved:opening!.QueueNext.GetValueOrDefault(saved.Track.Id)??(vm.TurnSourceMonth is null?session.Positions.QueueNext.GetValueOrDefault(saved.Track.Id):null)??saved.Next,
            SkipNote:basis.SkipNote(preferred,saved).Text)).ToArray();
        int debtCount=opening!.QueueDeferred.Values.Sum(v=>v.Count);
        string summary=string.Join("\n",defaults.SelectMany(turn=>new[]{NextText(turn),basis.DeferredMessage(turn,opening)}).OfType<string>());
        var draftOpening=draft?.Snapshot.OpeningPositions.QueueNext;
        var key=$"{detailed}|{reason}|{needsReview}|{debtCount}|{summary}|{string.Join("|",cardTurns.Select(turn=>(turn.Saved,turn.SkipNote)))}|{string.Join(",",vm.ReviewQueueIds.Order(StringComparer.Ordinal))}|{string.Join(",",assigned.Values)}|{string.Join(",",draftOpening?.Values??[])}";
        if(recoveryKey==key)return;
        recoveryKey=key;recovery.Children.Clear();

        var layout=new DockPanel{LastChildFill=true};
        var title=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,16,0)};
        var sync=SimpleUi.Icon("Sync",18);sync.Foreground=SimpleUi.Tone("Accent");sync.Margin=new(0,0,8,0);title.Children.Add(sync);
        title.Children.Add(SimpleUi.Copy(recommendations is null?"다음 차례":"시작 차례 확인",15,true));DockPanel.SetDock(title,Dock.Left);layout.Children.Add(title);
        layout.Children.Add(ChangeButton(canChange));
        var chips=new UniformGrid{Columns=Math.Min(3,turns.Length),VerticalAlignment=VerticalAlignment.Center};
        chips.SizeChanged+=(_,e)=>chips.Columns=Math.Clamp((int)(e.NewSize.Width/180),1,Math.Min(3,turns.Length));
        TextBlock Line(string text,int size,bool bold=false)
        {
            var line=SimpleUi.Copy(text,size,bold);line.TextWrapping=TextWrapping.NoWrap;line.TextTrimming=TextTrimming.CharacterEllipsis;
            return line;
        }
        foreach(var (track,defaultTurn,saved,skipNote) in cardTurns)
        {
            var shift=session.Current.ShiftTypes.FirstOrDefault(t=>t.Id==track.QueueShiftTypeId);
            var item=FlowUi.Id(new StackPanel{Margin=new(12,0,12,0),Height=detailed?42:22},"TurnItem_"+track.Id);
            var row=new DockPanel{Height=22};
            item.Children.Add(row);
            chips.Children.Add(item);
            if(!string.IsNullOrEmpty(shift?.ShortLabel))
            {
                var tag=SimpleUi.ShiftTag(shift.ShortLabel);tag.Margin=new(0,0,8,0);row.Children.Add(tag);
            }
            var current=detailed?assigned.GetValueOrDefault(track.Id):null;
            var name=FlowUi.Id(Line(current is null?NextText(defaultTurn):basis.Caption(track),13,true),"NextTurn_"+track.Id);
            name.VerticalAlignment=VerticalAlignment.Center;name.ToolTip=name.Text;
            if(current is not null)
            {
                name.Margin=new(0,0,8,0);
                var actual=FlowUi.Id(Line($"이번 초안은 {basis.Label(current)}부터",13,true),"DraftNextTurn_"+track.Id);
                actual.VerticalAlignment=VerticalAlignment.Center;actual.ToolTip=actual.Text;
                // Reserve the actual assignee's measured width before trimming the title.
                actual.Measure(new Size(double.PositiveInfinity,22));
                double needed=actual.DesiredSize.Width+8;
                var badge=row.Children.OfType<FrameworkElement>().FirstOrDefault();
                row.SizeChanged+=(_,e)=>
                {
                    double room=e.NewSize.Width-(badge?.DesiredSize.Width??0);
                    name.MaxWidth=Math.Max(48,Math.Max(room*.4,room-needed));
                };
                row.Children.Add(name);row.Children.Add(actual);
            }
            else row.Children.Add(name);

            if(!detailed)continue;
            var recommended=defaultTurn.Next is { } next?basis.Label(next):"없음";
            var defaultLabel=defaultTurn.Next is not null?$"다시 만들기 기본값은 {recommended}":"다시 만들기 기본값 없음";
            var savedLabel=$"저장한 차례 {(saved is null?"미정":basis.Label(saved))}";
            var recommendedLabel=$"권장 {recommended}";
            var preferred=draftOpening?.GetValueOrDefault(track.Id);
            var changed=!explanations.ContainsKey(track.Id)&&current is not null&&preferred is not null&&preferred!=current?
                $"선택한 {basis.Label(preferred)}의 시작 차례를 유지하는 배정을 찾지 못했습니다.":null;
            bool comparing=recommendations is not null&&vm.ReviewQueueIds.Contains(track.Id);
            var comparison=new List<string>();
            if(comparing)
            {
                var shown=current??defaultTurn.Next;
                if(saved!=shown)comparison.Add(savedLabel);
                if(defaultTurn.Next!=shown)comparison.Add(recommendedLabel);
            }
            string text=comparison.Count>0?string.Join(" · ",comparison):
                skipNote??(!comparing&&current is not null&&current!=defaultTurn.Next?defaultLabel:changed??"");
            var secondary=FlowUi.Id(Line(text,12),"TurnDetails_"+track.Id);
            secondary.Foreground=SimpleUi.Tone("TextSecondary");secondary.Height=20;
            var tooltip=string.Join("\n",new[]{text,comparing?savedLabel:null,comparing?$"이번 권장 시작 {recommended}":null,skipNote,changed}
                .Where(value=>!string.IsNullOrWhiteSpace(value)).Distinct());
            if(tooltip.Length>0)secondary.ToolTip=tooltip;
            item.Children.Add(secondary);
        }
        layout.Children.Add(chips);
        var detail=new StackPanel();detail.Children.Add(layout);
        if(reason is not null)
        {
            var explanation=FlowUi.Id(SimpleUi.Copy(reason,13),"StartTurnNotice");
            explanation.Foreground=SimpleUi.Tone("InfoText");explanation.Margin=new(0,6,0,0);
            detail.Children.Add(explanation);
        }
        if(recommendations is null&&(needsReview||debtCount>0))
        {
            var summaryText=FlowUi.Id(SimpleUi.Copy(summary,13),"RecoverySummary");
            summaryText.Margin=new(12,8,0,0);
            detail.Children.Add(new Expander{Header=debtCount>0?$"지난달 빠진 차례 {debtCount}건":"이어갈 다음 차례 확인",Content=summaryText,Margin=new(0,6,0,0)});
        }
        var card=SimpleUi.Card(new ScrollViewer{Content=detail,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=150});
        card.MinHeight=detailed?64:0;card.Padding=detailed?new(16,10,16,10):new(16,2,16,2);
        card.Margin=detailed?new(0,4,0,16):new(0,0,0,4);
        recovery.Children.Add(card);
    }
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
        var key=vm.HasCurrentRecovery+"|"+vm.RecalculationRequired+"|"+vm.YearMonth+"|"+(vm.Draft is null)+"|"+(vm.Confirmed is not null)+"|"+vm.TurnSourceMonth+"|"+vm.NeedsStartBasisReview+"|"+string.Join(",",vm.History.Select(h=>h.YearMonth).Order(StringComparer.Ordinal));if(key==continuityKey)return;continuityKey=key;continuity.Children.Clear();
        if(!vm.HasCurrentRecovery||vm.RecalculationRequired||!vm.History.Any())return;
        string? review=vm.NeedsStartBasisReview?"근무 조건이 바뀐 교대의 시작 차례를 만들기 전에 확인합니다.":null;
        var following=vm.History.Where(h=>string.CompareOrdinal(h.YearMonth,vm.YearMonth)>0).MinBy(h=>h.YearMonth,StringComparer.Ordinal);
        if(vm.Confirmed is null&&following is not null)
        {
            var nextMonth=DayResolver.MonthStart(following.YearMonth).ToString("yyyy년 M월",CultureInfo.InvariantCulture);
            var start=review??(vm.TurnSourceMonth is null?"저장된 시작 차례로 만들어요.":"앞선 확정본에서 이어갈 수 있는 차례를 사용하고, 나머지는 시작 차례를 확인합니다.");
            var notice=FlowUi.Id(SimpleUi.Copy($"이미 확정된 {nextMonth}보다 앞선 달입니다. {start} 이후 확정본의 배정은 유지되며, 이 달을 확정하면 이월 기준을 다시 계산합니다.",13),"EarlierMonthNotice");
            continuity.Children.Add(NoticeCard("이전 달의 근무표",notice));
        }
        var previous=DayResolver.MonthStart(vm.YearMonth).AddMonths(-1);var previousKey=previous.ToString("yyyy-MM",CultureInfo.InvariantCulture);if(vm.History.Any(h=>h.YearMonth==previousKey))return;
        var last=vm.History.Where(h=>string.CompareOrdinal(h.YearMonth,vm.YearMonth)<0).OrderBy(h=>h.YearMonth,StringComparer.Ordinal).LastOrDefault();if(last is null)return;
        string Caption(DateOnly date)=>date.Year==DayResolver.MonthStart(vm.YearMonth).Year?$"{date.Month}월":$"{date.Year}년 {date.Month}월";
        var jump=ToolButton("GoPreviousUnconfirmed",Caption(previous)+"로 이동","ChevronLeft",async()=>{if(await vm.OpenMonthAsync(previousKey))ClearEditor();});
        jump.Margin=new(16,0,0,0);jump.Foreground=SimpleUi.Tone("WarningText");jump.BorderBrush=SimpleUi.Tone("WarningBorder");
        var gapStart=review??"순번은 저장된 시작 차례 기준으로 정합니다.";
        var detail=FlowUi.Id(SimpleUi.Copy($"{gapStart} 마지막 확정은 {Caption(DayResolver.MonthStart(last.YearMonth))}입니다.",13),"PreviousMonthWarning");
        var banner=NoticeCard($"{Caption(previous)} 근무표가 미확정입니다",detail,jump,true);banner.Tag="MissingPrevious";continuity.Children.Add(banner);
    }

    private static Border NoticeCard(string title,TextBlock detail,Button? action=null,bool warning=false)=>
        NoticeCard(SimpleUi.Copy(title,14,true),detail,action,warning);

    private static Border NoticeCard(TextBlock heading,TextBlock detail,Button? action=null,bool warning=false)
    {
        var row=new DockPanel();
        var color=SimpleUi.Tone(warning?"WarningText":"InfoText");
        var symbol=SimpleUi.Icon(warning?"Warning":"Info",20);symbol.Foreground=color;symbol.Margin=new(0,0,12,0);
        DockPanel.SetDock(symbol,Dock.Left);row.Children.Add(symbol);
        if(action is not null){action.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(action,Dock.Right);row.Children.Add(action);}
        var content=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        heading.Foreground=color;content.Children.Add(heading);
        detail.Foreground=SimpleUi.Tone(warning?"WarningDetail":"InfoDetail");content.Children.Add(detail);row.Children.Add(content);
        var frame=SimpleUi.Card(row);frame.SetResourceReference(StyleProperty,warning?"WarningNotice":"InfoNotice");return frame;
    }

    private void ApplyRosterFrame()
    {
        bool hasDraft=vm.Draft is not null;
        bool confirmed=vm.Confirmed is not null;
        int lockedSeats=vm.Draft is { } draft?SharedSeats.Group(draft.Cells.Where(c=>c.IsDateLocked),draft.Snapshot.Settings).Count:0;
        lockedSeatSummary.Text=$"확정 {lockedSeats}칸 유지하고 다시 생성";
        lockedSeatBanner.Visibility=lockedSeatSummary.Visibility=lockedSeats>0?Visibility.Visible:Visibility.Collapsed;
        pending.Visibility=hasDraft&&!confirmed?Visibility.Visible:Visibility.Collapsed;
        completed.Visibility=confirmed?Visibility.Visible:Visibility.Collapsed;
        viewOptions.Visibility=toolbarActions.Visibility=hasDraft?Visibility.Visible:Visibility.Collapsed;
        if(!hasDraft||vm.YearMonth!=countDetailsMonth)countDetailsCard.Visibility=Visibility.Collapsed;
        sheet.Visibility=asideCard.Visibility=hasDraft&&countDetailsCard.Visibility!=Visibility.Visible?Visibility.Visible:Visibility.Collapsed;
        emptyState.Visibility=!hasDraft&&!vm.Busy&&!vm.ReadOnly&&!vm.RecalculationRequired?Visibility.Visible:Visibility.Collapsed;
        var settings=session.Current;
        bool missingWorkers=!settings.Workers.Any(worker=>!worker.Archived);
        bool missingShifts=!settings.ShiftTypes.Any(type=>!type.Archived);
        bool setupNeeded=!hasDraft&&(missingWorkers||missingShifts)&&navigate is not null;
        undoDelete.Visibility=vm.CanUndoDeletion?Visibility.Visible:Visibility.Collapsed;
        needsWorkers.Visibility=setupNeeded&&missingWorkers?Visibility.Visible:Visibility.Collapsed;
        needsShifts.Visibility=setupNeeded&&!missingWorkers?Visibility.Visible:Visibility.Collapsed;
        emptyHint.Text=!setupNeeded?"‘근무표 만들기’를 누르면 배정 결과를 달력과 목록으로 볼 수 있습니다."
            :missingWorkers?"아직 근무표 목록이 비어 있습니다. 명단에 근무할 사람을 추가해 주세요.":"이 달에 적용할 교대와 필요한 인원을 근무 설정에서 정해 주세요.";
        firstRosterNotice.Visibility=!setupNeeded&&!vm.History.Any()?Visibility.Visible:Visibility.Collapsed;
        emptyTitle.Text=$"{DayResolver.MonthStart(vm.YearMonth).Month}월 근무표가 아직 없습니다";
        Panel destination=hasDraft?toolbarActions:emptyContent;
        if(!ReferenceEquals(generate.Parent,destination))
        {
            (generate.Parent as Panel)?.Children.Remove(generate);
            if(hasDraft){generate.Content="다시 만들기";UiChrome.SetIcon(generate,SimpleUi.Glyph("Refresh"));generate.ClearValue(StyleProperty);generate.Margin=new(0,0,8,0);destination.Children.Insert(0,generate);}
            else {generate.Content="근무표 만들기";UiChrome.SetIcon(generate,SimpleUi.Glyph("Add"));generate.SetResourceReference(StyleProperty,"PrimaryButton");generate.Margin=new(0);destination.Children.Add(generate);}
        }
        generate.ToolTip=!vm.History.Any()?"첫 근무표는 교대별 시작 차례를 확인한 뒤 만듭니다.":null;
        generate.HorizontalAlignment=HorizontalAlignment.Center;
        generate.Visibility=setupNeeded||hasDraft&&settingsBanner.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
        confirm.Content=confirmed?"확정 해제":"확정";
        if(!Equals(confirm.Tag,confirmed))
        {
            confirm.Tag=confirmed;
            UiChrome.SetIcon(confirm,SimpleUi.Glyph(confirmed?"Edit":"Check"));
            if(confirmed)confirm.ClearValue(StyleProperty);else confirm.SetResourceReference(StyleProperty,"PrimaryButton");
        }
        asideHint.Text=confirmed?"확정을 해제하면 담당자를 바꿀 수 있습니다.":"근무 칸을 눌러 담당자를 바꿀 수 있습니다.";
    }
    private void Changed()
    {
        if(preflightMonth is not null&&preflightMonth!=vm.YearMonth)HidePreflight();
        if(!working&&!vm.Busy&&activeEdit is { } edit&&!ReferenceEquals(edit.Draft,vm.Draft))ClearEditor();
        if(!ReferenceEquals(namedSettings,session.Current))
        {
            namedSettings=session.Current;
            currentNames=WorkerLabels.For(namedSettings.Workers);
        }
        month.Text=DayResolver.MonthStart(vm.YearMonth).ToString("yyyy년 M월",CultureInfo.InvariantCulture);
        message.Text=vm.ReadOnly||vm.RecalculationRequired||!vm.HasCurrentRecovery&&!working&&!vm.Busy?vm.Message:vm.Confirmed is null&&vm.Draft?.Snapshot.Settings.Rules.Any(r=>r.Params is WorkRelationParams {Relation:RelationKind.Together,SharedSlot:false})==true
            ?"이전 방식으로 만든 초안입니다. 다시 만들기를 누르면 같이 근무를 한 자리로 새로 배정합니다. 기존 수정은 확인 후 교체됩니다.":"";
        message.Visibility=message.Text.Length==0?Visibility.Collapsed:Visibility.Visible;
        foreach(var b in actions)
        {
            var navigation=AutomationProperties.GetAutomationId(b) is "NextMonth" or "PreviousMonth";
            b.IsEnabled=!working&&!vm.Busy&&!vm.RecalculationRequired&&(!vm.ReadOnly||navigation&&!session.ReadOnly);
        }
        confirm.IsEnabled=!working&&!vm.Busy&&!vm.ReadOnly&&!vm.RecalculationRequired&&vm.Draft is not null;
        retry.IsEnabled=!working&&!vm.Busy&&!session.ReadOnly;
        retry.Visibility=vm.RecalculationRequired?Visibility.Visible:Visibility.Collapsed;
        editor.IsEnabled=!working&&!vm.Busy&&!vm.ReadOnly&&!vm.RecalculationRequired;
        cancel.Visibility=vm.Generating?Visibility.Visible:Visibility.Collapsed;
        // Inline edits publish the changed seats directly. Inserting the progress row here
        // would resize the entire calendar twice while publishing a single changed seat.
        progress.Visibility=!movingMonth&&(activeEdit is null||vm.Generating)&&(working||vm.Busy)?Visibility.Visible:Visibility.Collapsed;
        UpdateContinuity();
        UpdateSettingsBanner();
        ApplyRosterFrame();
        UpdateRecoveryCard();
        if(!rendered||!ReferenceEquals(displayed,vm.Draft))
        {
            var old=displayed;displayed=vm.Draft;rendered=true;
            if(old?.YearMonth!=displayed?.YearMonth||vm.Confirmed is not null)ClearEditor();
            DateOnly[]? changed=null;
            if(old is not null&&displayed is not null&&old.YearMonth==displayed.YearMonth&&ReferenceEquals(old.Snapshot.Settings,displayed.Snapshot.Settings))
            {
                var before=old.Cells.ToLookup(cell=>cell.Date);
                var after=displayed.Cells.ToLookup(cell=>cell.Date);
                changed=before.Select(group=>group.Key).Union(after.Select(group=>group.Key))
                    .Where(date=>!SameCells(before[date],after[date])).ToArray();
            }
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
        settingsNotice.Text=reordered?"명단 순서가 바뀌었습니다":"근무 설정이 변경됐습니다";
        settingsDetail.Text=reordered?"현재 근무표에는 이전 명단 순서가 적용돼 있습니다.":"현재 근무표에는 이전 설정이 적용돼 있습니다.";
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
        if(changedDates is null){display.Children.Clear();refreshDates.Clear();calendarHeights.Clear();resizeCalendar=null;dateElements.Clear();refreshDateShade.Clear();selectedDate=null;selectedSlot=null;}
        else
        {
            foreach(var date in changedDates)if(refreshDates.TryGetValue(date,out var refresh))refresh();
            resizeCalendar?.Invoke();
        }
        if(changedDates is null){counts.Children.Clear();countRows.Clear();}
        if(vm.Draft is not { } draft){warnings.Children.Clear();warningSection.Visibility=Visibility.Collapsed;return;}
        var s=draft.Snapshot.Settings;
        var namesById=WorkerLabels.For(s.Workers);
        var workerById=s.Workers.ToDictionary(w=>w.Id);
        string Name(string? id)=>id is not null&&namesById.TryGetValue(id,out var name)?name:"미배정";
        string CellName(RosterCell cell,IEnumerable<string> names)
        {
            var type=s.ShiftTypes.FirstOrDefault(t=>t.Id==cell.ShiftTypeId);
            var shiftLabel=type is null?"근무":$"{DisplayNames.Shift(type)} ({type.ShortLabel})";
            return $"{DisplayNames.Date(cell.Date)} {shiftLabel} — {string.Join("·",names)}";
        }
        var days=changedDates is null?DayResolver.ResolveMonth(vm.YearMonth,s):[];var first=DayResolver.MonthStart(vm.YearMonth);
        Button Cell(RosterCell c,IReadOnlyList<RosterCell> unit)
        {
            var names=unit.Select(member=>Name(member.WorkerId)).ToArray();var combined=string.Join("·",names);
            var shift=s.ShiftTypes.FirstOrDefault(t=>t.Id==c.ShiftTypeId);var b=SimpleUi.Button($"{c.Date:yyyy-MM-dd}_{c.WorkerId??"미배정"}_{c.ShiftTypeId}",calendar?$"{shift?.ShortLabel} {names[0]}":names[0],()=>{});
            if(calendar)b.SetResourceReference(StyleProperty,"CalendarCell");
            b.Click+=(_,_)=>Edit((RosterCell)b.Tag,b);
            AutomationProperties.SetName(b,CellName(c,names));b.Tag=c;b.MinHeight=19;b.Padding=new(2,0,2,0);b.Margin=new(0);b.BorderThickness=new(0);b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            bool missing=c.State==CellState.Unfilled;
            if(missing)b.SetResourceReference(BackgroundProperty,"UnfilledBackground");
            else b.Background=System.Windows.Media.Brushes.Transparent;
            var line=new DockPanel();
            var members=unit.Where(person=>person.WorkerId is not null).Select(person=>workerById[person.WorkerId!]).ToArray();
            bool fixedSeat=unit.Any(person=>person.IsFixedWeekday);
            bool dateLocked=unit.Any(person=>person.IsDateLocked);
            var restricted=members.Any(w=>w.HasAvailabilityLimit);
            bool stackedPair=calendar&&members.Length>1&&restricted;
            Border DaysBadge(Worker worker)
            {
                var badge=FlowUi.Id(SimpleUi.Badge(worker.BiweeklyStart is not null?"격주":$"주{worker.AvailableDays!.Count}일","SelectionBackground","NavigationSelectedText",10),
                    $"WeekdayBadge_{c.Date:yyyy-MM-dd}_{worker.Id}_{c.ShiftTypeId}");
                badge.Padding=new(3,0,3,0);
                badge.ToolTip=(worker.BiweeklyStart is { } start?$"{start:M월 d일}이 있는 주부터 격주 · ":"")+
                    (worker.AvailableDays is { } days?WeekdayText.Label(days)+"만 가능":"모든 요일");
                return badge;
            }
            StackPanel? markers=null;
            if(fixedSeat||dateLocked||restricted&&members.Length==1)
            {
                markers=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new(3,0,0,0)};
                if(dateLocked)
                {
                    var icon=FlowUi.Id(SimpleUi.Icon("Lock",12),"DateLock_"+AutomationProperties.GetAutomationId(b));
                    icon.Foreground=SimpleUi.Tone("Accent");icon.ToolTip="이 칸 확정";markers.Children.Add(icon);
                }
                else if(fixedSeat)
                {
                    var pin=FlowUi.Id(SimpleUi.Icon("Pin",11),"FixedPin_"+System.Windows.Automation.AutomationProperties.GetAutomationId(b));
                    pin.Foreground=SimpleUi.Tone("Accent");pin.ToolTip="요일 고정 담당";markers.Children.Add(pin);
                }
                if(restricted&&members.Length==1)markers.Children.Add(DaysBadge(members[0]));
                DockPanel.SetDock(markers,Dock.Right);line.Children.Add(markers);
            }
            if(fixedSeat||dateLocked||restricted)AutomationProperties.SetName(b,CellName(c,names)+
                (dateLocked?" · 이 칸 확정":fixedSeat?" · 고정 담당":"")+
                string.Concat(members.Where(w=>w.HasAvailabilityLimit).Select(w=>$" · {Name(w.Id)} "+
                    (w.BiweeklyStart is not null?"격주":$"주{w.AvailableDays!.Count}일"))));
            var badge=SimpleUi.ShiftTag(shift?.ShortLabel??"?");badge.ToolTip=DisplayNames.Shift(shift);badge.Margin=new(0,0,6,0);badge.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(badge,Dock.Left);line.Children.Add(badge);
            UIElement content=line;
            if(names.Length==1)
            {
                b.ToolTip=combined;
                var label=new TextBlock{Text=combined,FontSize=13,FontWeight=missing?FontWeights.Bold:FontWeights.Normal,
                    VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
                if(missing)label.SetResourceReference(TextBlock.ForegroundProperty,"UnfilledText");
                line.Children.Add(label);
            }
            else
            {
                b.ToolTip=string.Join(" · ",names)+" 같이 근무";
                b.MinHeight=names.Length*15+(stackedPair?16+members.Count(person=>person.HasAvailabilityLimit)*15:0);
                var pairedNames=new StackPanel();
                var rows=new List<(TextBlock Name,Border? Badge)>();
                foreach(var (worker,index) in members.Select((worker,index)=>(worker,index)))
                {
                    var label=FlowUi.Id(SharedName(names[index]),$"SharedName_{c.Date:yyyy-MM-dd}_{worker.Id}_{c.ShiftTypeId}");
                    label.ClearValue(TextBlock.ForegroundProperty);
                    var days=worker.HasAvailabilityLimit?DaysBadge(worker):null;
                    if(days is null)pairedNames.Children.Add(label);
                    else if(stackedPair){pairedNames.Children.Add(label);pairedNames.Children.Add(days);}
                    else
                    {
                        var personRow=new DockPanel();
                        days.Margin=new(4,0,0,0);DockPanel.SetDock(days,Dock.Right);
                        personRow.Children.Add(days);personRow.Children.Add(label);pairedNames.Children.Add(personRow);
                    }
                    rows.Add((label,days));
                }
                var pair=new Border{Child=pairedNames,BorderBrush=SimpleUi.Tone("Accent"),BorderThickness=new(1,0,0,0),Padding=new(4,0,0,0)};
                if(stackedPair)
                {
                    var stack=new StackPanel();stack.Children.Add(line);stack.Children.Add(pair);content=stack;
                }
                else line.Children.Add(pair);
                void FitNames()
                {
                    if(b.ActualWidth<=0)return;
                    double adornments=stackedPair?0:badge.ActualWidth+badge.Margin.Right+(markers is null?0:markers.ActualWidth+markers.Margin.Left);
                    double available=b.ActualWidth-b.Padding.Left-b.Padding.Right-pair.BorderThickness.Left-pair.Padding.Left-adornments;
                    foreach(var (label,days) in rows)FitSharedName(label,Math.Max(0,available-
                        (stackedPair||days is null?0:days.ActualWidth+days.Margin.Left)));
                }
                b.SizeChanged+=(_,e)=>{if(e.WidthChanged)FitNames();};
                badge.SizeChanged+=(_,e)=>{if(e.WidthChanged)FitNames();};
                if(markers is not null)markers.SizeChanged+=(_,e)=>{if(e.WidthChanged)FitNames();};
                if(!stackedPair)foreach(var (_,days) in rows)
                    if(days is not null)days.SizeChanged+=(_,e)=>{if(e.WidthChanged)FitNames();};
            }
            string? kind=dateLocked?"이 칸 확정":fixedSeat?"고정 담당":null;
            if(c.FixedReplacementFor is { } covered)
            {
                var partner=SharedSeats.Partner(s,c.Date,covered);
                bool leave=workerById.GetValueOrDefault(covered)?.UnavailableDates.Contains(c.Date)==true||partner is not null&&
                    workerById.GetValueOrDefault(partner)?.UnavailableDates.Contains(c.Date)==true;
                kind=leave?"휴가 대체":"고정 담당 대체";
                b.ToolTip=$"{b.ToolTip} · {Name(covered)} 님 대신 순번 배정";
            }
            if(!calendar&&kind is not null)
            {
                var stack=new StackPanel();stack.Children.Add(content);
                var text=FlowUi.Id(SimpleUi.Copy(kind,11),$"ListAssignmentKind_{c.Date:yyyy-MM-dd}_{c.WorkerId}_{c.ShiftTypeId}");
                text.Foreground=SimpleUi.Tone("TextSecondary");stack.Children.Add(text);content=stack;
            }
            b.Content=content;return b;
        }
        double RefreshHost(StackPanel host,IEnumerable<RosterCell> cells)
        {
            var available=host.Children.OfType<Button>().GroupBy(b=>(RosterCell)b.Tag).ToDictionary(g=>g.Key,g=>new Queue<Button>(g));
            var desired=SharedSeats.Group(cells.OrderBy(c=>s.ShiftTypes.Select((t,i)=>(t.Id,i)).FirstOrDefault(t=>t.Id==c.ShiftTypeId).i),s).Select(unit=>{var c=unit[0];var name=CellName(c,unit.Select(member=>Name(member.WorkerId)));if(available.TryGetValue(c,out var queue)&&queue.Count>0){var old=queue.Dequeue();var previous=System.Windows.Automation.AutomationProperties.GetName(old);if(previous==name||previous.StartsWith(name+" · ",StringComparison.Ordinal))return old;}return Cell(c,unit);}).ToArray();
            // Rebind a single plain seat in place. A different worker ID can
            // reorder the persisted array, but need not move any sibling buttons.
            if(calendar && host.Children.Count==desired.Length && activeEdit?.Seat is { } seat &&
                host.Children.Contains(seat) && !desired.Contains(seat) &&
                desired.Where(b=>!host.Children.Contains(b)).ToArray() is [var replacement] &&
                seat.Tag is RosterCell previous && replacement.Tag is RosterCell next &&
                previous.Date==next.Date && previous.TrackId==next.TrackId && previous.ShiftTypeId==next.ShiftTypeId &&
                previous.State==CellState.Shift && next.State==CellState.Shift &&
                seat.Content is DockPanel { Children: [Border, TextBlock label] } &&
                replacement.Content is DockPanel { Children: [Border, TextBlock updated] })
            {
                seat.Tag=next;seat.ToolTip=replacement.ToolTip;label.Text=updated.Text;
                AutomationProperties.SetAutomationId(seat,AutomationProperties.GetAutomationId(replacement));
                AutomationProperties.SetName(seat,AutomationProperties.GetName(replacement));
                return host.Children.OfType<Button>().Sum(button=>button.MinHeight);
            }
            for(int i=host.Children.Count-1;i>=0;i--)if(!desired.Contains(host.Children[i]))host.Children.RemoveAt(i);
            for(int i=0;i<desired.Length;i++){if(i<host.Children.Count&&ReferenceEquals(host.Children[i],desired[i]))continue;if(host.Children.Contains(desired[i]))host.Children.Remove(desired[i]);host.Children.Insert(i,desired[i]);}
            return desired.Sum(button=>button.MinHeight);
        }
        string Label(ShiftType type)=>SimpleSettingsMapper.IsSimple(type.Id)?type.Name[(type.Name.IndexOf(' ')+1)..]:type.Name;
        var monthTypes=changedDates is null?days.SelectMany(day=>day.Tracks).SelectMany(track=>track.Demand).Where(demand=>demand.Required>0).Select(demand=>demand.ShiftTypeId)
            .Concat(draft.Cells.Where(cell=>cell.State is CellState.Shift or CellState.Unfilled).Select(cell=>cell.ShiftTypeId)).ToHashSet():[];
        var types=s.ShiftTypes.Where(t=>monthTypes.Contains(t.Id)).GroupBy(Label).Select(g=>g.First()).ToArray();
        System.Windows.Media.Brush DaySurface(string card)=>SimpleUi.Tone(card=="휴일"?"SundaySurface":card=="토요일"?"SaturdaySurface":"Surface");
        System.Windows.Media.Brush DayText(string card)=>SimpleUi.Tone(card=="휴일"?"SundayText":card=="토요일"?"SaturdayText":"TextPrimary");
        if(changedDates is null)
        {
            legend.Children.Clear();
            foreach(var type in types.Where(type=>draft.Cells.Any(c=>c.ShiftTypeId==type.Id||s.ShiftTypes.Any(t=>t.Id==c.ShiftTypeId&&Label(t)==Label(type)))))
            {
                var entry=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,0,10,4)};
                entry.Children.Add(SimpleUi.ShiftTag(type.ShortLabel));
                var label=SimpleUi.Copy(Label(type),12);label.Margin=new(4,0,0,0);label.VerticalAlignment=VerticalAlignment.Center;entry.Children.Add(label);
                legend.Children.Add(entry);
            }
        }
        if(changedDates is null&&calendar)
        {
            var week=new UniformGrid{Columns=7,Height=34,Background=SimpleUi.Tone("CalendarHeader")};
            foreach(var d in new[]{"일","월","화","수","목","금","토"})
            {var t=SimpleUi.Copy(d,13,true);t.TextAlignment=TextAlignment.Center;t.VerticalAlignment=VerticalAlignment.Center;t.Foreground=SimpleUi.Tone(d=="일"?"SundayText":d=="토"?"SaturdayText":"TextSecondary");week.Children.Add(t);}
            DockPanel.SetDock(week,Dock.Top);display.Children.Add(week);
            var grid=FlowUi.Id(new UniformGrid{Columns=7},"SimpleCalendar");
            Border VoidCell()=>new(){Background=SimpleUi.Tone("CalendarHeader"),BorderBrush=SimpleUi.Tone("BorderDefault"),BorderThickness=new(0,1,1,0)};
            for(int i=0;i<(int)first.DayOfWeek;i++)grid.Children.Add(VoidCell());
            var holidayNames=s.Holidays.Where(h=>!h.UserDeleted||s.IgnoreStatutoryHolidays&&h.Source==HolidaySource.Statutory).ToDictionary(h=>h.Date,h=>h.Name);
            foreach(var day in days)
            {
                var panel=new StackPanel();var card=AppliedCard(day,s);
                var dayTitle=new DockPanel{Height=19,Margin=new(0,0,0,1)};
                var dateText=new TextBlock{Text=day.Date.Day.ToString(CultureInfo.InvariantCulture),FontSize=13,FontWeight=FontWeights.Bold,Foreground=DayText(card)};
                DockPanel.SetDock(dateText,Dock.Left);dayTitle.Children.Add(dateText);
                if(holidayNames.TryGetValue(day.Date,out var holidayName))dayTitle.Children.Add(new TextBlock{Text=holidayName,FontSize=11,Foreground=DayText(card),Margin=new(5,1,0,0),ToolTip=holidayName,TextTrimming=TextTrimming.CharacterEllipsis});
                panel.Children.Add(dayTitle);
                var host=new StackPanel();panel.Children.Add(host);
                refreshDates[day.Date]=()=>calendarHeights[day.Date]=RefreshHost(host,vm.Draft!.Cells.Where(c=>c.Date==day.Date&&c.State is CellState.Shift or CellState.Unfilled));refreshDates[day.Date]();
                if(!day.Working)panel.Children.Add(SimpleUi.Text("휴일",12));
                var border=new Border{Child=panel,Padding=new(7,3,7,3),BorderBrush=SimpleUi.Tone("BorderDefault"),BorderThickness=new(0,1,1,0),Background=DaySurface(card),Focusable=true};
                border.SetResourceReference(FocusVisualStyleProperty,"KeyboardRing");
                void Shade()
                {
                    bool selected=selectedDate==day.Date,hover=border.IsMouseOver;
                    border.Background=selected?SimpleUi.Tone("CalendarSelected"):hover?SimpleUi.Tone("CalendarHover"):DaySurface(card);
                    TextElement.SetForeground(border,SimpleUi.Tone(selected?"CalendarSelectedText":hover?"CalendarHoverText":"TextPrimary"));
                    var hoverTitle=card=="휴일"?"CalendarSundayHoverText":card=="토요일"?"CalendarSaturdayHoverText":"CalendarHoverText";
                    foreach(var label in dayTitle.Children.OfType<TextBlock>())
                        label.Foreground=selected?SimpleUi.Tone("CalendarSelectedText"):hover?SimpleUi.Tone(hoverTitle):DayText(card);
                }
                refreshDateShade.Add(day.Date,Shade);
                border.MouseEnter+=(_,_)=>Shade();border.MouseLeave+=(_,_)=>Shade();
                border.PreviewMouseLeftButtonDown+=(_,_)=>SelectCalendarDate(day.Date);
                border.PreviewKeyDown+=(_,e)=>
                {
                    if(e.Source==border&&e.Key is Key.Space or Key.Enter){SelectCalendarDate(day.Date);e.Handled=true;}
                };
                dateElements[day.Date]=FlowUi.Id(border,"RosterDate_"+day.Date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));grid.Children.Add(border);
            }
            int weeks=((int)first.DayOfWeek+days.Count+6)/7;
            while(grid.Children.Count<weeks*7)grid.Children.Add(VoidCell());
            var scroll=FlowUi.Id(new ScrollViewer{Content=grid,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch},"CalendarScroll");
            void ResizeMonth()
            {
                grid.MinHeight=weeks*(27+calendarHeights.Values.DefaultIfEmpty(0).Max());
                grid.Height=Math.Max(grid.MinHeight,scroll.ActualHeight);
            }
            resizeCalendar=ResizeMonth;
            scroll.SizeChanged+=(_,_)=>ResizeMonth();
            ResizeMonth();
            display.Children.Add(scroll);
        }
        else if(changedDates is null)
        {
            var table=FlowUi.Id(new StackPanel(),"SimpleRosterList");
            var list=new DockPanel{MinWidth=175+types.Length*124+18};
            Grid Row(){var r=new Grid();r.ColumnDefinitions.Add(new(){Width=new(110)});r.ColumnDefinitions.Add(new(){Width=new(65)});foreach(var _ in types)r.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});return r;}
            var header=Row();header.Height=42;
            foreach(var (t,i) in new[]{"날짜","구분"}.Concat(types.Select(Label)).Select((t,i)=>(t,i)))
            {var text=SimpleUi.Copy(t,13,true);text.Margin=new(16,0,0,0);text.VerticalAlignment=VerticalAlignment.Center;text.Foreground=SimpleUi.Tone("TextSecondary");Grid.SetColumn(text,i);header.Children.Add(text);}
            var heading=SimpleUi.TableHeading(header);DockPanel.SetDock(heading,Dock.Top);list.Children.Add(heading);
            var holidayNames=s.Holidays.Where(h=>!h.UserDeleted||s.IgnoreStatutoryHolidays&&h.Source==HolidaySource.Statutory)
                .ToDictionary(h=>h.Date,h=>h.Name);
            foreach(var day in days)
            {
                var suffix=day.Date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
                var row=FlowUi.Id(Row(),"RosterRow_"+suffix);dateElements[day.Date]=row;row.Focusable=true;row.MinHeight=48;
                var card=AppliedCard(day,s);row.Background=DaySurface(card);
                var date=new StackPanel{Margin=new(16,0,0,0),VerticalAlignment=VerticalAlignment.Center};
                var number=SimpleUi.Copy(day.Date.ToString("MM.dd (ddd)"),13,true);number.Foreground=DayText(card);date.Children.Add(number);
                if(holidayNames.TryGetValue(day.Date,out var holidayName))
                {
                    var label=FlowUi.Id(SimpleUi.Copy(holidayName,11),"ListHolidayName_"+suffix);
                    label.TextTrimming=TextTrimming.CharacterEllipsis;label.TextWrapping=TextWrapping.NoWrap;
                    label.Foreground=DayText(card);label.ToolTip=holidayName;date.Children.Add(label);
                }
                row.Children.Add(date);
                var tag=FlowUi.Id(SimpleUi.Copy(card,12),"DayCard_"+suffix);tag.Margin=new(16,0,0,0);tag.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(tag,1);row.Children.Add(tag);
                var hosts=new List<(ShiftType Type,StackPanel Host)>();
                foreach(var (type,index) in types.Select((t,i)=>(t,i))){var stack=new StackPanel{Margin=new(14,3,6,3),VerticalAlignment=VerticalAlignment.Center};hosts.Add((type,stack));Grid.SetColumn(stack,index+2);row.Children.Add(stack);}
                row.PreviewMouseLeftButtonDown+=(_,_)=>SelectCalendarDate(day.Date);
                row.PreviewKeyDown+=(_,e)=>
                {
                    if(e.Source==row&&e.Key is Key.Space or Key.Enter){SelectCalendarDate(day.Date);e.Handled=true;}
                };
                refreshDates[day.Date]=()=>{foreach(var pair in hosts){RefreshHost(pair.Host,vm.Draft!.Cells.Where(c=>c.Date==day.Date&&s.ShiftTypes.FirstOrDefault(t=>t.Id==c.ShiftTypeId) is { } shift&&Label(shift)==Label(pair.Type)&&c.State is CellState.Shift or CellState.Unfilled));}};
                refreshDates[day.Date]();table.Children.Add(new Border{Child=row,BorderBrush=SimpleUi.Tone("BorderDefault"),BorderThickness=new(0,1,0,0)});
            }
            header.SetResourceReference(MarginProperty,"ScrollHeaderInset");
            list.Children.Add(new ScrollViewer{Content=table,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalContentAlignment=HorizontalAlignment.Stretch});
            display.Children.Add(new ScrollViewer{Content=list,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled});
        }
        if(changedDates is null&&activeEdit is not null)RestoreEditorAnchor();
        UpdateCounts(draft,first,Name,changedDates is null);
        if(countDetailsCard.Visibility==Visibility.Visible)RenderCountDetails(draft);
        var shortages=RosterGuidance.Missing(draft);
        var warningItems=new List<UIElement>();
        var notices=new List<(RuleKind Kind,Func<Button> Create)>();
        var noticeIds=new HashSet<string>(StringComparer.Ordinal);
        // Keep existing visible rows in the accessibility tree. Rebind the click target
        // as well as the label: the same date and rule can now refer to a different person.
        var visibleRows=new Queue<Button>(warnings.Children.OfType<Button>());
        Button Notice(string id,string text,Action? action)
        {
            if(!visibleRows.TryDequeue(out var button))
            {
                button=new Button{Padding=new(6,4,6,4),MinHeight=28,Margin=new(0),HorizontalContentAlignment=HorizontalAlignment.Left};
                button.SetResourceReference(StyleProperty,"NoticeRow");
                button.Click+=static (sender,_)=>((sender as Button)?.Tag as Action)?.Invoke();
                var tip=new ToolTip{Content=SimpleUi.Text(text,13),MaxWidth=520};
                tip.SetResourceReference(StyleProperty,"HelpBubble");
                button.ToolTip=tip;
            }
            AutomationProperties.SetAutomationId(button,id);
            button.Content=text;
            ((TextBlock)((ToolTip)button.ToolTip).Content).Text=text;
            button.Tag=action;
            button.Cursor=action is null?Cursors.Arrow:Cursors.Hand;
            return button;
        }
        void Jump(DateOnly date,RosterCell? cell)
        {
            if(dateElements.TryGetValue(date,out var element)){element.BringIntoView();element.Focus();}
            if(cell is not null)Edit(cell,focusEditor:false);
            else SelectCalendarDate(date);
        }
        var violations=vm.Evaluation?.Violations??[];
        var ordered=RosterNoticeFormatter.Notices(draft,violations,vm.LastEdit);
        foreach(var item in ordered)
        {
            if(item.Gap is { } target)
            {
                var gapId="Violation_DAILY_STAFFING_"+target.Date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
                if(!noticeIds.Add(gapId)){gapId+="_"+target.ShiftId;noticeIds.Add(gapId);}
                notices.Add((RuleKind.DailyStaffing,()=>Notice(gapId,item.Text(draft),
                    ()=>Jump(target.Date,vm.Draft?.Cells.FirstOrDefault(c=>c.Date==target.Date&&c.ShiftTypeId==target.ShiftId&&
                        c.TrackId==target.TrackId&&c.State==CellState.Unfilled)))));
                continue;
            }
            var v=item.Issue!;
            var reference=v.Cells.FirstOrDefault(c=>dateElements.ContainsKey(c.Date));
            var date=v.Kind==RuleKind.Fairness?null:reference?.Date??v.Dates.Where(dateElements.ContainsKey).Select(d=>(DateOnly?)d).FirstOrDefault();
            var id="Violation_"+v.RuleId+"_"+(date??v.Dates.FirstOrDefault()).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
            if(!noticeIds.Add(id)){id+="_"+notices.Count;noticeIds.Add(id);}
            notices.Add((v.Kind,()=>Notice(id,item.Text(draft),
                date is null?null:()=>Jump(date.Value,reference is null?null:vm.Draft?.Cells.FirstOrDefault(c=>c.Date==reference.Date&&c.WorkerId==reference.WorkerId&&c.ShiftTypeId==reference.ShiftTypeId)))));
        }
        void AddGroups(IEnumerable<(RuleKind Kind,Func<Button> Create)> rows,Action<UIElement> add)
        {
            foreach(var group in rows.GroupBy(n=>RosterNoticeFormatter.GroupKey(n.Kind)))
            {
                var heading=FlowUi.Id(SimpleUi.Text(RosterNoticeFormatter.GroupName(group.First().Kind),12,true),"NoticeGroup_"+group.Key);heading.Margin=new(6,8,0,2);heading.Foreground=SimpleUi.Tone("TextSecondary");add(heading);foreach(var notice in group)add(notice.Create());
            }
        }
        // The 92 DIP viewport fits at most three rows. For long lists, create only
        // the visible warnings and keep the rest behind the existing expander.
        int initialRows=notices.Count>10 ? 3 : 10;
        AddGroups(notices.Take(initialRows),warningItems.Add);
        visibleRows.Clear();
        if(notices.Count>initialRows)
        {
            var more=new Expander{Header=$"나머지 {notices.Count-initialRows}개 보기",FontSize=12,Margin=new(6,4,0,0)};
            more.Expanded+=(_,_)=>
            {
                if(more.Content is not null)return;
                var list=new StackPanel();
                AddGroups(notices.Skip(initialRows),item=>
                {
                    if(item is FrameworkElement {Parent:Panel parent})parent.Children.Remove(item);
                    list.Children.Add(item);
                });
                more.Content=list;
            };
            warningItems.Add(more);
        }
        if(RosterGuidance.Hint(draft,shortages) is { } hint)warningItems.Add(FlowUi.Id(SimpleUi.Text(hint,13),"GenerationHint"));
        for(int i=warnings.Children.Count-1;i>=0;i--)if(!warningItems.Contains(warnings.Children[i]))warnings.Children.RemoveAt(i);
        for(int i=0;i<warningItems.Count;i++)
        {
            var item=warningItems[i];if(i<warnings.Children.Count&&ReferenceEquals(warnings.Children[i],item))continue;
            if(item is FrameworkElement {Parent:Panel parent})parent.Children.Remove(item);
            warnings.Children.Insert(i,item);
        }
        warningSection.Visibility=warnings.Children.Count>0?Visibility.Visible:Visibility.Collapsed;
        warningSection.Header=$"확인할 항목 {notices.Count}개";
        // Keep the user's expanded/collapsed choice. The first warning for this
        // edit stays visible in the header without resizing the month and exposing
        // a new set of rows to UI Automation on every edit.
        int required=violations.Count(v=>v.Severity==Severity.Required);
        var leadNotice=ordered.FirstOrDefault();
        var summary=notices.Count==1||required>0||vm.LastEdit is not null
            ? warningItems.OfType<Button>().FirstOrDefault()?.Content as string : null;
        if(required>0 && summary is not null)
            summary=$"필수 위반 {required}건 · "+(leadNotice?.Recent==true?"최근 수정 · ":"")+summary;
        warningSection.Tag=summary;
        AutomationProperties.SetName(warningSection,summary is null?(string)warningSection.Header:$"{warningSection.Header} · {summary}");
    }
    private static TextBlock SharedName(string name)=>new()
    {
        Text=name,FontSize=13,LineHeight=15,LineStackingStrategy=LineStackingStrategy.BlockLineHeight,
        TextWrapping=TextWrapping.NoWrap,Foreground=SimpleUi.Tone("TextPrimary")
    };

    private static void FitSharedName(TextBlock text,double available)
    {
        const double normal=13,minimum=11;
        var width=new System.Windows.Media.FormattedText(text.Text,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
            new System.Windows.Media.Typeface(text.FontFamily,text.FontStyle,text.FontWeight,text.FontStretch),normal,text.Foreground,
            System.Windows.Media.VisualTreeHelper.GetDpi(text).PixelsPerDip).WidthIncludingTrailingWhitespace;
        if(width<=0)return;
        text.MaxWidth=available;
        text.FontSize=Math.Clamp(Math.Floor(available*normal/width*2)/2,minimum,normal);
        text.TextTrimming=width*text.FontSize/normal>available?TextTrimming.CharacterEllipsis:TextTrimming.None;
    }

    private IEnumerable<Button> CellButtons(DependencyObject parent)=>
        LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>()
            .SelectMany(child=>child is Button {Tag:RosterCell} button?new[]{button}:CellButtons(child));

    private void ClearEditor()
    {
        activeEdit=null;
        editorPopup.IsOpen=false;
        editorPopup.PlacementTarget=null;
        editor.Children.Clear();
    }

    private CustomPopupPlacement[] PlaceEditor(Size popup,Size anchor,Point offset)
    {
        if(editorPopup.PlacementTarget is not FrameworkElement target||!display.IsAncestorOf(target))
            return [new(new Point(anchor.Width,0),PopupPrimaryAxis.Vertical)];
        var origin=target.TranslatePoint(new Point(),display);
        double right=origin.X+anchor.Width;
        double left=right+popup.Width<=display.ActualWidth?right:origin.X-popup.Width;
        double x=Math.Clamp(left,0,Math.Max(0,display.ActualWidth-popup.Width))-origin.X;
        double y=Math.Clamp(origin.Y,0,Math.Max(0,display.ActualHeight-popup.Height))-origin.Y;
        return [new(new Point(x,y),PopupPrimaryAxis.Vertical)];
    }

    private void RestoreEditorAnchor()
    {
        if(activeEdit is not { } edit)return;
        if(!ReferenceEquals(edit.Draft,vm.Draft)||!dateElements.TryGetValue(edit.Cell.Date,out var day)){ClearEditor();return;}
        var seat=CellButtons(day).Where(b=>Equals(b.Tag,edit.Cell)).ElementAtOrDefault(edit.Occurrence);
        // A view switch recreates buttons without changing the selected assignment.
        selectedDate=edit.Cell.Date;selectedSlot=edit.Seat=seat;
        if(calendar&&seat is not null)UiChrome.SetSelected(seat,true);
        if(refreshDateShade.TryGetValue(edit.Cell.Date,out var shade))shade();
        editorPopup.PlacementTarget=(FrameworkElement?)seat??day;
        editorPopup.IsOpen=!working;
    }

    private void CancelEdit()
    {
        if(activeEdit is not { } edit)return;
        ClearEditor();ReturnToCell(edit.Cell,edit.Occurrence);
    }

    private void ReturnToCell(RosterCell cell,int occurrence)
    {
        _=Dispatcher.InvokeAsync(()=>
        {
            if(activeEdit is not null||selectedDate is { } selected&&selected!=cell.Date)return;
            if(!dateElements.TryGetValue(cell.Date,out var day))return;
            var seats=CellButtons(day).ToArray();
            var match=seats.Where(b=>b.Tag is RosterCell current&&current.Date==cell.Date&&current.ShiftTypeId==cell.ShiftTypeId&&current.TrackId==cell.TrackId&&current.WorkerId==cell.WorkerId)
                .ElementAtOrDefault(occurrence);
            var otherMember=cell.WorkerId is null||vm.Draft is null?null:SharedSeats.Partner(vm.Draft.Snapshot.Settings,cell.Date,cell.WorkerId);
            FrameworkElement target=match??seats.FirstOrDefault(b=>b.Tag is RosterCell c&&c.ShiftTypeId==cell.ShiftTypeId&&c.TrackId==cell.TrackId&&c.WorkerId==otherMember)??day;
            SelectCalendarDate(cell.Date,target as Button);
            target.BringIntoView();target.Focus();
        },DispatcherPriority.Input);
    }

    private void UpdateCounts(DraftRoster draft,DateOnly first,Func<string,string> name,bool reset)
    {
        var last=first.AddMonths(1).AddDays(-1);
        var shifts=draft.Cells.Where(cell=>cell.State==CellState.Shift&&cell.WorkerId is not null&&cell.Date>=first&&cell.Date<=last)
            .ToLookup(cell=>cell.WorkerId!);
        var totals=shifts.ToDictionary(group=>group.Key,group=>group.Count());
        var types=ShiftEligibility.ActiveTypes(draft.Snapshot.Settings);
        bool hasShiftRestrictions=draft.Snapshot.Settings.Workers.Any(w=>w.AvailableShiftTypeIds is not null);
        bool showBreakdown=draft.Snapshot.Settings.Rules.Any(r=>r.Kind==RuleKind.FixedWeekday)||
            draft.Snapshot.Settings.Workers.Any(w=>w.HasAvailabilityLimit)||draft.Cells.Any(c=>c.CountsAsFixed);
        bool useTypeMeter=hasShiftRestrictions&&types.Count is >=1 and <=4;
        countDetailsLink.Visibility=showBreakdown||hasShiftRestrictions?Visibility.Visible:Visibility.Collapsed;
        if(reset)countPeople=draft.Snapshot.Settings.Workers.OrderBy(person=>person.DisplayOrder).ThenBy(person=>person.Id,StringComparer.Ordinal)
            .Select(person=>(person,DisplayNames.EmploymentNote(person,first,last))).ToArray();
        var people=countPeople.Where(item=>EmploymentPeriod.ShowInSummary(item.Person,first,last,totals.ContainsKey(item.Person.Id))).ToArray();
        var visible=people.Select(item=>item.Person.Id).ToHashSet();
        foreach(var id in countRows.Keys.Where(id=>!visible.Contains(id)).ToArray())
        {
            counts.Children.Remove(countRows[id].View);
            countRows.Remove(id);
        }
        int maximum=Math.Max(1,totals.Values.DefaultIfEmpty(0).Max());
        bool scaleChanged=countMaximum!=maximum;
        countMaximum=maximum;
        for(int index=0;index<people.Length;index++)
        {
            var (person,note)=people[index];
            string id=person.Id;
            int count=totals.GetValueOrDefault(id);
            bool added=!countRows.TryGetValue(id,out var row);
            if(row is null)
            {
                row=CreateCountRow(id,name(id),note,count,ShiftAvailabilityUi.Badge(types,person,"CountShiftBadge_"+id),useTypeMeter);
                countRows.Add(id,row);
                counts.Children.Insert(index,row.View);
            }
            if(added||scaleChanged||row.Count!=count)row.Fill.Width=row.Track.ActualWidth*count/maximum;
            if(row.Count!=count)row.Total.Text=$"{count}회";
            row.Count=count;
            var assigned=shifts[id];
            if(row.TypeMeter is { } meter)
            {
                var typeCounts=types.Select(type=>assigned.Count(cell=>cell.ShiftTypeId==type.Id)).ToArray();
                if(scaleChanged||!typeCounts.SequenceEqual(row.TypeCounts))
                {
                    ShiftAvailabilityUi.DrawCounts(meter,typeCounts,maximum);
                    row.TypeCounts=typeCounts;
                }
            }
            int fixedCount=assigned.Count(c=>c.CountsAsFixed);
            row.Split.Text=$"고정 {fixedCount} · 순번 {count-fixedCount}";
            row.Split.Visibility=showBreakdown?Visibility.Visible:Visibility.Collapsed;
            if(showBreakdown)row.Split.ToolTip=string.Join("\n",assigned.Where(c=>c.CountsAsFixed||c.FixedReplacementFor is not null)
                .Select(c=>DisplayNames.Date(c.Date)+(c.IsDateLocked?" · 이 칸 확정":c.IsFixedWeekday?" · 고정":" · "+name(c.FixedReplacementFor!)+" 님 대신")));
        }
        peopleCount.Text=people.Length+"명";
    }

    private CountRow CreateCountRow(string id,string name,string note,int count,Border? availability,bool useTypeMeter)
    {
        var row=new Grid{MinHeight=36};
        row.ColumnDefinitions.Add(new(){Width=useTypeMeter?new(1,GridUnitType.Star):availability is null?new(68):new(2,GridUnitType.Star)});
        row.ColumnDefinitions.Add(new(){Width=useTypeMeter?new(0):new(1,GridUnitType.Star)});
        row.ColumnDefinitions.Add(new(){Width=new(40)});
        var label=FlowUi.Id(new TextBlock{Text=name,FontSize=13,TextTrimming=TextTrimming.CharacterEllipsis,
            ToolTip=name,VerticalAlignment=VerticalAlignment.Center},"CountName_"+id);
        row.Children.Add(ShiftAvailabilityUi.WithName(label,availability));
        if(note.Length>0)
        {
            var caption=FlowUi.Id(SimpleUi.Copy(note,10),"CountEmployment_"+id);
            caption.Foreground=SimpleUi.Tone("TextSecondary");caption.VerticalAlignment=VerticalAlignment.Center;
            // Employment dates must not reserve horizontal space in every worker's meter.
            Grid.SetRow(caption,useTypeMeter?3:2);Grid.SetColumnSpan(caption,3);
            caption.Margin=new(0,0,0,3);row.Children.Add(caption);
        }
        var track=new Border{Height=6,Background=SimpleUi.Tone("Track"),CornerRadius=new(3),
            VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,4,0)};
        var fill=new Border{Background=SimpleUi.Tone("Bar"),CornerRadius=new(3),HorizontalAlignment=HorizontalAlignment.Left};
        track.Child=fill;Grid.SetColumn(track,1);row.Children.Add(track);
        track.SizeChanged+=(_,_)=>{if(countRows.TryGetValue(id,out var current))
            current.Fill.Width=current.Track.ActualWidth*current.Count/countMaximum;};
        var text=FlowUi.Id(SimpleUi.Copy($"{count}회",13,true),"Count_"+id);
        text.TextAlignment=TextAlignment.Right;text.VerticalAlignment=VerticalAlignment.Center;
        Grid.SetColumn(text,2);row.Children.Add(text);
        row.RowDefinitions.Add(new(){MinHeight=36,Height=GridLength.Auto});
        row.RowDefinitions.Add(new(){Height=GridLength.Auto});
        Grid? meter=null;
        if(useTypeMeter)
        {
            meter=FlowUi.Id(new Grid{Height=5,Margin=new(0,0,0,3)},"CountTypeMeter_"+id);
            Grid.SetRow(meter,1);Grid.SetColumnSpan(meter,3);row.Children.Add(meter);
            row.RowDefinitions.Add(new(){Height=GridLength.Auto});
        }
        var split=FlowUi.Id(SimpleUi.Copy("",11),"CountSplit_"+id);split.Foreground=SimpleUi.Tone("TextSecondary");
        split.Margin=new(0,0,0,4);Grid.SetRow(split,useTypeMeter?2:1);Grid.SetColumnSpan(split,3);row.Children.Add(split);
        if(note.Length>0)row.RowDefinitions.Add(new(){Height=GridLength.Auto});
        return new(row,text,track,fill,split,meter){Count=count};
    }

    private void Edit(RosterCell before,Button? clicked=null,bool focusEditor=true)
    {
        if(working||vm.Busy||vm.Draft is not { } draft||!dateElements.TryGetValue(before.Date,out var day))return;
        var matches=CellButtons(day).Where(b=>Equals(b.Tag,before)).ToArray();
        var seat=clicked??matches.FirstOrDefault(b=>ReferenceEquals(b.Tag,before))??matches.FirstOrDefault();
        int occurrence=seat is null?0:Array.IndexOf(matches,seat);
        ClearEditor();SelectCalendarDate(before.Date,seat);
        var edit=new CellEdit(draft,before,occurrence){Seat=seat};
        activeEdit=edit;
        editor.Children.Add(SimpleUi.Text($"{before.Date:M월 d일} 담당자 변경",16,true));
        FrameworkElement? firstInput=null;
        if(vm.Confirmed is not null)editor.Children.Add(SimpleUi.Text("확정 해제 후 변경할 수 있습니다."));
        else if(before.IsDateLocked)
        {
            editor.Children.Add(SimpleUi.Copy("이 칸을 확정해 다시 만들 때 그대로 유지합니다.",13));
            var unlock=SimpleUi.Button("UnlockDateSeat","확정 해제",()=>ChangeLock(false));
            editor.Children.Add(unlock);firstInput=unlock;
        }
        else
        {
            var people=draft.Snapshot.Settings.Workers;
            var labels=WorkerLabels.For(people);
            var person=FlowUi.Choice("EditWorker",people.Where(w=>!w.Archived).OrderBy(w=>w.DisplayOrder).Select(w=>(w.Id,labels[w.Id])),before.WorkerId);
            person.MinWidth=170;editor.Children.Add(person);firstInput=person;
            editor.Children.Add(SimpleUi.Button("ApplyCell","변경 저장",()=>Submit(before with {WorkerId=FlowUi.Value(person),State=CellState.Shift,Origin=CellOrigin.Manual})));
            editor.Children.Add(SimpleUi.Button("RemoveCell","빈칸으로",()=>Submit(before with {WorkerId=null,State=CellState.Unfilled,Origin=CellOrigin.Manual})));
            if(before.State==CellState.Shift)
            {
                var hold=SimpleUi.Decorate(SimpleUi.Button("LockDateSeat","이 날 확정",()=>ChangeLock(true)),"Lock");
                void UpdateHold()=>hold.IsEnabled=FlowUi.Value(person)==before.WorkerId;
                person.SelectionChanged+=(_,_)=>UpdateHold();UpdateHold();editor.Children.Add(hold);
            }
        }
        var dismiss=SimpleUi.Button("CancelCell","취소",CancelEdit);editor.Children.Add(dismiss);
        editorPopup.PlacementTarget=(FrameworkElement?)seat??day;
        editorPopup.IsOpen=true;
        if(focusEditor)
        {
            var input=firstInput??dismiss;
            if(!input.Focus())_=Dispatcher.InvokeAsync(()=>
            {
                if(ReferenceEquals(activeEdit,edit)&&editorPopup.IsOpen)input.Focus();
            },DispatcherPriority.Input);
        }

        bool CurrentEdit()=>!working&&!vm.Busy&&ReferenceEquals(edit,activeEdit)&&ReferenceEquals(edit.Draft,vm.Draft)&&
            selectedDate==edit.Cell.Date&&ReferenceEquals(selectedSlot,edit.Seat);
        void ChangeLock(bool locked)
        {
            if(!CurrentEdit())return;
            LastOperation=Run(async()=>
            {
                if(await vm.SetDateLockAsync(edit.Cell,locked)){ClearEditor();ReturnToCell(edit.Cell with {IsDateLocked=locked},edit.Occurrence);}
            });
        }
        void Submit(RosterCell after)
        {
            if(!CurrentEdit())return;
            LastOperation=Run(async()=>
            {
                if(await vm.EditAsync(edit.Cell,after)){ClearEditor();ReturnToCell(after,edit.Occurrence);}
            });
        }
    }

    private static IEnumerable<WeekdayPreflight.Notice> DateLockNotices(Settings settings,IReadOnlyList<RosterCell> locks)
    {
        var names=WorkerLabels.For(settings.Workers);
        foreach(var cell in locks)
        {
            var worker=settings.Workers.FirstOrDefault(w=>w.Id==cell.WorkerId);
            var reason=worker is null||worker.Archived?"명단에 없음":
                worker.EmploymentEnd<cell.Date?"퇴사":worker.EmploymentStart>cell.Date?"입사 전":
                worker.UnavailableDates.Contains(cell.Date)?"휴가·불가일":!worker.CanWorkOn(cell.Date.DayOfWeek)?"근무 불가 요일":
                !worker.CanWorkOn(cell.Date,settings.WeekStart)?"근무 불가 주":
                cell.ShiftTypeId is { } id&&!ShiftEligibility.Allows(settings,worker,id)?"가능 근무 제한":null;
            if(reason is null)continue;
            var shift=settings.ShiftTypes.FirstOrDefault(t=>t.Id==cell.ShiftTypeId);
            var name=worker is null?"이전 담당자":names[worker.Id];
            yield return new("확정한 칸의 근무 가능 여부를 확인해 주세요",
                $"{DisplayNames.Date(cell.Date)} {DisplayNames.Shift(shift)} · {name} 님 ({reason}) · 확인 후 그대로 유지됩니다.",
                "Workers","명단으로 이동");
        }
    }
}
