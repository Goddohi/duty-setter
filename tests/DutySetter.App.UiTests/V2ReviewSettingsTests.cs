using System.Windows.Controls;
using DutySetter.App.Simple;
using DutySetter.App.ViewModels;
using DutySetter.Domain.Calendar;
using DutySetter.Engine;
using DutySetter.Storage;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class V2ReviewSettingsTests
{
    [Fact]
    public Task HolidayPresetRefreshKeepsTheEffectiveCaption() => UiThread.Run(async () =>
    {
        var (s,p)=Setup(ScheduleGrouping.Separate);
        var w=await Window(s,p);w.Show();
        try
        {
            w.Navigate("Shifts");await w.LastNavigation;
            UiThread.Find<CheckBox>(w,"IgnoreStatutoryHolidays").IsChecked=true;
            UiThread.Click(w,"Mode_Holiday_Two");
            Assert.Equal("일요일 · 직접 만든 휴일",UiThread.Find<TextBlock>(w,"HolidayScope").Text);
            w.Navigate("Holidays");await w.LastNavigation;
            Assert.Equal("직접 추가한 날짜는 그대로 유지됩니다.",UiThread.Find<TextBlock>(w,"StatutoryBulkHint").Text);
        }
        finally {w.Close();}
    });

    [Theory]
    [InlineData(LeaveTurnPolicy.ReturnFirst)]
    [InlineData(LeaveTurnPolicy.LoseTurn)]
    public Task SavingOnlyTheHolidaySwitchPreservesLeaveAndWeekdayTurns(LeaveTurnPolicy storedPolicy) => UiThread.Run(async () =>
    {
        var (s,p)=Setup(ScheduleGrouping.AllTogether);
        var queue=Assert.Single(s.Tracks);
        s=s with {Tracks=[queue with {LeaveTurnPolicy=LeaveTurnPolicy.ReturnFirst}]};
        p=p with {QueueDeferred=new Dictionary<string,IReadOnlyList<DeferredTurn>>
        { [queue.Id]=[new(I("A"),new(2026,11,28),0),new(I("B"),new(2026,11,29),1){Reason=DeferredReason.Weekday}] }};
        var w=await Window(s,p);
        w.Show();
        try
        {
            if(storedPolicy==LeaveTurnPolicy.LoseTurn)
            {
                var store=new JsonStore(w.Session.Root);
                var saved=(await store.LoadAsync<RosterSnapshot>("configuration.json")).Value!;
                await store.SaveAsync("configuration.json",saved with
                {Settings=saved.Settings with {Tracks=[queue with {LeaveTurnPolicy=storedPolicy}]}});
                await w.Session.LoadAsync();
            }
            w.Navigate("Shifts");await w.LastNavigation;
            UiThread.Find<CheckBox>(w,"IgnoreStatutoryHolidays").IsChecked=true;
            Assert.True(await w.Session.SaveAsync(),w.Session.Message);
            var reopened=new SettingsViewModel(w.Session.Root);
            await reopened.LoadAsync();
            Assert.True(reopened.Current.IgnoreStatutoryHolidays);
            Assert.Equal(storedPolicy,Assert.Single(reopened.Current.Tracks).LeaveTurnPolicy);
            var debts=reopened.Positions.QueueDeferred[queue.Id];
            Assert.Equal(new[]{I("A"),I("B")},debts.Select(d=>d.WorkerId));
            Assert.Equal(new[]{DeferredReason.Leave,DeferredReason.Weekday},debts.Select(d=>d.Reason));
        }
        finally{w.Close();}
    });

    [Fact]
    public void FixedRulesForDistinctDayClassesStayDistinctAfterMerging()
    {
        var (s,p)=Setup(ScheduleGrouping.Separate);
        var weekday=s.Tracks.Single(t=>t.DayClasses.Contains(DayClass.Weekday));
        var holiday=s.Tracks.Single(t=>t.DayClasses.Contains(DayClass.Holiday));
        s=s with {Rules=s.Rules.Concat(new RuleConfig[]{
            new("가상-평일",RuleKind.FixedWeekday,true,Severity.Required,new FixedWeekdayParams(I("A"),[DayOfWeek.Monday],weekday.Id)),
            new("가상-휴일",RuleKind.FixedWeekday,true,Severity.Required,new FixedWeekdayParams(I("B"),[DayOfWeek.Monday],holiday.Id))}).ToArray()};
        var mapped=SimpleSettingsMapper.Write(s,p,SimpleSettingsMapper.Read(s),new(false,false,false),grouping:ScheduleGrouping.AllTogether);
        var fixedRules=mapped.Settings.Rules.Select(r=>r.Params).OfType<FixedWeekdayParams>().ToArray();
        Assert.Equal(new[]{DayClass.Weekday},Assert.Single(fixedRules,r=>r.WorkerId==I("A")).DayClasses);
        Assert.Equal(new[]{DayClass.Holiday},Assert.Single(fixedRules,r=>r.WorkerId==I("B")).DayClasses);
    }

    [Theory]
    [InlineData(ScheduleGrouping.AllTogether,ScheduleGrouping.Separate)]
    [InlineData(ScheduleGrouping.Separate,ScheduleGrouping.AllTogether)]
    public void FixedSaturdayFollowsItsDayAndShift(ScheduleGrouping source,ScheduleGrouping target)
    {
        var (s,p)=Setup(source);
        var saturday=s.Tracks.Single(t=>t.DayClasses.Contains(DayClass.Saturday));
        s=s with {Rules=s.Rules.Append(new RuleConfig("가상-토요일",RuleKind.FixedWeekday,true,Severity.Required,
            new FixedWeekdayParams(I("A"),[DayOfWeek.Saturday],saturday.Id))).ToArray()};
        var mapped=SimpleSettingsMapper.Write(s,p,SimpleSettingsMapper.Read(s),new(false,false,false),grouping:target);
        var newSaturday=mapped.Settings.Tracks.Single(t=>t.DayClasses.Contains(DayClass.Saturday));
        var rule=Assert.Single(mapped.Settings.Rules.Select(r=>r.Params).OfType<FixedWeekdayParams>(),r=>r.TrackId==newSaturday.Id);
        Assert.Equal(newSaturday.Id,rule.TrackId);
        var start=mapped.Positions.QueueNext.ToDictionary();start[newSaturday.Id]=I("B");
        var draft=Assert.IsType<DraftRoster>(Generator.Generate(new("2026-12",mapped.Settings,mapped.Positions with {QueueNext=start},Seed:42)).Draft);
        var fixedDays=draft.Cells.Where(c=>c.IsFixedWeekday).ToArray();
        Assert.Equal(new[]{D(5),D(12),D(19),D(26)},fixedDays.Select(c=>c.Date));
        Assert.All(fixedDays,c=>Assert.Equal(I("A"),c.WorkerId));
        if(target==ScheduleGrouping.Separate)Assert.Equal(I("B"),draft.EndPositions.QueueNext[newSaturday.Id]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GlobalHolidayOptionIgnoresAnOldCheckboxExceptionButKeepsExplicitDemand(bool simulateLegacy)
    {
        var (s,_)=Setup(ScheduleGrouping.Separate);
        s=s with {Holidays=[new(D(5),"가상 법정 토요일",HolidaySource.Statutory,[],false,false),
            new(D(6),"가상 법정 일요일",HolidaySource.Statutory,[],false,false),
            new(D(12),"가상 법정 토요일 2",HolidaySource.Statutory,[],false,false)]};
        s=SimpleSettingsMapper.Holiday(s,D(5),"가상 법정 토요일",true,weekdayOverride:true);
        s=SimpleSettingsMapper.Holiday(s,D(6),"가상 법정 일요일",true,weekdayOverride:true);
        var weekday=s.Tracks.Single(t=>t.DayClasses.Contains(DayClass.Weekday));
        s=SimpleSettingsMapper.Holiday(s,D(12),"가상 법정 토요일 2",true,weekdayOverride:true);
        s=s with {IgnoreStatutoryHolidays=true,DateExceptions=s.DateExceptions.Select(e=>e.Date==D(12)?
            new DateException(D(12),DateExceptionKind.Work,[weekday.Id],[new(weekday.Id,weekday.QueueShiftTypeId!,2)]):
            simulateLegacy?e with {FromHolidayCheckbox=false}:e).ToArray()};
        Assert.Equal(s.Tracks.Single(t=>t.DayClasses.Contains(DayClass.Saturday)).Id,Assert.Single(DayResolver.Resolve(D(5),s).Tracks).TrackId);
        Assert.Equal(s.Tracks.Single(t=>t.DayClasses.Contains(DayClass.Sunday)).Id,Assert.Single(DayResolver.Resolve(D(6),s).Tracks).TrackId);
        Assert.Equal(2,Assert.Single(Assert.Single(DayResolver.Resolve(D(12),s).Tracks).Demand).Required);
    }

    [Fact]
    public void DirectHolidayCannotOverwriteAStatutoryHolidaySilently()
    {
        var (s,_)=Setup(ScheduleGrouping.Separate);
        s=s with {Holidays=[new(D(25),"성탄절",HolidaySource.Statutory,[],false,false)]};
        var conflict=Assert.Throws<ArgumentException>(()=>SimpleSettingsMapper.Holiday(s,D(25),"가상 기념일",false));
        Assert.Contains("성탄절",conflict.Message);
        Assert.Contains("가상 기념일",conflict.Message);
        Assert.Equal("성탄절",Assert.Single(s.Holidays).Name);
    }

    internal static (Settings,StartPositions) Setup(ScheduleGrouping mode) =>
        SimpleSettingsMapper.Write(Basic(4),EmptyPositions,Enum.GetValues<SimpleDay>().Select(d=>SimpleSettingsMapper.Preset(d,ShiftPreset.Duty)).ToArray(),
            new(false,false,false),grouping:mode);
}
