using System.Diagnostics;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DutySetter.App.Simple;
using DutySetter.App.ViewModels;
using DutySetter.Domain.Rules;
using DutySetter.Engine.Ports;
using DutySetter.Storage;
using Xunit.Abstractions;
using static DutySetter.App.UiTests.Step5Fixtures;
namespace DutySetter.App.UiTests;
public class RestoredSimpleFlowTests(ITestOutputHelper output)
{
    private static SimpleRosterPage Page(MainWindow w)=>(SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content;
    [Fact] public Task T21_DefaultSeedFixedVectorAndNewResultThroughRoster()=>UiThread.Run(async()=>{
        var w=await Window(Own() with {SettingsVersion=0});try{w.Navigate("Roster");var page=Page(w);await page.Ready;UiThread.Click(w,"GenerateRoster");await page.LastOperation;Assert.Equal(-22249576,w.Roster.Draft!.Snapshot.Seed);
            UiThread.Click(w,"GenerateRoster");await page.LastOperation;Assert.Equal(-22249575,w.Roster.Draft!.Snapshot.Seed);var reload=new RosterViewModel(w.Session);Assert.True(await reload.OpenMonthAsync("2026-12"));Assert.Equal(-22249575,reload.Draft!.Snapshot.Seed);
        }finally{w.Close();}
    });
    [Fact] public Task T29_ApplyCurrentSettingsIsExplicitAndKeepsEveryCell()=>UiThread.Run(async()=>{
        var w=await Window();try{await Create(w.Roster,OwnPositions);var cells=JsonSerializer.Serialize(w.Roster.Draft!.Cells);Assert.True(w.Session.Change(w.Session.Current with {Workers=w.Session.Current.Workers.Select(x=>x.Name=="A"?x with {Name="새 이름",UnavailableDates=[D(1)]}:x).ToArray(),Rules=[Rule(RuleKind.Unavailable)]}));Assert.True(await w.Session.SaveAsync());
            w.Navigate("Roster");var page=Page(w);await page.Ready;Assert.Equal("A",w.Roster.Draft.Snapshot.Settings.Workers[0].Name);Assert.True(await w.Roster.ApplyCurrentSettingsAsync());Assert.Equal(cells,JsonSerializer.Serialize(w.Roster.Draft.Cells));Assert.Equal("새 이름",w.Roster.Draft.Snapshot.Settings.Workers[0].Name);Assert.Single(w.Roster.Evaluation!.Violations);
        }finally{w.Close();}
    });
    [Fact] public Task T25_ModeReturnShowsLastSequentialCAndNeedsApproval()=>UiThread.Run(async()=>{
        var w=await Window();try{await Create(w.Roster,OwnPositions);Assert.True(await w.Roster.ConfirmAsync());Assert.True(w.Session.SetMode(ScheduleMode.Fairness));Assert.True(await w.Session.SaveAsync());await Create(w.Roster,EmptyPositions,"2027-01");Assert.True(await w.Roster.ConfirmAsync());Assert.True(w.Session.SetMode(ScheduleMode.Sequential));Assert.True(await w.Session.SaveAsync());Assert.True(await w.Roster.OpenMonthAsync("2027-02"));
            w.Navigate("Roster");var page=Page(w);await page.Ready;Assert.False(w.Roster.PositionsConfirmed);Assert.Equal(I("C"),w.Roster.Positions!.QueueNext[I("week")]);Assert.Contains("평일 · C부터",UiThread.Find<TextBlock>(w,"RecoverySummary").Text);
            UiThread.Click(w,"GenerateRoster");await MonthlyQueueUiTests.WaitForDialog(w,page);UiThread.Click(w,"ModalCancel");await page.LastOperation;Assert.Null(w.Roster.Draft);Assert.False(w.Roster.PositionsConfirmed);
            UiThread.Click(w,"GenerateRoster");await MonthlyQueueUiTests.WaitForDialog(w,page);Assert.Equal(I("C"),UiThread.Find<ComboBox>(w,"RecoveryNext_"+I("week")).SelectedValue);
            UiThread.Click(w,"SaveRecoveryPositions");await page.LastOperation;Assert.Contains(w.Roster.Draft!.Cells,c=>c.Date==new DateOnly(2027,2,1)&&c.WorkerId==I("C"));
        }finally{w.Close();}
    });
    [Fact] public Task T44_MissingDeferredStateShowsBDateAndRequiresApproval()=>UiThread.Run(async()=>{
        var s=SingleQueue() with {Tracks=[SingleQueue().Tracks[0] with {LeaveTurnPolicy=LeaveTurnPolicy.ReturnFirst}],Rules=[Rule(RuleKind.Unavailable,severity:Severity.Required)],Workers=SingleQueue().Workers.Select(w=>w.Name=="B"?w with {UnavailableDates=[D(31)]}:w).ToArray(),DateExceptions=Enumerable.Range(1,30).Select(d=>new DateException(D(d),DateExceptionKind.Off,[],[])).ToArray()};
        var p=EmptyPositions with {QueueNext=new Dictionary<string,string>{{I("week"),I("B")}}};var w=await Window(s,p);try{await Create(w.Roster,p);Assert.True(await w.Roster.ConfirmAsync());var store=new JsonStore(w.Session.Root);var december=w.Roster.Confirmed!;await store.SaveAsync("confirmed/2026-12.json",december with {EndPositions=december.EndPositions with {QueueDeferred=new Dictionary<string,IReadOnlyList<DeferredTurn>>()}});Assert.True(w.Session.Change(w.Session.Current with {DateExceptions=[]}));Assert.True(await w.Session.SaveAsync());Assert.True(await w.Roster.OpenMonthAsync("2027-01"));
            w.Navigate("Roster");var page=Page(w);await page.Ready;Assert.False(w.Roster.PositionsConfirmed);var summary=UiThread.Find<TextBlock>(w,"RecoverySummary").Text;Assert.Contains("B",summary);Assert.Contains("2026-12-31",summary);
            UiThread.Click(w,"GenerateRoster");await MonthlyQueueUiTests.WaitForDialog(w,page);UiThread.Click(w,"ModalCancel");await page.LastOperation;Assert.Null(w.Roster.Draft);
            UiThread.Click(w,"GenerateRoster");await MonthlyQueueUiTests.WaitForDialog(w,page);
            Assert.Equal("지난달 빠진 차례 1건: B (2026-12-31, 휴가·근무 불가) — 근무할 수 있는 날 먼저 배정합니다.",UiThread.Find<TextBlock>(w,"RecoveryDebt_"+I("week")).Text);
            UiThread.Click(w,"SaveRecoveryPositions");await page.LastOperation;Assert.Contains(w.Roster.Draft!.Cells,c=>c.Date==new DateOnly(2027,1,4)&&c.WorkerId==I("B")&&c.FulfillsDeferredTurn);Assert.Equal(I("A"),w.Roster.Draft.Cells.Single(c=>c.Date==new DateOnly(2027,1,5)).WorkerId);
        }finally{w.Close();}
    });
    [Fact] public Task T31_DispatcherUnder200msAndCancelUnderOneSecondThroughRoster()=>UiThread.Run(async()=>{
        var w=await Window(Large(),EmptyPositions);try{w.Roster.Budget=new(Nodes:10);await Create(w.Roster,EmptyPositions);var path=Path.Combine(w.Session.Root,"drafts/2026-12.json");var before=await File.ReadAllBytesAsync(path);w.Navigate("Roster");var page=Page(w);await page.Ready;var originalCalendar=UiThread.Find<System.Windows.Controls.Primitives.UniformGrid>(w,"SimpleCalendar");w.Roster.Budget=new(2000000,2000000);
            var gaps=new List<double>();var clock=Stopwatch.StartNew();double last=0;var timer=new DispatcherTimer(DispatcherPriority.Send){Interval=TimeSpan.FromMilliseconds(20)};timer.Tick+=(_,_)=>{double now=clock.Elapsed.TotalMilliseconds;gaps.Add(now-last);last=now;};timer.Start();UiThread.Click(w,"GenerateRoster");while(!w.Roster.Generating&&page.IsBusy)await Task.Delay(1);Assert.True(w.Roster.Generating);await Task.Delay(100);var cancel=Stopwatch.StartNew();UiThread.Click(w,"CancelGeneration");await page.LastOperation;cancel.Stop();timer.Stop();Assert.Equal(GenerationStatus.CANCELLED,w.Roster.Status);Assert.Equal(before,await File.ReadAllBytesAsync(path));Assert.Same(originalCalendar,UiThread.Find<System.Windows.Controls.Primitives.UniformGrid>(w,"SimpleCalendar"));Assert.NotEmpty(gaps);Assert.True(gaps.Max()<200,$"Dispatcher {gaps.Max()}ms");Assert.True(cancel.Elapsed.TotalMilliseconds<1000);output.WriteLine($"Dispatcher max={gaps.Max():F3}ms cancel={cancel.Elapsed.TotalMilliseconds:F3}ms");
        }finally{w.Close();}
    });
    [Fact] public Task AC12_F30EditAndShortageWarningsRenderUnder200ms()=>UiThread.Run(async()=>{
        var w=await Window(Large(),EmptyPositions);w.Show();try{
            var s=w.Session.Current;var cells=new List<RosterCell>();for(int day=1;day<=31;day++){bool weekend=D(day).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday||day==25;int n=0;for(int t=0;t<3;t++)for(int slot=0;slot<(weekend?new[]{4,3,3}:new[]{8,6,4})[t];slot++,n++)cells.Add(new(D(day),s.Workers[(day-1+n)%30].Id,s.ShiftTypes[t].Id,null,CellState.Shift,CellOrigin.Generated));}Assert.Equal(486,cells.Count);
            var store=new JsonStore(w.Session.Root);await store.SaveAsync("drafts/2026-12.json",new DraftRoster("2026-12",cells,new(s,EmptyPositions,[],42,new([],[])),EmptyPositions,[],[],new(OutputLayout.Calendar,PaperKind.A4,PageOrientation.Landscape,null,new Dictionary<string,string>())));Assert.True(await w.Roster.OpenMonthAsync("2026-12"));
            var target=s.Workers[0].Id;Assert.True(w.Session.Change(s with {Workers=s.Workers.Select(x=>x.Id==target?x with {UnavailableDates=x.UnavailableDates.Append(D(2)).Distinct().ToArray()}:x).ToArray(),Rules=s.Rules.Where(r=>r.Kind!=RuleKind.MaxConsecutiveWork).Append(Rule(RuleKind.MaxConsecutiveWork,new MaxConsecutiveParams(1))).ToArray()}));Assert.True(await w.Session.SaveAsync());w.Navigate("Roster");await w.LastNavigation;var page=Page(w);await page.Ready;Assert.True(await w.Roster.ApplyCurrentSettingsAsync());
            var before=w.Roster.Draft!.Cells.Single(c=>c.Date==D(2)&&c.WorkerId==s.Workers[1].Id&&c.ShiftTypeId==s.ShiftTypes[0].Id);UiThread.Click(w,$"2026-12-02_{before.WorkerId}_{before.ShiftTypeId}");UiThread.Find<ComboBox>(w,"EditWorker").SelectedValue=target;
            var unchangedDay=UiThread.Find<Button>(w,$"2026-12-01_{s.Workers[0].Id}_{s.ShiftTypes[0].Id}");var unchangedCell=UiThread.Find<Button>(w,$"2026-12-02_{s.Workers[2].Id}_{s.ShiftTypes[0].Id}");
            await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);var watch=Stopwatch.StartNew();UiThread.Click(w,"ApplyCell");while(!w.Roster.Evaluation!.Violations.Any(v=>v.RuleId=="UNAVAILABLE"&&v.Dates.Contains(D(2))&&v.WorkerIds.Contains(target))&&watch.ElapsedMilliseconds<1000)await Task.Delay(1);await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.Render);watch.Stop();Assert.NotNull(UiThread.Find<Button>(w,"Violation_UNAVAILABLE_2026-12-02"));Assert.True(watch.Elapsed.TotalMilliseconds<200,$"Edit render {watch.Elapsed.TotalMilliseconds}ms");output.WriteLine($"F30 edit rendered={watch.Elapsed.TotalMilliseconds:F3}ms");await page.LastOperation;
            Assert.Same(unchangedDay,UiThread.Find<Button>(w,$"2026-12-01_{s.Workers[0].Id}_{s.ShiftTypes[0].Id}"));Assert.Same(unchangedCell,UiThread.Find<Button>(w,$"2026-12-02_{s.Workers[2].Id}_{s.ShiftTypes[0].Id}"));
            UiThread.Click(w,$"2026-12-02_{target}_{before.ShiftTypeId}");watch.Restart();UiThread.Click(w,"RemoveCell");while(!w.Roster.Evaluation!.Violations.Any(v=>v.RuleId=="DAILY_STAFFING"&&v.Dates.Contains(D(2)))&&watch.ElapsedMilliseconds<1000)await Task.Delay(1);await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.Render);watch.Stop();Assert.NotNull(UiThread.Find<Button>(w,"Violation_DAILY_STAFFING_2026-12-02"));Assert.True(watch.Elapsed.TotalMilliseconds<200,$"Shortage render {watch.Elapsed.TotalMilliseconds}ms");output.WriteLine($"F30 shortage rendered={watch.Elapsed.TotalMilliseconds:F3}ms");await page.LastOperation;
        }finally{w.Close();}
    });
}
