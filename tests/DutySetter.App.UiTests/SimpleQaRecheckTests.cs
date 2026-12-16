using System.Text.Json;
using System.Windows.Controls;
using DutySetter.App.Simple;
using DutySetter.App.ViewModels;
using DutySetter.Domain.Calendar;
using static DutySetter.App.UiTests.Step5Fixtures;
namespace DutySetter.App.UiTests;
public class SimpleQaRecheckTests
{
    private static string Json(object value)=>JsonSerializer.Serialize(value);
    [Theory][InlineData(false)][InlineData(true)]
    public Task NameAndPeriodEditsPreserveEveryOtherSettingAndRestrictedMembers(bool simple)=>UiThread.Run(async()=>{
        var s=SingleQueue();var p=EmptyPositions;
        if(simple){var m=SimpleSettingsMapper.Write(s,p,[SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Duty),SimpleSettingsMapper.Preset(SimpleDay.Saturday,ShiftPreset.None),SimpleSettingsMapper.Preset(SimpleDay.Holiday,ShiftPreset.None)],new(false,true,false),false);s=m.Settings;p=m.Positions;}
        s=s with {Tracks=[s.Tracks[0] with {QueueWorkerIds=[I("A"),I("C")],LeaveTurnPolicy=LeaveTurnPolicy.ReturnFirst}],WeekStart=DayOfWeek.Thursday,CorrectLeaveDaysNextMonth=true,Carry=CarryMode.Continue,AdjustmentEnabled=true,Rules=[Rule(RuleKind.Unavailable,severity:Severity.Required),Rule(RuleKind.MaxConsecutiveWork,new MaxConsecutiveParams(4),Severity.Required)]};
        p=p with {QueueNext=new Dictionary<string,string>{{s.Tracks[0].Id,I("C")}},QueueDeferred=new Dictionary<string,IReadOnlyList<DeferredTurn>>{{s.Tracks[0].Id,[new(I("A"),D(2),0)]}}};
        var w=await Window(s,p);try{w.Navigate("Workers");var before=w.Session.Current;var positions=Json(w.Session.Positions);UiThread.Find<TextBox>(w,"WorkerName_"+I("A")).Text="이름 수정";UiThread.Find<DateInput>(w,"EmploymentEnd_"+I("A")).SelectedDate=D(20).ToDateTime(TimeOnly.MinValue);Assert.True(await w.Session.SaveAsync(),w.Session.Message);
            var after=w.Session.Current;Assert.Equal(new[]{I("A"),I("C")},after.Tracks[0].QueueWorkerIds);Assert.Equal(Json(before),Json(after with {Workers=before.Workers,SettingsVersion=before.SettingsVersion}));Assert.Equal(positions,Json(w.Session.Positions));
        }finally{w.Close();}
    });
    [Fact] public void OnlyAddedPeopleJoinQueuesAndDeletionUsesOldSuccessor()
    {
        var s=SingleQueue() with {Tracks=[SingleQueue().Tracks[0] with {QueueWorkerIds=[I("A"),I("C")]}]};var p=EmptyPositions with {QueueNext=new Dictionary<string,string>{{I("week"),I("C")}}};
        var added=SimpleSettingsMapper.Workers(s,p,s.Workers.Append(Worker("D") with {DisplayOrder=3}).ToArray());Assert.Equal(new[]{I("A"),I("C"),I("D")},added.Settings.Tracks[0].QueueWorkerIds);
        var removed=SimpleSettingsMapper.Workers(added.Settings,added.Positions,added.Settings.Workers.Select(w=>w.Id==I("C")?w with {Archived=true}:w).ToArray());Assert.Equal(new[]{I("A"),I("D")},removed.Settings.Tracks[0].QueueWorkerIds);Assert.Equal(I("D"),removed.Positions.QueueNext[I("week")]);
    }
    [Fact] public void ShiftSaveRetainsSaturdayTrackAndZeroDemandExceptionVerbatim()
    {
        var s=Own() with {DateExceptions=[new(D(5),DateExceptionKind.Work,[I("sat")],[new(I("sat"),I("saturday"),0)]),new(D(9),DateExceptionKind.Off,[],[])]};
        var mapped=SimpleSettingsMapper.Write(s,OwnPositions,SimpleSettingsMapper.Read(s),new(false,false,false),false);
        Assert.Equal(Json(s.DateExceptions),Json(mapped.Settings.DateExceptions));Assert.Equal(0,Assert.Single(mapped.Settings.DateExceptions[0].Demand).Required);Assert.Empty(DayResolver.Resolve(D(5),mapped.Settings).Tracks);
    }
    [Fact] public Task HolidayEditsPreserveUntouchedExceptionsAndNewSaturdayUsesSaturdayCard()=>UiThread.Run(async()=>{
        var s=Own() with {DateExceptions=[new(D(5),DateExceptionKind.Work,[I("sat")],[new(I("sat"),I("saturday"),0)])]};var w=await Window(s);try{
            w.Navigate("Holidays");UiThread.Find<DateInput>(w,"HolidayDate").SelectedDate=D(12).ToDateTime(TimeOnly.MinValue);UiThread.Find<TextBox>(w,"HolidayName").Text="토요일 추가 근무";UiThread.Find<ComboBox>(w,"HolidayKind").SelectedValue="Work";UiThread.Click(w,"AddHoliday");Assert.True(await w.Session.SaveAsync(),w.Session.Message);
            Assert.Equal(Json(s.DateExceptions[0]),Json(w.Session.Current.DateExceptions.Single(e=>e.Date==D(5))));Assert.Equal(new[]{I("sat")},w.Session.Current.DateExceptions.Single(e=>e.Date==D(12)).TrackIds);
        }finally{w.Close();}
    });
    [Fact] public Task RosterListShowsAppliedWeekdaySaturdayHolidayCards()=>UiThread.Run(async()=>{
        var s=Own() with {DateExceptions=[new(D(7),DateExceptionKind.Work,[I("sat")],[])]};var w=await Window(s);try{await Create(w.Roster,OwnPositions);w.Navigate("Roster");var page=(SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content;await page.Ready;UiThread.Click(w,"ListView");
            Assert.Equal("평일",UiThread.Find<TextBlock>(w,"DayCard_2026-12-01").Text);Assert.Equal("토요일",UiThread.Find<TextBlock>(w,"DayCard_2026-12-05").Text);Assert.Equal("휴일",UiThread.Find<TextBlock>(w,"DayCard_2026-12-25").Text);Assert.Equal("토요일",UiThread.Find<TextBlock>(w,"DayCard_2026-12-07").Text);
        }finally{w.Close();}
    });
}

