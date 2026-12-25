using DutySetter.App.Simple;
using DutySetter.App.ViewModels;
using DutySetter.Engine;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class V2SecondRecheckFlowTests
{
    [Theory]
    [InlineData(ScheduleMode.Sequential, 0)]
    [InlineData(ScheduleMode.Sequential, 1)]
    [InlineData(ScheduleMode.Sequential, 2)]
    [InlineData(ScheduleMode.Fairness, 0)]
    [InlineData(ScheduleMode.Fairness, 1)]
    [InlineData(ScheduleMode.Fairness, 2)]
    public Task LockingTheLastOrdinarySeatDoesNotCarryItsNewDebt(ScheduleMode mode,int limitation) => UiThread.Run(async () =>
    {
        var (s,p)=V2ReviewSettingsTests.Setup(ScheduleGrouping.AllTogether);
        var track=Assert.Single(s.Tracks) with {QueueWorkerIds=[I("A"),I("B"),I("C")],LeaveTurnPolicy=LeaveTurnPolicy.ReturnFirst};
        DateOnly january4=new(2027,1,4);
        var a=s.Workers.First(w=>w.Id==I("A"));
        a=limitation switch
        {
            0=>a with {AvailableDays=[DayOfWeek.Monday,DayOfWeek.Tuesday,DayOfWeek.Wednesday]},
            1=>a with {UnavailableDates=[D(31)]},
            _=>a with {BiweeklyStart=january4}
        };
        s=Only(s,mode,track,D(31),january4,january4.AddDays(1),january4.AddDays(2)) with
        {
            WeekStart=DayOfWeek.Monday,
            Workers=[a,..s.Workers.Where(w=>w.Id==I("B")||w.Id==I("C"))]
        };
        foreach(bool regenerate in new[]{false,true})
        {
            var (vm,root)=await OpenDecember(s,p);
            var replacement=Assert.Single(vm.Draft!.Cells);
            Assert.Equal(I("B"),replacement.WorkerId);
            var skipped=Assert.Single(vm.Draft.EndPositions.QueueDeferred[track.Id]);
            Assert.Equal((I("A"),D(31),limitation==1?DeferredReason.Leave:DeferredReason.Weekday),
                (skipped.WorkerId,skipped.FirstSkippedDate,skipped.Reason));
            Assert.True(await vm.SetDateLockAsync(replacement,true));
            if(regenerate)Assert.True(await vm.GenerateAsync(),vm.Message);
            Assert.True(await vm.ConfirmAsync(),vm.Message);
            Assert.Empty(vm.Confirmed!.EndPositions.QueueDeferred[track.Id]);
            Assert.DoesNotContain(vm.Confirmed.TurnEvents,e=>e.Kind==TurnEventKind.Deferred);
            var reloaded=new SettingsViewModel(root);await reloaded.LoadAsync();
            var january=new RosterViewModel(reloaded){Confirm=_=>true,GenerateOperation=SimpleGenerationPolicy.Generate};
            Assert.True(await january.OpenMonthAsync("2027-01"));
            Assert.Equal(I("A"),january.Positions!.QueueNext[track.Id]);
            Assert.Empty(january.Positions.QueueDeferred[track.Id]);
            Assert.True(await january.GenerateAsync(),january.Message);
            Assert.Equal(new[]{I("A"),I("B"),I("C")},january.Draft!.Cells.OrderBy(c=>c.Date).Select(c=>c.WorkerId));
        }
    });

    [Theory]
    [InlineData(ScheduleMode.Sequential,"C")]
    [InlineData(ScheduleMode.Sequential,"D")]
    [InlineData(ScheduleMode.Fairness,"C")]
    [InlineData(ScheduleMode.Fairness,"D")]
    public Task LockingOneReplacementPreservesTheOtherFixedSeat(ScheduleMode mode,string first) => UiThread.Run(async () =>
    {
        var (s,p)=V2ReviewSettingsTests.Setup(ScheduleGrouping.AllTogether);
        var track=Assert.Single(s.Tracks) with {PeoplePerDay=2};
        s=Only(s,mode,track,D(3)) with {Workers=s.Workers.Select(w=>w.Id==I("A")?w with {UnavailableDates=[D(3)]}:w).ToArray()};
        s=s with {Rules=[..s.Rules,
            Rule(RuleKind.FixedWeekday,new FixedWeekdayParams(I("A"),[DayOfWeek.Thursday],track.Id),Severity.Required,id:"가상-A"),
            Rule(RuleKind.FixedWeekday,new FixedWeekdayParams(I("B"),[DayOfWeek.Thursday],track.Id),Severity.Required,id:"가상-B")]};
        var (vm,_)=await OpenDecember(s,p with {QueueNext=new Dictionary<string,string>{{track.Id,I(first)}}});
        var replacement=Assert.Single(vm.Draft!.Cells,c=>c.FixedReplacementFor==I("A"));
        Assert.Equal(I(first),replacement.WorkerId);
        Assert.True(await vm.SetDateLockAsync(replacement,true));
        Check();
        Assert.True(await vm.GenerateAsync(),vm.Message);
        Check();

        void Check()
        {
            var draft=vm.Draft!;
            Assert.Equal(2,draft.Cells.Count);
            Assert.Equal(I(first),Assert.Single(draft.Cells,c=>c.IsDateLocked).WorkerId);
            Assert.Equal(I("B"),Assert.Single(draft.Cells,c=>!c.IsDateLocked&&c.IsFixedWeekday).WorkerId);
            Assert.Equal(I(first),draft.EndPositions.QueueNext[track.Id]);
        }
    });

    private static Settings Only(Settings s,ScheduleMode mode,PatternTrack track,params DateOnly[] dates) => s with
    {
        Mode=mode,Tracks=[track],DayClasses=s.DayClasses.Select(c=>c with {Working=false}).ToArray(),
        DateExceptions=dates.Select(date=>new DateException(date,DateExceptionKind.Work,[track.Id],[])).ToArray(),
        Fairness=s.Fairness with {Total=new(true,1)},
        Rules=s.Rules.Select(r=>r.Kind is RuleKind.Fairness or RuleKind.Unavailable?r with {Enabled=true,Severity=r.Kind==RuleKind.Unavailable?Severity.Required:r.Severity}:r).ToArray()
    };

    private static async Task<(RosterViewModel ViewModel,string Root)> OpenDecember(Settings s,StartPositions p)
    {
        var session=await Session(s,p);
        var vm=new RosterViewModel(session){Confirm=_=>true,GenerateOperation=SimpleGenerationPolicy.Generate};
        Assert.True(await vm.OpenMonthAsync("2026-12"));
        Assert.True(vm.AcceptPositions(p));
        Assert.True(await vm.GenerateAsync(),vm.Message);
        return (vm,session.Root);
    }
}
