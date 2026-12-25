using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DutySetter.App.Simple;
using DutySetter.App.Views;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class V2ReviewRosterTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RemovedOrSameWeekTurnDoesNotGiveACrossWeekWarning(bool leaves)
    {
        var (s,p)=V2ReviewSettingsTests.Setup(ScheduleGrouping.AllTogether);
        s=s with {Workers=s.Workers.Select(w=>w.Id==I("A")?w with
            {AvailableDays=[leaves?DayOfWeek.Thursday:DayOfWeek.Friday],EmploymentEnd=leaves?D(1):null}:w).ToArray(),
            DayClasses=s.DayClasses.Select(c=>c with {Working=false}).ToArray(),
            DateExceptions=leaves?[new(D(1),DateExceptionKind.Work,[s.Tracks[0].Id],[])]:[
                new(D(31),DateExceptionKind.Work,[s.Tracks[0].Id],[]),
                new(new(2027,1,1),DateExceptionKind.Work,[s.Tracks[0].Id],[])]
        };
        var method=typeof(SimpleRosterPage).Assembly.GetType("DutySetter.App.Simple.WeekdayPreflight")!.GetMethod("Check")!;
        var notices=Assert.IsAssignableFrom<System.Collections.IEnumerable>(method.Invoke(null,new object[]{s,"2026-12",p,CancellationToken.None,Array.Empty<RosterCell>()}));
        Assert.DoesNotContain(notices.Cast<object>(),notice=>notice.ToString()!.Contains("다음 주로 이어지는 차례",StringComparison.Ordinal));
    }

    [Fact]
    public Task PreflightUsesTheFinalChoiceBeforeGenerating() => UiThread.Run(async () =>
    {
        var (s,p)=V2ReviewSettingsTests.Setup(ScheduleGrouping.AllTogether);
        var track=Assert.Single(s.Tracks);
        p=p with {QueueNext=new Dictionary<string,string>{{track.Id,I("B")}}};
        s=s with {Workers=s.Workers.Select(w=>w.Id==I("A")?w with
            {AvailableDays=[DayOfWeek.Monday]}:w).ToArray(),
            DayClasses=s.DayClasses.Select(c=>c with {Working=false}).ToArray(),
            DateExceptions=[new(D(4),DateExceptionKind.Work,[track.Id],[]),new(D(7),DateExceptionKind.Work,[track.Id],[])]};
        var w=await Window(s,p);
        w.Roster.SelectInitialPositions=null;
        w.Show();
        try
        {
            Assert.True(await w.Roster.OpenMonthAsync("2026-12"));
            w.Navigate("Roster");await w.LastNavigation;
            var page=Assert.IsType<SimpleRosterPage>(((ContentControl)w.FindName("PageHost")).Content);
            await page.Ready;
            UiThread.Click(w,"GenerateRoster");
            for(int i=0;i<100&&!AppModal.IsOpen(w);i++)await Task.Delay(10);
            Assert.True(AppModal.IsOpen(w));
            UiThread.Find<ComboBox>(w,"InitialNext_"+track.Id).SelectedValue=I("A");
            UiThread.Click(w,"SaveInitialPositions");
            await page.LastOperation;
            Assert.Null(w.Roster.Draft);
            UiThread.Click(w,"ContinueAfterPreflight");
            await page.LastOperation;
            Assert.Equal(I("B"),Assert.Single(w.Roster.Draft!.Cells,c=>c.Date==D(4)).WorkerId);
            Assert.Equal(I("A"),Assert.Single(w.Roster.Draft.Cells,c=>c.Date==D(7)).WorkerId);
        }
        finally {if(AppModal.IsOpen(w))UiThread.Click(w,"ModalCancel");w.Close();}
    });

    [Fact]
    public Task SelectingOtherPartnerKeepsTheFixedSeatAfterReload() => UiThread.Run(async () =>
    {
        var (s,p)=Fixture();
        var w=await Window(s,p);
        w.Show();
        try
        {
            var page=await ShowRoster(w,p);
            var shift=Assert.Single(s.Tracks).QueueShiftTypeId;
            UiThread.Click(w,$"2026-12-02_{I("A")}_{shift}");
            UiThread.Find<ComboBox>(w,"EditWorker").SelectedValue=I("B");
            UiThread.Click(w,"ApplyCell");
            await Wait(w.Roster);
            Assert.True(await w.Roster.OpenMonthAsync("2026-12"),w.Roster.Message);
            var seats=w.Roster.Draft!.Cells.Where(c=>c.Date==D(2)&&c.State==CellState.Shift).ToArray();
            Assert.Equal(new[]{I("A"),I("B")}.Order(),seats.Select(c=>c.WorkerId).Order());
            Assert.All(seats,c=>Assert.True(c.IsFixedWeekday));
            Assert.NotNull(page);
        }
        finally {w.Close();}
    });

    [Fact]
    public Task SharedNamesGetIndividualBadgesAndRetainWidth() => UiThread.Run(async () =>
    {
        var (s,p)=Fixture();
        var w=await Window(s,p);
        w.Width=1280;w.Height=820;w.Show();
        try
        {
            var page=await ShowRoster(w,p);
            foreach(int width in new[]{1280,1100})
            {
                w.Width=width;w.Height=width==1280?820:700;await Layout(w);
                CheckBadges();
                UiThread.Click(w,"ListView");await page.LastOperation;await Layout(w);CheckBadges();
                UiThread.Click(w,"CalendarView");await page.LastOperation;
            }
            void CheckBadges()
            {
                foreach(string person in new[]{"A","B"})
                {
                    string suffix=$"2026-12-02_{I(person)}_{s.Tracks[0].QueueShiftTypeId}";
                    var badge=UiThread.Find<Border>(w,"WeekdayBadge_"+suffix);
                    Assert.Equal("주3일",Assert.IsType<TextBlock>(badge.Child).Text);
                    var name=UiThread.Find<TextBlock>(w,"SharedName_"+suffix);
                    Assert.True(name.ActualWidth>=33,$"이름 너비 {name.ActualWidth:0.0} DIP");
                }
            }
        }
        finally {w.Close();}
    });

    [Fact]
    public Task FixedFirstDayIsNotAChangedStartAndFullyFixedTrackHasItsOwnMessage() => UiThread.Run(async () =>
    {
        var (s,p)=V2ReviewSettingsTests.Setup(ScheduleGrouping.AllTogether);
        var track=Assert.Single(s.Tracks);
        var rule=new RuleConfig("가상-고정",RuleKind.FixedWeekday,true,Severity.Required,
            new FixedWeekdayParams(I("C"),[DayOfWeek.Tuesday],track.Id));
        s=s with {Rules=s.Rules.Append(rule).ToArray()};
        var w=await Window(s,p);
        w.Show();
        try
        {
            await ShowRoster(w,p);
            Assert.Equal(I("C"),Assert.Single(w.Roster.Draft!.Cells,c=>c.Date==D(1)).WorkerId);
            Assert.Equal(I("A"),Assert.Single(w.Roster.Draft.Cells,c=>c.Date==D(2)).WorkerId);
            Assert.Throws<KeyNotFoundException>(()=>UiThread.Find<TextBlock>(w,"AdjustedNextTurn_"+track.Id));
            var fullyFixed=s with {Rules=s.Rules.Select(r=>r==rule?r with
            {Params=new FixedWeekdayParams(I("C"),Enum.GetValues<DayOfWeek>(),track.Id)}:r).ToArray()};
            var selecting=InitialPositionsDialog.OpenAsync(w,fullyFixed,p,"2026-12");
            try
            {
                Assert.Equal("고정 배정으로 이 달에 순번 자리가 없습니다.",UiThread.Find<TextBlock>(w,"InitialNoCandidate_"+track.Id).Text);
            }
            finally{UiThread.Click(w,"ModalCancel");await selecting;}
        }
        finally {w.Close();}
    });

    [Fact]
    public Task ListNamesTheHolidayAndDistinguishesLeaveReplacementFromOtherReplacement() => UiThread.Run(async () =>
    {
        var (s,p)=V2ReviewSettingsTests.Setup(ScheduleGrouping.AllTogether);
        var queue=Assert.Single(s.Tracks);
        s=s with {IgnoreStatutoryHolidays=true,
            Workers=s.Workers.Select(w=>w.Id==I("C")?w with {UnavailableDates=[D(17)],EmploymentStart=D(7)}:w).ToArray(),
            Rules=s.Rules.Append(new RuleConfig("가상-목요일",RuleKind.FixedWeekday,true,Severity.Required,
                new FixedWeekdayParams(I("C"),[DayOfWeek.Thursday],queue.Id))).ToArray()};
        var w=await Window(s,p);
        w.Show();
        try
        {
            var page=await ShowRoster(w,p);
            UiThread.Click(w,"ListView");await page.LastOperation;await Layout(w);
            Assert.Equal("성탄절",UiThread.Find<TextBlock>(w,"ListHolidayName_2026-12-25").Text);
            foreach(var (date,expected) in new[]{(D(3),"고정 담당 대체"),(D(17),"휴가 대체")})
            {
                var cell=Assert.Single(w.Roster.Draft!.Cells,c=>c.Date==date);
                Assert.Equal(expected,UiThread.Find<TextBlock>(w,$"ListAssignmentKind_{date:yyyy-MM-dd}_{cell.WorkerId}_{cell.ShiftTypeId}").Text);
            }
        }
        finally {w.Close();}
    });

    private static (Settings,StartPositions) Fixture()
    {
        var (s,p)=V2ReviewSettingsTests.Setup(ScheduleGrouping.AllTogether);
        var queue=Assert.Single(s.Tracks);
        string[] names=["가하늘","나도윤","다서준","라유나"];
        return (s with {Workers=s.Workers.Select((w,i)=>w with {Name=names[i],AvailableDays=i switch
        {0=>[DayOfWeek.Monday,DayOfWeek.Wednesday,DayOfWeek.Friday],1=>[DayOfWeek.Wednesday,DayOfWeek.Friday,DayOfWeek.Saturday],_=>null}}).ToArray(),
            Rules=s.Rules.Concat(new RuleConfig[]
            {
                new("가상-공동",RuleKind.WorkRelation,true,Severity.Required,new WorkRelationParams(RelationKind.Together,I("A"),I("B"),null,null){SharedSlot=true}),
                new("가상-수요일",RuleKind.FixedWeekday,true,Severity.Required,new FixedWeekdayParams(I("B"),[DayOfWeek.Wednesday],queue.Id))
            }).ToArray()},p);
    }
    private static async Task<SimpleRosterPage> ShowRoster(MainWindow w,StartPositions p)
    {
        await Create(w.Roster,p);
        w.Navigate("Roster");await w.LastNavigation;
        var page=Assert.IsType<SimpleRosterPage>(((ContentControl)w.FindName("PageHost")).Content);
        await page.Ready;await Layout(w);return page;
    }
    private static async Task Layout(Window w)
    {
        await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);w.UpdateLayout();
    }
}
