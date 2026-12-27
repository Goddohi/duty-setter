using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using DutySetter.App.Simple;
using DutySetter.Domain.Metrics;
using DutySetter.Engine;
using DutySetter.Storage;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class Fix3Tests
{
    private static readonly DateOnly NovemberEnd = new(2026, 11, 30);
    internal static StartPositions Starts => OwnPositions with
    {
        QueueNext = new Dictionary<string,string> { [I("week")] = I("A"), [I("sat")] = I("A") }
    };

    internal static Settings Six()
    {
        var workers = Basic(6).Workers.Select(w => w with { Name = "가상" + w.Name }).ToArray();
        return Own() with
        {
            Workers = workers,
            Tracks = Own().Tracks.Select(t => t with { QueueWorkerIds = workers.Select(w => w.Id).ToArray() }).ToArray(),
            ShiftTypes = [Shift("weekday") with { Name="주간",ShortLabel="주" }, Shift("saturday",8,"22:00","06:00") with { Name="야간",ShortLabel="야" }]
        };
    }

    internal static Settings Boundary() => Six() with
    {
        DateExceptions = Enumerable.Range(1,29).Select(d=>new DateException(new(2026,11,d),DateExceptionKind.Off,[],[]))
            .Append(new(NovemberEnd, DateExceptionKind.Work, [I("sat")], [])).ToArray(),
        Rules = [Rule(RuleKind.ShiftSpecific,new RestAfterShiftParams(I("saturday"),1),Severity.Required)]
    };

    internal static async Task<SimpleRosterPage> Show(MainWindow w)
    {
        w.Navigate("Roster");
        await w.LastNavigation;
        var page=Assert.IsType<SimpleRosterPage>(((ContentControl)w.FindName("PageHost")).Content);
        await page.Ready;
        await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
        w.UpdateLayout();
        return page;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task EarlierMonthRespectsConfirmedDecember(bool manual) => UiThread.Run(async () =>
    {
        var w=await Window(Boundary(),Starts);
        try
        {
            var vm=w.Roster;
            await Create(vm,Starts);
            Assert.Equal(I("A"),vm.Draft!.Cells.First().WorkerId);
            Assert.True(await vm.ConfirmAsync(),vm.Message);
            var path=Path.Combine(w.Session.Root,"confirmed","2026-12.json");
            var original=File.ReadAllBytes(path);
            await Create(vm,Starts,"2026-11");
            var last=Assert.Single(vm.Draft!.Cells);
            Assert.Equal(NovemberEnd,last.Date);
            if (!manual)
            {
                Assert.NotNull(last.WorkerId);
                Assert.NotEqual(I("A"),last.WorkerId);
                Assert.True(await vm.ConfirmAsync());
                Assert.True(await vm.OpenMonthAsync("2026-12"));
                Assert.DoesNotContain(vm.Evaluation!.Violations,v=>v.Kind==RuleKind.ShiftSpecific);
                return;
            }
            Assert.True(await vm.EditAsync(last,last with { WorkerId=I("A") }));
            string? prompt=null;
            vm.Confirm=m=>{prompt=m;return false;};
            Assert.False(await vm.ConfirmAsync());
            Assert.Equal(original,File.ReadAllBytes(path));
            Assert.False(File.Exists(Path.Combine(w.Session.Root,"confirmed","2026-11.json")));
            Assert.Contains("12월(확정)에 새 경고 1건",prompt);
            Assert.Contains("가상A",prompt);
            Assert.Contains("근무 구간 후 휴무",prompt);
            vm.Confirm=_=>true;
            Assert.True(await vm.ConfirmAsync());
            Assert.True(await vm.OpenMonthAsync("2026-12"));
            Assert.Contains(vm.Evaluation!.Violations,v=>v.Kind==RuleKind.ShiftSpecific);
        }
        finally { w.Close(); }
    });

    [Fact]
    public Task PreviewIncludesNewCumulativeWarningsOnly() => UiThread.Run(async () =>
    {
        var s=Boundary();
        s=s with
        {
            Carry=CarryMode.Equalize,
            DateExceptions=[..s.DateExceptions,..Enumerable.Range(2,30).Select(d=>new DateException(D(d),DateExceptionKind.Off,[],[]))],
            Fairness=new(new(true,1),new(false,1),new(false,1),new(false,480)),
            Rules=[Rule(RuleKind.Fairness),Rule(RuleKind.ShiftSpecific,new AllowedWorkersParams(I("weekday"),[I("B")]))]
        };
        var session=await Session(s,Starts);
        var vm=new ViewModels.RosterViewModel(session){Confirm=_=>true};
        await Create(vm,Starts);
        Assert.Single(vm.Evaluation!.Violations,v=>v.Kind==RuleKind.ShiftSpecific);
        Assert.True(await vm.ConfirmAsync());
        await Create(vm,Starts,"2026-11");
        string? preview=null;
        vm.Confirm=m=>{preview=m;return false;};
        Assert.False(await vm.ConfirmAsync());
        Assert.Contains("12월(확정)에 새 경고 1건",preview);
        Assert.Contains("누적",preview);
        Assert.DoesNotContain("가능자 목록",preview);
    });

    [Fact]
    public Task AnotherWindowCannotInvalidateTheApprovedImpact() => UiThread.Run(async () =>
    {
        var w=await Window(Boundary(),Starts);
        try
        {
            var vm=w.Roster;
            await Create(vm,Starts);
            Assert.True(await vm.ConfirmAsync());
            var december=vm.Confirmed!;
            await Create(vm,Starts,"2026-11");
            var last=Assert.Single(vm.Draft!.Cells);
            var path=Path.Combine(w.Session.Root,"confirmed","2026-12.json");
            var changed=december with
            {
                Cells=[december.Cells.First() with {WorkerId=last.WorkerId},..december.Cells.Skip(1)]
            };
            var bytes=System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(changed,JsonStore.Options);
            vm.Confirm=message=>
            {
                Assert.DoesNotContain("새 경고",message);
                File.WriteAllBytes(path,bytes);
                return true;
            };
            Assert.False(await vm.ConfirmAsync());
            Assert.Equal(bytes,File.ReadAllBytes(path));
            Assert.False(File.Exists(Path.Combine(w.Session.Root,"confirmed","2026-11.json")));
            Assert.Contains("다시",vm.Message);
        }
        finally { w.Close(); }
    });

    [Fact]
    public Task SameSpreadWithAnAddedMonthIsNotANewWarning() => UiThread.Run(async () =>
    {
        var s=Six() with
        {
            Carry=CarryMode.Equalize,
            DateExceptions=[..Enumerable.Range(1,30).Select(d=>new DateException(new(2026,11,d),
                d<=6?DateExceptionKind.Work:DateExceptionKind.Off,d<=6?[I("week")]:[],[])),
                ..Enumerable.Range(3,29).Select(d=>new DateException(D(d),DateExceptionKind.Off,[],[]))],
            Fairness=new(new(true,1),new(false,1),new(false,1),new(false,480)),
            Rules=[Rule(RuleKind.Fairness)]
        };
        var session=await Session(s,Starts);
        var vm=new ViewModels.RosterViewModel(session){Confirm=_=>true};
        await Create(vm,Starts);
        var last=vm.Draft!.Cells.Last();
        Assert.True(await vm.EditAsync(last,last with { WorkerId=I("A") }));
        Assert.Single(vm.Evaluation!.Violations,v=>v.Kind==RuleKind.Fairness);
        Assert.True(await vm.ConfirmAsync());
        await Create(vm,Starts,"2026-11");
        Assert.Equal(6,vm.Draft!.Cells.Select(c=>c.WorkerId).Distinct().Count());
        string? preview=null;
        vm.Confirm=m=>{preview=m;return false;};
        Assert.False(await vm.ConfirmAsync());
        Assert.NotNull(preview);
        Assert.DoesNotContain("새 경고",preview);
    });

    [Fact]
    public Task AutoGenerationExplainsTheActualFirstDayRestSkip() => UiThread.Run(async () =>
    {
        var s=Boundary();
        s=s with
        {
            Mode=ScheduleMode.Fairness,
            Rules=[..s.Rules,Rule(RuleKind.Fairness)],
            Fairness=new(new(true,1),new(false,1),new(false,1),new(false,480)),
            DateExceptions=[..s.DateExceptions,..Enumerable.Range(2,30).Select(d=>new DateException(D(d),DateExceptionKind.Off,[],[]))]
        };
        var w=await Window(s,Starts);
        try
        {
            await Create(w.Roster,Starts,"2026-11");
            Assert.Equal(I("A"),Assert.Single(w.Roster.Draft!.Cells).WorkerId);
            Assert.True(await w.Roster.ConfirmAsync());
            await Create(w.Roster,Starts);
            var first=Assert.Single(w.Roster.Draft!.Cells);
            Assert.NotEqual(I("A"),first.WorkerId);
            Assert.NotNull(first.WorkerId);
            await Show(w);
            var notice=UiThread.Find<TextBlock>(w,"StartTurnNotice").Text;
            Assert.Contains("야간 후 1일 휴식",notice);
            Assert.Contains(s.Workers.Single(w=>w.Id==first.WorkerId).Name,notice);
            Assert.DoesNotContain("다릅니다",notice);
        }
        finally { w.Close(); }
    });

    [Fact]
    public Task RestSkipIsExplainedButManualMismatchStillWarns() => UiThread.Run(async () =>
    {
        var w=await Window(Boundary(),Starts);
        try
        {
            var vm=w.Roster;
            await Create(vm,Starts,"2026-11");
            Assert.True(await vm.ConfirmAsync());
            await Create(vm,Starts);
            var first=vm.Draft!.Cells.First();
            Assert.Equal(I("A"),vm.Draft.Snapshot.OpeningPositions.QueueNext[I("week")]);
            var store=new JsonStore(w.Session.Root);
            // Use the persisted solver result so the explanation must survive reopening.
            await store.SaveAsync("drafts/2026-12.json",vm.Draft with
            {
                Cells=[first with { WorkerId=I("B"), Origin=CellOrigin.Generated },..vm.Draft.Cells.Skip(1)]
            });
            Assert.True(await vm.OpenMonthAsync("2026-12"));
            await Show(w);
            var text=UiThread.Find<TextBlock>(w,"StartTurnNotice").Text;
            Assert.Contains("휴식",text);
            Assert.Contains("가상A",text);
            Assert.Contains("가상B",text);
            Assert.DoesNotContain("다릅니다",text);
            first=vm.Draft!.Cells.First();
            Assert.True(await vm.EditAsync(first,first with {WorkerId=I("C")}));
            Assert.Contains("다릅니다",UiThread.Find<TextBlock>(w,"StartTurnNotice").Text);
        }
        finally { w.Close(); }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FairnessShowsTrackAndPeriod(bool cumulative)
    {
        var s=Six();
        s=s with
        {
            Carry=cumulative?CarryMode.Equalize:CarryMode.Continue,
            Tracks=[s.Tracks[0],s.Tracks[1] with { QueueWorkerIds=[I("A"),I("B")], QueueShiftTypeId=I("weekday") }],
            Fairness=new(new(false,1),new(false,1),new(true,1),new(false,480)),Rules=[Rule(RuleKind.Fairness)]
        };
        var group=FairnessGroupBuilder.Build(s,"2026-12").Single(g=>g.MemberWorkerIds.Count==2);
        var ledger=new FairnessGroupLedger(group.GroupId,group.MemberWorkerIds,"2026-11",
            [new(I("A"),1,1,1,new Dictionary<string,int>{{I("weekday"),1}},8,0)]);
        var draft=new DraftRoster("2026-12",[Cell(5,"A","weekday","sat"),Cell(12,"A","weekday","sat"),
            Cell(1,"B","weekday","week"),Cell(2,"B","weekday","week")],
            new(s,Starts,cumulative?[ledger]:[],42,new([],[])),Starts,[],[],
            new(OutputLayout.Calendar,PaperKind.A4,PageOrientation.Landscape,null,new Dictionary<string,string>()));
        var v=Assert.Single(RosterReview.Evaluate(draft,[]).Evaluation.Violations,
            x=>x.Kind==RuleKind.Fairness&&x.MessageKo.Contains(group.GroupId));
        var message=RosterNoticeFormatter.Message(draft,v);
        Assert.Contains("토요일",message);
        Assert.Contains(cumulative?"누적":"이번 달",message);
        Assert.Contains(cumulative?"가상A 3회":"가상A 2회",message);
        Assert.Contains("가상B 0회",message);
        Assert.DoesNotContain("평일",message);
    }

    private static IEnumerable<DependencyObject> Tree(DependencyObject parent) =>
        LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>().SelectMany(c=>Tree(c).Prepend(c));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task SixPeopleHaveUsableBarsAndWarningViewport(bool expanded) => UiThread.Run(async () =>
    {
        var s=Six();
        s=s with
        {
            Workers=s.Workers.Select((w,i)=>i==0?w with { EmploymentStart=D(2),AvailableDays=[DayOfWeek.Monday,DayOfWeek.Tuesday,DayOfWeek.Wednesday,DayOfWeek.Thursday,DayOfWeek.Friday] }:w).ToArray(),
            Rules=[Rule(RuleKind.ShiftSpecific,new AllowedWorkersParams(I("weekday"),[I("A")]),Severity.Recommended)]
        };
        var w=await Window(s,Starts);
        w.WindowStyle=WindowStyle.None;w.ResizeMode=ResizeMode.NoResize;w.Width=1280;w.Height=820;w.Show();
        try
        {
            await Create(w.Roster,Starts);
            var page=await Show(w);
            Assert.DoesNotContain(Tree(page).OfType<TextBlock>(),t=>t.Text.Contains("첫 담당자가 선택한 시작 차례와 다릅니다"));
            var section=Tree(page).OfType<Expander>().Single(e=>e.Header?.ToString()?.StartsWith("확인할 항목")==true);
            Assert.True(section.IsVisible);
            section.IsExpanded=expanded;
            await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
            w.UpdateLayout();
            await MonthlyRosterActionsTests.Capture(w,expanded?"SixWarnings":"SixCounts");
            var scroll=UiThread.Find<ScrollViewer>(w,"CountsScroll");
            if (expanded)
            {
                var panel=Assert.IsType<ScrollViewer>(section.Content);
                Assert.True(panel.ScrollableHeight>0);
                Assert.True(scroll.ScrollableHeight>0);
                var calendar=UiThread.Find<ScrollViewer>(w,"CalendarScroll");
                Assert.True(panel.ActualHeight<=100 && calendar.ViewportHeight>=305 && scroll.ViewportHeight>=108,
                    $"warnings={panel.ActualHeight}, calendar={calendar.ViewportHeight}, counts={scroll.ViewportHeight}");
            }
            else
            {
                foreach(var person in s.Workers)
                {
                    var total=UiThread.Find<TextBlock>(w,"Count_"+person.Id);
                    var row=Assert.IsType<Grid>(total.Parent);
                    var bar=row.Children.OfType<Border>().Single(b=>b.Child is Border);
                    Assert.True(bar.ActualWidth>=44 && ((Border)bar.Child).ActualWidth>=14,$"track={bar.ActualWidth}, fill={((Border)bar.Child).ActualWidth}");
                }
            }
        }
        finally { w.Close(); }
    });

    [Fact]
    public Task DeletedRosterSurvivesResavesAndCanUndoWithoutOverwriting() => UiThread.Run(async () =>
    {
        var w=await Window(Six(),Starts);
        try
        {
            var vm=w.Roster;
            await Create(vm,Starts);
            Assert.True(await vm.ConfirmAsync());
            var page=await Show(w);
            Assert.True(await vm.DeleteMonthAsync(_=>Task.FromResult(true)));
            var dir=Path.Combine(w.Session.Root,"maintenance","deleted");
            Assert.True(Directory.Exists(dir));
            var backup=Assert.Single(Directory.GetFiles(dir,"*.json"));
            Assert.Contains("2026-12",Path.GetFileName(backup));
            var bytes=File.ReadAllBytes(backup);
            UiThread.Click(w,"UndoDeleteRoster");
            await page.LastOperation;
            Assert.NotNull(vm.Confirmed);
            Assert.True(await vm.DeleteMonthAsync(_=>Task.FromResult(true)));
            Assert.Equal(2,Directory.GetFiles(dir,"*.json").Length);
            var other=new ViewModels.RosterViewModel(w.Session);
            await Create(other,Starts);
            Assert.True(await other.GenerateAsync());
            var path=Path.Combine(w.Session.Root,"drafts","2026-12.json");
            var fresh=File.ReadAllBytes(path);
            UiThread.Click(w,"UndoDeleteRoster");
            await page.LastOperation;
            Assert.Equal(fresh,File.ReadAllBytes(path));
            Assert.False(File.Exists(Path.Combine(w.Session.Root,"confirmed","2026-12.json")));
            Assert.Equal(bytes,File.ReadAllBytes(backup));
        }
        finally { w.Close(); }
    });

    [Fact]
    public async Task OnlyTwentyDeletedMonthBackupsAreKept()
    {
        var store=new JsonStore(UiThread.Root());
        const string path="drafts/2026-12.json";
        var draft=ViewModels.RosterViewModel.AsDraft(Confirm(Six(),new RosterView([])));
        for(int i=0;i<21;i++)
        {
            var value=draft with {Snapshot=draft.Snapshot with {Seed=i}};
            await store.SaveAsync(path,value);
            await store.DeleteMonthAsync("2026-12",new Dictionary<string,object?>{[path]=value});
        }
        var files=Directory.GetFiles(Path.Combine(store.Root,"maintenance","deleted"),"*.json");
        Assert.Equal(20,files.Length);
        var numbers=files.Select(f=>
        {
            using var doc=System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(f));
            return doc.RootElement.GetProperty("files").GetProperty(path).GetProperty("snapshot").GetProperty("seed").GetInt32();
        }).Order();
        Assert.Equal(Enumerable.Range(1,20),numbers);
    }

    [Fact]
    public Task DeleteConfirmationExplainsBackupAndUsesRed() => UiThread.Run(async () =>
    {
        var w=await Window(Six(),Starts);
        try
        {
            await Create(w.Roster,Starts);
            await Show(w);
            UiThread.Click(w,"DeleteRoster");
            var text=UiThread.Find<TextBlock>(w,"ModalMessage").Text;
            var color=Assert.IsType<SolidColorBrush>(UiThread.Find<Button>(w,"ModalConfirm").Background).Color;
            UiThread.Click(w,"ModalCancel");
            Assert.Contains("백업을 남깁니다",text);
            Assert.True(color.R>color.B && color.R>color.G);
        }
        finally { w.Close(); }
    });
}
