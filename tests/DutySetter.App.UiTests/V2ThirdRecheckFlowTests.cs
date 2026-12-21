using System.Windows.Controls;
using DutySetter.App.Simple;
using DutySetter.App.ViewModels;
using DutySetter.Engine;
using DutySetter.Engine.Ports;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class V2ThirdRecheckFlowTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ADeferredSeatFulfilledAfterThePredictedDayDoesNotReturnInJanuary(bool shared) => UiThread.Run(async () =>
    {
        var (s,p)=Preset(ShiftPreset.Duty,false);
        var track=Assert.Single(s.Tracks);
        var jan5=new DateOnly(2027,1,5);
        s=WorkOnly(s,[..Enumerable.Range(1,shared?4:5).Select(d=>Work(D(d),track)),Work(jan5,track),Work(jan5.AddDays(2),track)]);
        s=s with {Workers=s.Workers.Select(w=>w.Id==I("A")?w with
            {AvailableDays=[DayOfWeek.Tuesday,DayOfWeek.Thursday,DayOfWeek.Friday,DayOfWeek.Saturday]}:w).ToArray()};
        if(shared)s=s with {Rules=[..s.Rules,Rule(RuleKind.WorkRelation,
            new WorkRelationParams(RelationKind.Together,I("A"),I("B"),null,null){SharedSlot=true},Severity.Required)]};
        var session=await Session(s,p);
        var worker=ViewModel(session);
        await Create(worker,p);
        Assert.True(await worker.SetDateLockAsync(Assert.Single(worker.Draft!.Cells,c=>c.Date==D(1)&&c.WorkerId==I("A")),true));
        Assert.True(await worker.ConfirmAsync(),worker.Message);
        var december=worker.Confirmed!;
        var days=december.Cells.GroupBy(c=>c.Date).OrderBy(g=>g.Key)
            .Select(day=>string.Concat(day.Select(c=>s.Workers.Single(w=>w.Id==c.WorkerId).Name).Order())).ToArray();
        Assert.Equal(shared?new[]{"AB","C","D","AB"}:new[]{"A","B","C","D","A"},days);
        Assert.Contains(december.TurnEvents,e=>e.WorkerId==I("A")&&e.Date==D(2)&&e.Kind==TurnEventKind.Deferred);
        Assert.Contains(december.TurnEvents,e=>e.WorkerId==I("A")&&e.Date==D(shared?4:5)&&e.Kind==TurnEventKind.Fulfilled);
        Assert.Empty(december.EndPositions.QueueDeferred[track.Id]);
        var january=await Reload(session);
        Assert.True(await january.OpenMonthAsync("2027-01"));
        Assert.Empty(january.Positions!.QueueDeferred[track.Id]);
        Assert.True(january.AcceptPositions(january.Positions));
        Assert.True(await january.GenerateAsync(),january.Message);
        Assert.Equal(shared?new[]{"AB","C"}:new[]{"A","B"},january.Draft!.Cells.GroupBy(c=>c.Date).OrderBy(g=>g.Key)
            .Select(day=>string.Concat(day.Select(c=>s.Workers.Single(w=>w.Id==c.WorkerId).Name).Order())).ToArray());
    });

    [Theory]
    [InlineData(-22247401)]
    [InlineData(42)]
    public void AutoAdjustmentUsesNewWeekdayDebtOnTheNextPossibleDay(int seed)
    {
        var (s,p)=Preset(ShiftPreset.Duty,true);
        var track=Assert.Single(s.Tracks);
        s=WorkOnly(s,Enumerable.Range(1,10).Select(d=>Work(D(d),track)).ToArray()) with
        {
            Workers=s.Workers.Select(w=>w.Id==I("D")?w with {AvailableDays=[DayOfWeek.Tuesday,DayOfWeek.Thursday]}:w).ToArray()
        };
        var result=SimpleGenerationPolicy.Generate(new GenerateInput("2026-12",s,p,Seed:seed),null,default);
        var draft=Assert.IsType<DraftRoster>(result.Draft);
        Assert.All(draft.Cells,c=>Assert.Equal(CellState.Shift,c.State));
        Assert.DoesNotContain(result.Evaluation!.Violations,v=>v.Severity==Severity.Required);
        var tenth=Assert.Single(draft.Cells,c=>c.Date==D(10));
        Assert.Equal(I("D"),tenth.WorkerId);
        if(seed==-22247401)
        {
            Assert.Contains(draft.TurnEvents,e=>e.Date==D(9)&&e.WorkerId==I("D")&&
                e.Kind==TurnEventKind.Deferred&&e.DeferredReason==DeferredReason.Weekday);
            Assert.True(tenth.FulfillsDeferredTurn);
        }
        Assert.DoesNotContain(draft.EndPositions.QueueDeferred[track.Id],t=>t.WorkerId==I("D"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task AutoAdjustmentUsesPriorMonthsLeaveTurnWithOrWithoutAnUnusedFixedRule(bool addFixed) => UiThread.Run(async () =>
    {
        var (s,p)=Preset(ShiftPreset.Duty,true);
        var track=Assert.Single(s.Tracks) with {LeaveTurnPolicy=LeaveTurnPolicy.ReturnFirst};
        var november30=new DateOnly(2026,11,30);
        s=WorkOnly(s,[Work(november30,track),..Enumerable.Range(1,4).Select(d=>Work(D(d),track))]) with
        {
            Tracks=[track],
            Workers=s.Workers.Select(w=>w.Id==I("B")?w with {UnavailableDates=[D(2),D(3),D(4)]}:
                w.Id==I("C")?w with {UnavailableDates=[november30]}:w).ToArray()
        };
        s=s with {Rules=s.Rules.Select(r=>r.Kind==RuleKind.Unavailable?r with {Enabled=true,Severity=Severity.Required}:r).ToArray()};
        var session=await Session(s,p with {QueueNext=new Dictionary<string,string>{{track.Id,I("C")}}});
        var november=ViewModel(session);
        Assert.True(await november.OpenMonthAsync("2026-11"));
        Assert.True(november.AcceptPositions(session.Positions));
        Assert.True(await november.GenerateAsync(),november.Message);
        Assert.Equal(I("D"),Assert.Single(november.Draft!.Cells).WorkerId);
        Assert.True(await november.ConfirmAsync(),november.Message);
        if(addFixed)
        {
            var current=session.Current;
            Assert.True(session.Change(current with {Rules=[..current.Rules,Rule(RuleKind.FixedWeekday,
                new FixedWeekdayParams(I("D"),[DayOfWeek.Saturday],track.Id),Severity.Required)]}));
            Assert.True(await session.SaveAsync());
        }
        var december=await Reload(session);
        Assert.True(await december.OpenMonthAsync("2026-12"));
        Assert.Equal(I("A"),december.Positions!.QueueNext[track.Id]);
        Assert.Equal(new DeferredTurn(I("C"),november30,2),Assert.Single(december.Positions.QueueDeferred[track.Id]));
        Assert.True(december.AcceptPositions(december.Positions));
        Assert.True(await december.GenerateAsync(),december.Message);
        var first=Assert.Single(december.Draft!.Cells,c=>c.Date==D(1));
        Assert.Equal(I("C"),first.WorkerId);
        Assert.True(first.FulfillsDeferredTurn);
        Assert.True(await december.ConfirmAsync(),december.Message);
        var january=await Reload(session);
        Assert.True(await january.OpenMonthAsync("2027-01"));
        Assert.DoesNotContain(january.Positions!.QueueDeferred[track.Id],t=>t.WorkerId==I("C"));
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task StartWindowShowsTheFixedSubstitutionAfterALockedNight(bool automatic) => UiThread.Run(async () =>
    {
        var (s,p)=Preset(ShiftPreset.Two,automatic);
        var day=s.Tracks[0];
        var night=s.Tracks[1];
        s=WorkOnly(s,[Work(D(1),night),Work(D(2),day)]);
        s=s with {Rules=[..s.Rules.Where(r=>r.Params is not RestAfterShiftParams),
            Rule(RuleKind.ShiftSpecific,new RestAfterShiftParams(night.QueueShiftTypeId!,1),Severity.Required),
            Rule(RuleKind.FixedWeekday,new FixedWeekdayParams(I("A"),[DayOfWeek.Wednesday],day.Id),Severity.Required)]};
        p=p with {QueueNext=new Dictionary<string,string>{{day.Id,I("B")},{night.Id,I("A")}}};
        RosterCell[] locks=[new(D(1),I("A"),night.QueueShiftTypeId,night.Id,CellState.Shift,CellOrigin.Manual){IsDateLocked=true}];
        var window=await Window(s,p);window.Show();
        try
        {
            var modal=InitialPositionsDialog.OpenAsync(window,s,p,"2026-12",dateLocks:locks);
            try
            {
                var choice=UiThread.Find<ComboBox>(window,"InitialNext_"+day.Id);
                Assert.Equal(I("B"),choice.SelectedValue);
                Assert.Equal(3,choice.Items.Count);
            }
            finally{UiThread.Click(window,"ModalCancel");await modal;}
            var result=SimpleGenerationPolicy.Generate(new GenerateInput("2026-12",s,p,Seed:42){DateLocks=locks},null,default);
            var substitute=Assert.Single(Assert.IsType<DraftRoster>(result.Draft).Cells,c=>c.Date==D(2));
            Assert.Equal(I("B"),substitute.WorkerId);
            Assert.Equal(I("A"),substitute.FixedReplacementFor);
            Assert.DoesNotContain(result.Evaluation!.Violations,v=>v.Severity==Severity.Required);
        }
        finally{window.Close();}
    });

    private static (Settings,StartPositions) Preset(ShiftPreset preset,bool automatic)=>
        SimpleSettingsMapper.Write(Basic(4),EmptyPositions,
            Enum.GetValues<SimpleDay>().Select(d=>SimpleSettingsMapper.Preset(d,preset)).ToArray(),
            new(false,automatic,false),automatic,ScheduleGrouping.AllTogether);

    private static Settings WorkOnly(Settings s,DateException[] dates)=>
        s with {DayClasses=s.DayClasses.Select(c=>c with {Working=false}).ToArray(),DateExceptions=dates};
    private static DateException Work(DateOnly date,PatternTrack track)=>new(date,DateExceptionKind.Work,[track.Id],[]);
    private static RosterViewModel ViewModel(SettingsViewModel session)=>new(session){Confirm=_=>true,GenerateOperation=SimpleGenerationPolicy.Generate};

    private static async Task<RosterViewModel> Reload(SettingsViewModel session)
    {
        var reloaded=new SettingsViewModel(session.Root);await reloaded.LoadAsync();
        return ViewModel(reloaded);
    }
}
