using System.Diagnostics;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using DutySetter.App.Simple;
using DutySetter.Storage;
using static DutySetter.App.UiTests.Step5Fixtures;
namespace DutySetter.App.UiTests;
public class CleanUsabilityTests
{
    [Fact]public Task RelationFocusNeverKeepsArrowsVisibleOffHover()=>UiThread.Run(async()=>{
        var w=await Window();w.Left=20000;w.Show();try{w.Navigate("Workers");w.UpdateLayout();await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);var badge=UiThread.Find<Button>(w,"AddRelation_"+I("A"));Keyboard.Focus(badge);UiThread.Click(w,"AddRelation_"+I("A"));UiThread.Click(w,"ModalCancel");await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
            Keyboard.Focus(badge);Assert.True(badge.IsKeyboardFocused);Assert.Null(badge.FocusVisualStyle);Assert.NotEqual(Visibility.Visible,UiThread.Find<Button>(w,"WorkerUp_"+I("A")).Visibility);
            badge.ApplyTemplate();Assert.Equal("#FF2447B8",((Border)badge.Template.FindName("Frame",badge)).BorderBrush.ToString());
            var row=(Grid)((WrapPanel)badge.Parent).Parent;var down=Assert.Single(row.InputBindings.OfType<KeyBinding>(),binding=>binding.Key==Key.Down&&binding.Modifiers==ModifierKeys.Alt);down.Command.Execute(null);Assert.Equal("2",UiThread.Find<TextBlock>(w,"WorkerOrder_"+I("A")).Text);Assert.True(await w.Session.SaveAsync());Assert.Equal(I("A"),w.Session.Positions.QueueNext[I("week")]);
        }finally{w.Close();}
    });
    [Fact]public Task SavedToastExpiresInThreeSecondsWithoutFixedStatusOrDataPath()=>UiThread.Run(async()=>{
        var w=await Window();w.Left=20000;w.Show();try{
            Assert.Null(w.FindName("DataPath"));Assert.Null(w.FindName("SaveState"));Assert.Null(w.FindName("Status"));
            var toast=UiThread.Find<Border>(w,"AppToast");
            var expired=new TaskCompletionSource<TimeSpan>(TaskCreationOptions.RunContinuationsAsynchronously);
            var watch=Stopwatch.StartNew();
            toast.IsVisibleChanged+=(_,e)=>{if(e.NewValue is false)expired.TrySetResult(watch.Elapsed);};
            w.Session.Inform("시험용 저장 완료");
            Assert.True(toast.IsVisible);
            Assert.Equal("시험용 저장 완료",UiThread.Find<TextBlock>(w,"ToastText").Text);
            // Capture the UI event itself, even if the awaiting continuation runs after the timer.
            var elapsed=await expired.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.True(elapsed>=TimeSpan.FromMilliseconds(2800),$"Toast expired after {elapsed.TotalMilliseconds:F0} ms.");
            Assert.Equal(Visibility.Collapsed,toast.Visibility);
            Assert.DoesNotContain("이 PC에 안전하게 저장",VisibleText(w));Assert.DoesNotContain("저장 위치:",VisibleText(w));
        }finally{w.Close();}
    });
    [Fact]public Task FairnessRowsUseNamesAndCountsInsteadOfIdsOrComparisons()=>UiThread.Run(async()=>{
        var s=Basic(2) with {Workers=Basic(2).Workers.Select((p,i)=>p with {Name=i==0?"가상A":"가상B"}).ToArray(),ShiftTypes=[Shift("주간",8,"07:00","15:00"),Shift("야간",8,"23:00","07:00")],Tracks=[],AllowMultipleShiftsPerDay=true,MaxShiftsPerDay=2,Mode=ScheduleMode.Fairness,FairnessCriteriaInitialized=true,Fairness=new(new(true,1),new(false,1),new(true,1),new(false,480)),DayClasses=Enum.GetValues<DayClass>().Select(c=>new DayClassConfig(c,true)).ToArray(),Rules=[Rule(RuleKind.Fairness)]};
        var w=await Window(s,EmptyPositions);try{
            var cells=Enumerable.Range(1,31).Select(day=>new RosterCell(D(day),I("A"),I("주간"),null,CellState.Shift,CellOrigin.Generated)).Concat(Enumerable.Range(1,30).Select(day=>new RosterCell(D(day),I("B"),I("주간"),null,CellState.Shift,CellOrigin.Generated))).Concat(new[]{new RosterCell(D(1),I("A"),I("야간"),null,CellState.Shift,CellOrigin.Generated),new RosterCell(D(2),I("A"),I("야간"),null,CellState.Shift,CellOrigin.Generated)}).ToArray();
            await new JsonStore(w.Session.Root).SaveAsync("drafts/2026-12.json",new DraftRoster("2026-12",cells,new(s,EmptyPositions,[],42,new([],[])),EmptyPositions,[],[],new(OutputLayout.Calendar,PaperKind.A4,PageOrientation.Landscape,null,new Dictionary<string,string>())));
            await w.Roster.OpenMonthAsync("2026-12");w.Navigate("Roster");await ((SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content).Ready;
            var rows=Logical(w).OfType<Button>().Where(b=>AutomationProperties.GetAutomationId(b).StartsWith("Violation_FAIRNESS_",StringComparison.Ordinal)).ToArray();Assert.Equal(2,rows.Length);
            Assert.Contains(rows,b=>Equals(b.Content,"이번 달 · 근무 횟수 차이 3회: 가상A 33회 · 가상B 30회"));Assert.Contains(rows,b=>Equals(b.Content,"이번 달 · 야간 근무 횟수 차이 2회: 가상A 2회 · 가상B 0회"));Assert.All(rows,b=>Assert.Equal(HorizontalAlignment.Left,b.HorizontalContentAlignment));
            Assert.DoesNotMatch(@"[0-9a-f]{8}-[0-9a-f-]{27,}|\[[0-9a-f]{16}\]|[<>]",string.Join(" ",rows.Select(b=>b.Content)));
            Assert.Equal("근무 횟수",UiThread.Find<TextBlock>(w,"NoticeGroup_Fairness").Text);
            string? confirmation=null;w.Roster.Confirm=message=>{confirmation=message;return false;};await w.Roster.ConfirmAsync();Assert.NotNull(confirmation);Assert.DoesNotMatch(@"[0-9a-f]{8}-[0-9a-f-]{27,}|\[[0-9a-f]{16}\]|[<>]",confirmation);
        }finally{w.Close();}
    });
    [Fact]public Task NewSettingsBannerRegeneratesOnlyAfterWholeReplacementApproval()=>UiThread.Run(async()=>{
        var w=await Window();w.Show();try{await Create(w.Roster,OwnPositions);var first=w.Roster.Draft!.Cells.Single(c=>c.Date==D(1));Assert.True(await w.Roster.EditAsync(first,first with {WorkerId=I("B")}));var before=JsonSerializer.Serialize(w.Roster.Draft.Cells);
            Assert.True(w.Session.Change(w.Session.Current with {Workers=w.Session.Current.Workers.Select(p=>p.Id==I("A")?p with {Name="가상새A"}:p).ToArray()}));Assert.True(await w.Session.SaveAsync());
            Assert.True(await w.Roster.OpenMonthAsync("2026-12"));
            w.Navigate("Roster");var page=(SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content;await page.Ready;
            w.UpdateLayout();var button=UiThread.Find<Button>(w,"RegenerateWithCurrentSettings");
            Assert.True(button.IsVisible&&button.ActualHeight>0&&PresentationSource.FromVisual(button) is not null);
            InputPolishTests.Capture(w,"QaSettingsBanner");
            Assert.Contains("근무 설정이 변경됐습니다",VisibleText(w));Assert.Contains("현재 근무표에는 이전 설정이 적용돼 있습니다.",VisibleText(w));
            string? asked=null;w.Roster.Confirm=message=>{asked=message;return false;};UiThread.Click(w,"RegenerateWithCurrentSettings");await page.LastOperation;Assert.Contains("수동 수정",asked);Assert.Contains("모든 칸",asked);Assert.Equal(before,JsonSerializer.Serialize(w.Roster.Draft!.Cells));
            w.Roster.Confirm=_=>true;UiThread.Click(w,"RegenerateWithCurrentSettings");await page.LastOperation;Assert.DoesNotContain(w.Roster.Draft!.Cells,c=>c.Origin==CellOrigin.Manual);Assert.Equal(I("A"),w.Roster.Draft.Cells.Single(c=>c.Date==D(1)).WorkerId);Assert.Equal("가상새A",w.Roster.Draft.Snapshot.Settings.Workers.Single(p=>p.Id==I("A")).Name);
        }finally{w.Close();}
    });
    [Fact]public Task AYearBoundaryOverlapNavigatesToTheCurrentCell()=>UiThread.Run(async()=>{
        var settings=Basic(3) with {ShiftTypes=[Shift("가상 야간",8,"23:00","07:00"),Shift("가상 주간",8,"06:00","14:00")],Tracks=[],Rules=[]};
        var w=await Window(settings,EmptyPositions);w.Show();
        try
        {
            var store=new JsonStore(w.Session.Root);
            await store.SaveAsync("confirmed/2026-12.json",Confirm(settings,new RosterView([Cell(31,"A","가상 야간")])));
            var current=Cell(1,"A","가상 주간") with {Date=new(2027,1,1)};
            var draft=new DraftRoster("2027-01",[current],new(settings,EmptyPositions,[],42,new([],[])),EmptyPositions,[],[],
                new(OutputLayout.Calendar,PaperKind.A4,PageOrientation.Landscape,null,new Dictionary<string,string>()));
            await store.SaveAsync("drafts/2027-01.json",draft);
            Assert.True(await w.Roster.OpenMonthAsync("2027-01"));
            w.Navigate("Roster");await ((SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content).Ready;
            var evaluation=Assert.Single(w.Roster.Evaluation!.Violations,v=>v.RuleId=="TIME_OVERLAP");
            Assert.Equal(new[]{D(31),new DateOnly(2027,1,1)},evaluation.Dates);
            var expander=Assert.Single(Logical(w).OfType<Expander>(),e=>e.Header.ToString()!.StartsWith("확인할 항목"));
            expander.IsExpanded=true;w.UpdateLayout();
            var notice=Assert.Single(Logical(w).OfType<Button>(),b=>AutomationProperties.GetAutomationId(b).StartsWith("Violation_TIME_OVERLAP_"));
            notice.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.True(UiThread.Find<FrameworkElement>(w,"RosterDate_2027-01-01").IsKeyboardFocused);
            Assert.Equal(I("A"),UiThread.Find<ComboBox>(w,"EditWorker").SelectedValue);
            Assert.Contains("12월 31일",notice.Content.ToString());
            Assert.Contains("1월 1일",notice.Content.ToString());
            InputPolishTests.Capture(w,"QaYearBoundaryOverlap");
        }
        finally{w.Close();}
    });
    [Fact]public Task NoticeDateNavigatesWithoutChangingCells()=>UiThread.Run(async()=>{
        var w=await Window();w.Show();try{await Create(w.Roster,OwnPositions);Assert.True(w.Session.Change(w.Session.Current with {Workers=w.Session.Current.Workers.Select(p=>p.Id==I("B")?p with {UnavailableDates=[D(2)]}:p).ToArray(),Rules=[Rule(RuleKind.Unavailable,severity:Severity.Required)]}));Assert.True(await w.Session.SaveAsync());Assert.True(await w.Roster.ApplyCurrentSettingsAsync());var cells=JsonSerializer.Serialize(w.Roster.Draft!.Cells);
            w.Navigate("Roster");await ((SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content).Ready;w.UpdateLayout();UiThread.Click(w,"Violation_UNAVAILABLE_2026-12-02");Assert.True(UiThread.Find<FrameworkElement>(w,"RosterDate_2026-12-02").IsKeyboardFocused);Assert.Equal(cells,JsonSerializer.Serialize(w.Roster.Draft.Cells));
        }finally{w.Close();}
    });
    [Fact]public Task ExportToastOffersOpenWithoutShowingThePrivatePath()=>UiThread.Run(async()=>{
        var w=await Window();try{await Create(w.Roster,OwnPositions);w.Navigate("Roster");var page=(SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content;await page.Ready;var path=Path.Combine(w.Session.Root,"가상-내보내기.xlsx");page.SelectExcelPath=()=>path;string? opened=null;w.OpenExport=file=>opened=file;UiThread.Click(w,"ExcelRoster");await page.LastOperation;Assert.DoesNotContain(w.Session.Root,UiThread.Find<TextBlock>(w,"ToastText").Text);Assert.Equal(Visibility.Visible,UiThread.Find<Button>(w,"ToastOpen").Visibility);UiThread.Click(w,"ToastOpen");Assert.Equal(path,opened);
        }finally{w.Close();}
    });
    private static IEnumerable<DependencyObject> Logical(DependencyObject root){yield return root;foreach(var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())foreach(var value in Logical(child))yield return value;}
    private static string VisibleText(DependencyObject root)=>string.Join(" ",Logical(root).OfType<TextBlock>().Where(t=>t.Visibility==Visibility.Visible).Select(t=>t.Text));
}
