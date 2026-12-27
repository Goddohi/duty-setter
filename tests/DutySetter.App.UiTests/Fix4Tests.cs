using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Text.Json;
using DutySetter.App.Simple;
using DutySetter.App.ViewModels;
using DutySetter.Engine;
using DutySetter.Engine.Carry;
using DutySetter.Storage;
using static DutySetter.App.UiTests.Step5Fixtures;
using static DutySetter.App.UiTests.Fix3Tests;

namespace DutySetter.App.UiTests;

public class Fix4Tests
{
    private const string Nov="2026-11", Dec="2026-12";
    private static readonly DateOnly Last=new(2026,11,30);
    private static readonly string Night=I("sat"), Day=I("week");

    internal static async Task<RosterViewModel> Second(SettingsViewModel session)
    {
        var other=new SettingsViewModel(session.Root);
        await other.LoadAsync();
        return new(other){Confirm=_=>true};
    }

    // Pump the same dispatcher while the synchronous approval dialog is open.
    internal static bool DuringConfirmation(Task<bool> operation)
    {
        if(!operation.IsCompleted)
        {
            var frame=new DispatcherFrame();
            operation.GetAwaiter().OnCompleted(()=>frame.Continue=false);
            Dispatcher.PushFrame(frame);
        }
        Assert.True(operation.GetAwaiter().GetResult());
        return true;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ConfirmRejectsEditedOrDeletedDraft(bool delete) => UiThread.Run(async () =>
    {
        var session=await Session(Boundary(),Starts);
        var first=new RosterViewModel(session);
        await Create(first,Starts,Nov);
        var second=await Second(session);
        Assert.True(await second.OpenMonthAsync(Nov));
        var cell=Assert.Single(second.Draft!.Cells);
        Assert.Equal(I("A"),cell.WorkerId);
        first.Confirm=_=>DuringConfirmation(delete
            ? second.DeleteMonthAsync(_=>Task.FromResult(true))
            : second.EditAsync(cell,cell with { WorkerId=I("B") }));
        Assert.False(await first.ConfirmAsync());
        Assert.Contains("다시",first.Message);
        Assert.False(File.Exists(Path.Combine(session.Root,"confirmed",Nov+".json")));
        Assert.False(File.Exists(Path.Combine(session.Root,"maintenance","recalculate.json")));
        if(delete)Assert.True(await second.UndoDeletionAsync());
        Assert.True(await first.OpenMonthAsync(Nov));
        Assert.Equal(I(delete?"A":"B"),Assert.Single(first.Draft!.Cells).WorkerId);
    });

    [Fact]
    public Task StaleUnconfirmPreservesAnotherWindowsDraft() => UiThread.Run(async () =>
    {
        var session=await Session(Boundary(),Starts);
        var first=new RosterViewModel(session){Confirm=_=>true};
        await Create(first,Starts,Nov);
        Assert.True(await first.ConfirmAsync());
        var second=await Second(session);
        Assert.True(await second.OpenMonthAsync(Nov));
        Assert.True(await second.UnconfirmAsync());
        var cell=Assert.Single(second.Draft!.Cells);
        Assert.True(await second.EditAsync(cell,cell with { WorkerId=I("B") }));
        var path=Path.Combine(session.Root,"drafts",Nov+".json");
        var bytes=File.ReadAllBytes(path);
        Assert.False(await first.UnconfirmAsync());
        Assert.Equal(bytes,File.ReadAllBytes(path));
    });

    [Fact]
    public Task CurrentApprovalReevaluatesLatestPriorAndLedger() => UiThread.Run(async () =>
    {
        var session=await Session(Boundary() with { Carry=CarryMode.Equalize },Starts);
        var december=new RosterViewModel(session);
        await Create(december,Starts);
        Assert.Empty(december.Evaluation!.Violations);
        var november=await Second(session);
        await Create(november,Starts,Nov);
        Assert.True(await november.ConfirmAsync());
        var paths=new[]{Path.Combine(session.Root,"drafts",Dec+".json"),Path.Combine(session.Root,"confirmed",Nov+".json")};
        var bytes=paths.Select(File.ReadAllBytes).ToArray();
        string? message=null;
        december.Confirm=m=>{message=m;return false;};
        Assert.False(await december.ConfirmAsync());
        Assert.Equal(bytes[0],File.ReadAllBytes(paths[0]));
        Assert.Equal(bytes[1],File.ReadAllBytes(paths[1]));
        Assert.Contains("가상A",message);
        Assert.Contains("12월 1일",message);
        Assert.Contains("근무 구간 후 휴무 1일",message);
        december.Confirm=m=>{Assert.Equal(message,m);return true;};
        Assert.True(await december.ConfirmAsync());
        var warning=Assert.Single(december.RetainedViolations);
        Assert.Equal(Severity.Required,warning.Severity);
        Assert.Single(december.Confirmed!.Snapshot.OpeningBaselines);
        Assert.Equal(warning,Assert.Single(december.Evaluation!.Violations));
        Assert.True(await december.OpenMonthAsync(Dec));
        Assert.Equal(JsonSerializer.Serialize(warning),JsonSerializer.Serialize(Assert.Single(december.Evaluation!.Violations)));
        Assert.Equal(JsonSerializer.Serialize(warning),JsonSerializer.Serialize(Assert.Single(december.RetainedViolations)));
    });

    [Fact]
    public Task UndoWithNewDecemberConfirmationMustNotRestoreStaleNovember() => UiThread.Run(async () =>
    {
        var session=await Session(Boundary() with {Carry=CarryMode.Equalize},Starts);
        var november=new RosterViewModel(session){Confirm=_=>true};
        await Create(november,Starts,Nov);
        Assert.True(await november.ConfirmAsync());
        Assert.True(await november.DeleteMonthAsync(_=>Task.FromResult(true)));
        var december=await Second(session);
        await Create(december,Starts);
        Assert.True(await december.ConfirmAsync());
        var path=Path.Combine(session.Root,"confirmed",Dec+".json");
        var bytes=File.ReadAllBytes(path);
        Assert.False(await november.UndoDeletionAsync());
        Assert.Contains("확정",november.Message);
        Assert.False(File.Exists(Path.Combine(session.Root,"confirmed",Nov+".json")));
        Assert.False(File.Exists(Path.Combine(session.Root,"drafts",Nov+".json")));
        Assert.Equal(bytes,File.ReadAllBytes(path));
        Assert.True(await december.OpenMonthAsync(Dec));
        Assert.Empty(december.Evaluation!.Violations);
        Assert.Empty(december.Draft!.Snapshot.OpeningBaselines);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task GenerationRefreshesNextConfirmation(bool remove) => UiThread.Run(async () =>
    {
        var session=await Session(Boundary(),Starts);
        var first=new RosterViewModel(session);
        var other=await Second(session);
        await Create(other,Starts);
        if(remove)Assert.True(await other.ConfirmAsync());
        Assert.True(await first.OpenMonthAsync(Nov));
        Assert.True(remove?await other.UnconfirmAsync():await other.ConfirmAsync());
        Assert.True(await first.RefreshForGenerationAsync());
        Assert.True(await first.GenerateAsync(thisRun:Starts),first.Message);
        Assert.Equal(I(remove?"A":"B"),Assert.Single(first.Draft!.Cells).WorkerId);
        Assert.Equal(!remove,first.History.Any(h=>h.YearMonth==Dec));
    });

    [Fact]
    public Task FirstBoundaryAdjustmentExplainsNextMonthEvenAfterReopen() => UiThread.Run(async () =>
    {
        var w=await Window(Boundary(),Starts);
        try
        {
            await Create(w.Roster,Starts);
            Assert.True(await w.Roster.ConfirmAsync());
            await Create(w.Roster,Starts,Nov);
            Assert.Equal(CellOrigin.Adjusted,Assert.Single(w.Roster.Draft!.Cells).Origin);
            await Show(w);
            void Check()
            {
                var notice=UiThread.Find<TextBlock>(w,"StartTurnNotice").Text;
                Assert.Contains("다음 달",notice);
                Assert.Contains("휴식",notice);
                Assert.Contains("가상A",notice);
                Assert.Contains("가상B",notice);
                Assert.DoesNotContain("다릅니다",notice);
            }
            Check();
            Assert.True(await w.Roster.OpenMonthAsync(Nov));
            Check();
            var cell=Assert.Single(w.Roster.Draft!.Cells);
            Assert.True(await w.Roster.EditAsync(cell,cell with { WorkerId=I("C") }));
            Assert.Contains("다릅니다",UiThread.Find<TextBlock>(w,"StartTurnNotice").Text);
        }
        finally {w.Close();}
    });

    private static Settings Leave()
    {
        var s=Boundary();
        return s with
        {
            Workers=s.Workers.Select((w,i)=>w with {UnavailableDates=i<3?[Last]:[],
                EmploymentEnd=i==0?Last:null}).ToArray(),
            Tracks=s.Tracks.Select(t=>t with {LeaveTurnPolicy=LeaveTurnPolicy.ReturnFirst}).ToArray(),
            Rules=[Rule(RuleKind.Unavailable,severity:Severity.Required)]
        };
    }

    [Fact]
    public Task LastDayLeaveDoesNotPromisePriorityAfterRetirement() => UiThread.Run(async () =>
    {
        var session=await Session(Leave(),Starts);
        var vm=new RosterViewModel(session);
        await Create(vm,Starts,Nov);
        var cell=Assert.Single(vm.Draft!.Cells);
        Assert.Equal(I("D"),cell.WorkerId);
        Assert.True(await vm.EditAsync(cell,cell with {WorkerId=I("F")}));
        string? prompt=null;
        vm.Confirm=m=>{prompt=m;return true;};
        Assert.True(await vm.GenerateAsync(true,Starts));
        Assert.Contains("우선 배정",prompt);
        Assert.DoesNotContain("가상A",prompt);
        Assert.Contains("가상B, 가상C",prompt);
        Assert.Equal(new[]{I("B"),I("C")},vm.Draft!.EndPositions.QueueDeferred[Night].Select(t=>t.WorkerId));
        Assert.True(await vm.ConfirmAsync());
        Assert.True(await vm.OpenMonthAsync(Dec));
        Assert.Equal(new[]{I("B"),I("C")},vm.Positions!.QueueDeferred[Night].Select(t=>t.WorkerId));
        Assert.True(await vm.GenerateAsync(thisRun:vm.Positions));
        Assert.DoesNotContain(vm.Draft!.Cells,c=>c.WorkerId==I("A"));
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RecoveryChecksCurrentRosterAndKeepsFifo(bool archived)
    {
        var s=Leave();
        var original=s with {Workers=s.Workers.Select(w=>w with {EmploymentEnd=null}).ToArray()};
        var draft=Assert.IsType<DraftRoster>(Generator.Generate(new(Nov,original,Starts)).Draft);
        var confirmed=new ConfirmedRoster(Nov,draft.Cells,draft.Snapshot,draft.EndPositions,draft.Baselines,draft.TurnEvents,[],draft.Output);
        var now=archived?original with {Workers=original.Workers.Select((w,i)=>i==0?w with {Archived=true}:w).ToArray()}:s;
        var result=QueueStateRecovery.Recover(Dec,now,[confirmed]);
        Assert.Equal(new[]{I("B"),I("C")},result.Suggested.QueueDeferred[Night].Select(t=>t.WorkerId));
    }

    [Fact]
    public Task LegacyCursorWithSameEffectiveTurnDoesNotPrompt() => UiThread.Run(async () =>
    {
        var s=Six();
        s=s with
        {
            Workers=s.Workers.Select(w=>w.Id==I("C")?w with {EmploymentEnd=Last}:w).ToArray(),
            DateExceptions=Enumerable.Range(3,29).Select(d=>new DateException(D(d),DateExceptionKind.Off,[],[])).ToArray()
        };
        var session=await Session(s,Starts);
        var vm=new RosterViewModel(session);
        await Create(vm,Starts);
        var d=vm.Draft!;
        Assert.Equal(I("D"),d.EndPositions.QueueNext[Day]);
        var legacy=d with { EndPositions=d.EndPositions with {QueueNext=new Dictionary<string,string>(d.EndPositions.QueueNext){[Day]=I("C")}}};
        await new JsonStore(session.Root).SaveAsync("drafts/2026-12.json",legacy);
        Assert.True(await vm.OpenMonthAsync(Dec));
        string? prompt=null;
        vm.Confirm=m=>{prompt=m;return false;};
        var result=await vm.GenerateAsync(true,Starts);
        Assert.Null(prompt);
        Assert.True(result);
        Assert.Equal(I("D"),vm.Draft!.EndPositions.QueueNext[Day]);
    });

    internal static IEnumerable<DependencyObject> Tree(DependencyObject root) =>
        LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>().SelectMany(c=>Tree(c).Prepend(c));

    [Fact]
    public Task MonthButtonsNeverShowProgressOrShiftTheCalendar() => UiThread.Run(async () =>
    {
        var s=Basic(7);
        s=s with { Workers=s.Workers.Select(p=>p with {Name="가상"+p.Name}).ToArray() };
        var mapped=SimpleSettingsMapper.Write(s,EmptyPositions,[SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Three),
            SimpleSettingsMapper.Preset(SimpleDay.Saturday,ShiftPreset.Two),SimpleSettingsMapper.Preset(SimpleDay.Holiday,ShiftPreset.Two)],new(false,false,false));
        var w=await Window(mapped.Settings,mapped.Positions);
        w.Width=1280;w.Height=820;w.Show();
        try
        {
            foreach(var month in new[]{"2027-01","2027-02","2027-03"})
            {
                await Create(w.Roster,mapped.Positions,month);
                Assert.True(await w.Roster.ConfirmAsync());
            }
            Assert.True(await w.Roster.OpenMonthAsync("2027-02"));
            var page=await Show(w);
            var bar=Tree(page).OfType<ProgressBar>().Single(b=>b.IsIndeterminate && b.Height==4);
            var card=UiThread.Find<Button>(page,"ChangeNextPositions");
            var calendar=UiThread.Find<ScrollViewer>(page,"CalendarScroll");
            double Y(FrameworkElement control)=>control.TranslatePoint(new Point(),page).Y;
            double cardY=Y(card),calendarY=Y(calendar);
            bool flashed=false;
            bar.IsVisibleChanged+=(_,_)=>flashed|=bar.IsVisible;
            foreach(var button in new[]{"NextMonth","PreviousMonth","PreviousMonth","NextMonth","NextMonth","NextMonth"})
            {
                var before=w.Roster.YearMonth;
                var oldCard=UiThread.Find<Button>(page,"ChangeNextPositions");
                var oldCalendar=UiThread.Find<ScrollViewer>(page,"CalendarScroll");
                UiThread.Click(w,button);
                Assert.True(page.IsBusy);
                Assert.False(UiThread.Find<Button>(w,"NextMonth").IsEnabled);
                Assert.False(UiThread.Find<Button>(w,"PreviousMonth").IsEnabled);
                w.UpdateLayout();
                if(before==w.Roster.YearMonth)
                {
                    Assert.Equal(cardY,Y(oldCard));
                    Assert.Equal(calendarY,Y(oldCalendar));
                }
                await page.LastOperation;
                w.UpdateLayout();
                Assert.True(UiThread.Find<Button>(w,button).IsEnabled);
            }
            Assert.False(flashed);
            Assert.Equal("2027-04",w.Roster.YearMonth);
            Assert.Null(w.Roster.Draft);
            Assert.Contains("시작 차례를 확인한 뒤 만들어 주세요",UiThread.Find<TextBlock>(w,"ToastText").Text);
        }
        finally {w.Close();}
    });

    [Fact]
    public Task RealGenerationStillShowsProgressAndCancels() => UiThread.Run(async () =>
    {
        var w=await Window(Six(),Starts);
        w.Show();
        try
        {
            await Create(w.Roster,Starts);
            var page=await Show(w);
            w.Roster.GenerateOperation=(_,_,ct)=>{ct.WaitHandle.WaitOne(TimeSpan.FromSeconds(5));ct.ThrowIfCancellationRequested();throw new TimeoutException();};
            UiThread.Click(w,"GenerateRoster");
            for(int n=0;n<150&&!w.Roster.Generating&&!page.LastOperation.IsCompleted;n++)await Task.Delay(10);
            Assert.True(w.Roster.Generating);
            Assert.True(Tree(page).OfType<ProgressBar>().Single().IsVisible);
            Assert.True(UiThread.Find<Button>(w,"CancelGeneration").IsVisible);
            UiThread.Click(w,"CancelGeneration");
            await page.LastOperation;
            Assert.False(w.Roster.Generating);
            Assert.False(Tree(page).OfType<ProgressBar>().Single().IsVisible);
        }
        finally {w.Close();}
    });
}
