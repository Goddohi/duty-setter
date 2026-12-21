using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using DutySetter.App.Simple;
using DutySetter.App.ViewModels;
using DutySetter.Engine;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class V2RecheckFlowTests
{
    [Fact]
    public Task TheFixedDayEditorAllowsTwoSeatsAndRejectsAThird() => UiThread.Run(async () =>
    {
        var (s,p)=V2ReviewSettingsTests.Setup(ScheduleGrouping.AllTogether);
        var track=Assert.Single(s.Tracks) with {PeoplePerDay=2};
        var w=await Window(s with {Tracks=[track]},p);w.Show();
        try
        {
            w.Navigate("Workers");await w.LastNavigation;
            await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
            foreach(var id in new[]{I("A"),I("B"),I("C")})
            {
                UiThread.Click(w,"WorkerDays_"+id);
                UiThread.Find<ToggleButton>(w,"Fixed_"+track.Id+"_Wednesday").IsChecked=true;
                UiThread.Click(w,"ApplyWorkerDays");
                var popup=UiThread.Find<Popup>(w,"WorkerWeekdayEditor");
                if(id!=I("C"))Assert.False(popup.IsOpen);
                else
                {
                    Assert.True(popup.IsOpen);
                    Assert.Contains("필요 인원 2자리",UiThread.Find<TextBlock>(w,"FixedWeekdayError").Text);
                    UiThread.Click(w,"CancelWorkerDays");
                }
            }
            Assert.True(await w.Session.SaveAsync(),w.Session.Message);
            Assert.Equal(new[]{I("A"),I("B")}.Order(),w.Session.Current.Rules.Select(r=>r.Params)
                .OfType<FixedWeekdayParams>().Select(r=>r.WorkerId).Order());
        }
        finally{w.Close();}
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FixedFridayKeepsTheOriginalDayClassesWhenGroupingChanges(bool initiallyMerged)
    {
        var (s,p)=V2ReviewSettingsTests.Setup(initiallyMerged?ScheduleGrouping.AllTogether:ScheduleGrouping.Separate);
        var holiday=s.Tracks.Single(t=>t.DayClasses.Contains(DayClass.Holiday));
        s=s with {Holidays=[new(D(25),"성탄절",HolidaySource.Statutory,[],false,false)],
            Rules=s.Rules.Append(new RuleConfig("가상-금요일",RuleKind.FixedWeekday,true,Severity.Required,
                new FixedWeekdayParams(I("A"),[DayOfWeek.Friday],holiday.Id))).ToArray()};
        var expected=initiallyMerged?new[]{D(4),D(11),D(18),D(25)}:new[]{D(25)};
        Check(s,p);
        var grouped=initiallyMerged?(s,p):SimpleSettingsMapper.Write(s,p,SimpleSettingsMapper.Read(s),new(false,false,false),grouping:ScheduleGrouping.AllTogether);
        Check(grouped.Item1,grouped.Item2);
        var split=SimpleSettingsMapper.Write(grouped.Item1,grouped.Item2,SimpleSettingsMapper.Read(grouped.Item1),
            new(false,false,false),grouping:ScheduleGrouping.Separate);
        Check(split.Settings,split.Positions);

        void Check(Settings settings,StartPositions positions)
        {
            var result=Generator.Generate(new("2026-12",settings,positions,Seed:42));
            var draft=Assert.IsType<DraftRoster>(result.Draft);
            Assert.Equal(expected,draft.Cells.Where(c=>c.IsFixedWeekday&&c.WorkerId==I("A")).Select(c=>c.Date));
        }
    }

    [Theory]
    [InlineData(ScheduleMode.Sequential,false)]
    [InlineData(ScheduleMode.Fairness,false)]
    [InlineData(ScheduleMode.Sequential,true)]
    [InlineData(ScheduleMode.Fairness,true)]
    public Task ImmediateMonthConfirmationPersistsTheSameLockCarryAsRegeneration(ScheduleMode mode,bool debt) => UiThread.Run(async () =>
    {
        var (s,p)=V2ReviewSettingsTests.Setup(ScheduleGrouping.AllTogether);
        var track=Assert.Single(s.Tracks);
        s=s with {Mode=mode,Rules=s.Rules.Select(r=>r.Kind==RuleKind.Fairness?r with {Enabled=true}:r).ToArray(),
            Fairness=s.Fairness with {Total=new(true,1)},
            DayClasses=s.DayClasses.Select(c=>c with {Working=false}).ToArray(),
            DateExceptions=[new(D(1),DateExceptionKind.Work,[track.Id],[])]};
        if(debt)
        {
            s=s with {Workers=s.Workers.Select(w=>w.Id==I("C")?w with {AvailableDays=[DayOfWeek.Tuesday]}:w).ToArray()};
            p=p with {QueueDeferred=new Dictionary<string,IReadOnlyList<DeferredTurn>>
                {{track.Id,[new(I("C"),new(2026,11,30),2){Reason=DeferredReason.Weekday}]}}};
        }
        foreach(bool regenerate in new[]{false,true})
        {
            var session=await Session(s,p);
            var vm=new RosterViewModel(session){Confirm=_=>true,GenerateOperation=SimpleGenerationPolicy.Generate};
            Assert.True(await vm.OpenMonthAsync("2026-12"));
            Assert.True(vm.AcceptPositions(p));
            Assert.True(await vm.GenerateAsync(),vm.Message);
            var seat=Assert.Single(vm.Draft!.Cells);
            Assert.Equal(debt?I("C"):I("A"),seat.WorkerId);
            Assert.Equal(debt,seat.FulfillsDeferredTurn);
            Assert.True(await vm.SetDateLockAsync(seat,true));
            if(regenerate)Assert.True(await vm.GenerateAsync());
            Assert.True(await vm.ConfirmAsync(),vm.Message);
            var confirmed=vm.Confirmed!;
            Assert.Equal(I("A"),confirmed.EndPositions.QueueNext[track.Id]);
            Assert.False(Assert.Single(confirmed.Cells).FulfillsDeferredTurn);
            Assert.DoesNotContain(confirmed.TurnEvents,e=>e.Kind==TurnEventKind.Fulfilled);
            var reopened=new RosterViewModel(session);
            Assert.True(await reopened.OpenMonthAsync("2027-01"));
            Assert.Equal(I("A"),reopened.Positions!.QueueNext[track.Id]);
            var carries=reopened.Positions.QueueDeferred[track.Id];
            if(debt)
            {
                var item=Assert.Single(carries);
                Assert.Equal(I("C"),item.WorkerId);Assert.Equal(new DateOnly(2026,11,30),item.FirstSkippedDate);
            }
            else Assert.Empty(carries);
        }
    });

    [Fact]
    public Task RegenerationCannotMergeTwoPreviouslyIndependentLocks() => UiThread.Run(async () =>
    {
        var (s,p)=V2ReviewSettingsTests.Setup(ScheduleGrouping.AllTogether);
        var track=Assert.Single(s.Tracks);
        s=s with {Tracks=[track with {PeoplePerDay=2}],DayClasses=s.DayClasses.Select(c=>c with {Working=false}).ToArray(),
            DateExceptions=[new(D(1),DateExceptionKind.Work,[track.Id],[])]};
        var session=await Session(s,p);
        var vm=new RosterViewModel(session){Confirm=_=>true,GenerateOperation=SimpleGenerationPolicy.Generate};
        await Create(vm,p);
        foreach(var worker in new[]{I("A"),I("B")})
            Assert.True(await vm.SetDateLockAsync(Assert.Single(vm.Draft!.Cells,c=>c.WorkerId==worker),true));
        var path=Path.Combine(session.Root,"drafts","2026-12.json");
        var before=await File.ReadAllBytesAsync(path);
        Assert.True(session.Change(session.Current with {Tracks=[track with {PeoplePerDay=1}],
            Rules=session.Current.Rules.Append(new RuleConfig("가상-합치기",RuleKind.WorkRelation,true,Severity.Required,
                new WorkRelationParams(RelationKind.Together,I("A"),I("B"),null,null){SharedSlot=true})).ToArray()}));
        Assert.True(await session.SaveAsync());
        Assert.False(await vm.GenerateAsync());
        Assert.Contains("확정",vm.Message);Assert.Contains("해제",vm.Message);
        Assert.Equal(before,await File.ReadAllBytesAsync(path));
    });

    [Fact]
    public Task ExistingMondayStartSurvivesEditingOnlyTheBalanceRule() => UiThread.Run(async () =>
    {
        var (s,p)=V2ReviewSettingsTests.Setup(ScheduleGrouping.AllTogether);
        s=s with {WeekStart=DayOfWeek.Monday,
            Workers=s.Workers.Select(w=>w.Id==I("A")?w with {BiweeklyStart=D(6)}:w).ToArray()};
        var w=await Window(s,p);w.Show();
        try
        {
            w.Navigate("Shifts");await w.LastNavigation;
            UiThread.Find<CheckBox>(w,"TotalBalance").IsChecked=true;
            Assert.True(await w.Session.SaveAsync(),w.Session.Message);
            var saved=new SettingsViewModel(w.Session.Root);await saved.LoadAsync();
            Assert.Equal(DayOfWeek.Monday,saved.Current.WeekStart);
            var person=saved.Current.Workers.Single(w=>w.Id==I("A"));
            Assert.True(person.CanWorkOn(D(1),saved.Current.WeekStart));
            Assert.False(person.CanWorkOn(D(7),saved.Current.WeekStart));
        }
        finally{w.Close();}
    });
}
