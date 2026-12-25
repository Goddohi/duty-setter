using System.Windows;
using System.Windows.Controls;
using DutySetter.App.Simple;
using DutySetter.App.ViewModels;
using DutySetter.Domain.Rules;
using DutySetter.Storage;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class ShiftAvailabilityQaTests
{
    [Theory]
    [InlineData(false,true)]
    [InlineData(true,true)]
    [InlineData(false,false)]
    [InlineData(true,false)]
    public Task ThreeShiftsPreserveAfternoonPriorityThroughConfirmation(bool automatic,bool fixedMorning)=>UiThread.Run(async()=>
    {
        var (settings,opening,am,pm)=Setup(automatic,3);
        var night=settings.Tracks[2];
        var first=new DateOnly(2027,1,fixedMorning?4:1);
        settings=WorkOnly(settings,fixedMorning?
            [Work(D(31),am,pm,night),Work(first,am,pm,night)]:
            [Work(D(28),night),Work(D(30),am),Work(D(31),pm),Work(first,pm),Work(first.AddDays(7),pm)]);
        settings=settings with {Workers=settings.Workers.Select(w=>w.Id==I("A")?w with
            {
                AvailableDays=[fixedMorning?DayOfWeek.Monday:DayOfWeek.Friday],
                AvailableShiftTypeIds=[am.QueueShiftTypeId!,pm.QueueShiftTypeId!]
            }:w.Id==I("B")&&fixedMorning?w with {AvailableShiftTypeIds=[am.QueueShiftTypeId!]}:w).ToArray()};
        if(fixedMorning)settings=settings with {Rules=[..settings.Rules,
            Rule(RuleKind.FixedWeekday,new FixedWeekdayParams(I("B"),[DayOfWeek.Monday],am.Id),Severity.Required)]};
        opening=opening with {QueueNext=new Dictionary<string,string>{{am.Id,I("A")},{pm.Id,I("A")},{night.Id,I("D")}}};
        var session=await Session(settings,opening);
        var december=ViewModel(session);
        await Create(december,opening);
        if(fixedMorning)Assert.Equal(new[]{I("B"),I("C"),I("D")},settings.Tracks.Select(track=>
            Assert.Single(december.Draft!.Cells,cell=>cell.TrackId==track.Id).WorkerId));
        Assert.True(await december.ConfirmAsync(),december.Message);
        var store=new JsonStore(session.Root);
        var saved=(await store.LoadAsync<ConfirmedRoster>("confirmed/2026-12.json")).Value!;
        var debt=Assert.Single(saved.EndPositions.QueueDeferred.SelectMany(pair=>pair.Value),turn=>turn.WorkerId==I("A"));
        Assert.Equal((I("A"),D(fixedMorning?31:30),DeferredReason.Weekday),(debt.WorkerId,debt.FirstSkippedDate,debt.Reason));
        Assert.Contains(debt,saved.EndPositions.QueueDeferred[am.Id]);
        Assert.Equal(new[]{pm.Id},debt.AdditionalTrackIds);
        var reloaded=new SettingsViewModel(session.Root);await reloaded.LoadAsync();
        var january=ViewModel(reloaded);
        Assert.True(await january.OpenMonthAsync("2027-01"),january.Message);
        var reloadedDebt=Assert.Single(january.Positions!.QueueDeferred.SelectMany(pair=>pair.Value),turn=>turn.WorkerId==I("A"));
        Assert.Equal(new[]{pm.Id},reloadedDebt.AdditionalTrackIds);
        Assert.True(january.AcceptPositions(january.Positions));
        Assert.True(await january.GenerateAsync(),january.Message);
        var paid=Assert.Single(january.Draft!.Cells,cell=>cell.FulfillsDeferredTurn);
        Assert.Equal((first,pm.Id,I("A")),(paid.Date,paid.TrackId,paid.WorkerId));
        if(fixedMorning)
        {
            var fixedCell=Assert.Single(january.Draft.Cells,cell=>cell.TrackId==am.Id);
            Assert.Equal((I("B"),true),(fixedCell.WorkerId,fixedCell.IsFixedWeekday));
            Assert.Equal(I("C"),Assert.Single(january.Draft.Cells,cell=>cell.TrackId==night.Id).WorkerId);
        }
        else Assert.Equal((I("C"),false),january.Draft.Cells.Where(cell=>cell.TrackId==pm.Id&&cell.Date==first.AddDays(7))
            .Select(cell=>(cell.WorkerId,cell.FulfillsDeferredTurn)).Single());
        var remaining=january.Draft.EndPositions.QueueDeferred.SelectMany(pair=>pair.Value.Select(turn=>(pair.Key,turn)))
            .Where(entry=>entry.turn.WorkerId==I("A"));
        if(fixedMorning)
        {
            var newNightTurn=Assert.Single(remaining);
            Assert.Equal((night.Id,first,DeferredReason.Shift),(newNightTurn.Key,newNightTurn.turn.FirstSkippedDate,newNightTurn.turn.Reason));
        }
        else Assert.Empty(remaining);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task OneTurnSurvivesConfirmationAndReload(bool automatic)=>UiThread.Run(async()=>
    {
        var (settings,opening,am,pm)=Setup(automatic);
        var january=new DateOnly(2027,1,1);
        settings=WorkOnly(settings,[Work(D(29),am,pm),Work(D(30),am,pm),Work(D(31),am,pm),
            Work(january,pm),Work(january.AddDays(3),pm),Work(january.AddDays(7),pm)]);
        settings=Restrict(settings,pm,[DayOfWeek.Monday,DayOfWeek.Friday]);
        var session=await Session(settings,opening);
        var december=ViewModel(session);
        await Create(december,opening);
        Assert.Equal(new[]{I("B"),I("C"),I("D")},december.Draft!.Cells.Where(c=>c.TrackId==am.Id).OrderBy(c=>c.Date).Select(c=>c.WorkerId));
        Assert.Equal(new[]{I("C"),I("D"),I("B")},december.Draft.Cells.Where(c=>c.TrackId==pm.Id).OrderBy(c=>c.Date).Select(c=>c.WorkerId));
        Assert.True(await december.ConfirmAsync(),december.Message);
        var stored=(await new JsonStore(session.Root).LoadAsync<ConfirmedRoster>("confirmed/2026-12.json")).Value!;
        var storedDebt=Assert.Single(stored.EndPositions.QueueDeferred.SelectMany(pair=>pair.Value));
        Assert.Equal((I("A"),D(29),DeferredReason.Shift,DeferredReasons.Weekday),
            (storedDebt.WorkerId,storedDebt.FirstSkippedDate,storedDebt.Reason,storedDebt.AdditionalReasons));
        var reopened=new SettingsViewModel(session.Root);await reopened.LoadAsync();
        var next=ViewModel(reopened);
        Assert.True(await next.OpenMonthAsync("2027-01"),next.Message);
        var carried=next.Positions!;
        Assert.Equal(I("A"),carried.QueueNext[am.Id]);Assert.Equal(I("C"),carried.QueueNext[pm.Id]);
        var debt=Assert.Single(carried.QueueDeferred.SelectMany(pair=>pair.Value));
        Assert.Equal((I("A"),D(29),DeferredReason.Shift),(debt.WorkerId,debt.FirstSkippedDate,debt.Reason));
        Assert.Equal(storedDebt.AdditionalReasons,debt.AdditionalReasons);
        Assert.Equal(new[]{pm.Id},storedDebt.AdditionalTrackIds);
        Assert.Equal(storedDebt.AdditionalTrackIds!.AsEnumerable(),debt.AdditionalTrackIds!);
        Assert.True(next.AcceptPositions(carried));
        Assert.True(await next.GenerateAsync(),next.Message);
        var cells=next.Draft!.Cells.OrderBy(c=>c.Date).ToArray();
        Assert.Equal((january,I("A"),true),(cells[0].Date,cells[0].WorkerId,cells[0].FulfillsDeferredTurn));
        Assert.Equal(january.AddDays(3),cells[1].Date);
        Assert.False(cells[1].FulfillsDeferredTurn);
        if(!automatic)Assert.Equal(I("C"),cells[1].WorkerId);
        Assert.Empty(next.Draft.EndPositions.QueueDeferred.SelectMany(pair=>pair.Value));
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task FixedMorningIsUnavailableToTheAfternoonAndCannotTriggerConcentration(bool automatic)=>UiThread.Run(async()=>
    {
        var (settings,opening,am,pm)=Setup(automatic);
        settings=WorkOnly(settings,[Work(D(24),am,pm),Work(D(31),am,pm)]) with
        {
            Workers=settings.Workers.Select(w=>w.Id==I("A")?w:w with {AvailableShiftTypeIds=[am.QueueShiftTypeId!]}).ToArray(),
            Rules=[..settings.Rules,Rule(RuleKind.FixedWeekday,new FixedWeekdayParams(I("A"),[DayOfWeek.Thursday],am.Id),Severity.Required)]
        };
        var window=await Window(settings,opening);window.Show();
        try
        {
            Assert.True(await window.Roster.OpenMonthAsync("2026-12"));
            window.Navigate("Roster");await window.LastNavigation;
            var page=Assert.IsType<SimpleRosterPage>(((ContentControl)window.FindName("PageHost")).Content);
            await page.Ready;
            UiThread.Click(window,"GenerateRoster");await page.LastOperation;
            Assert.Equal("오후 근무에 1명이 더 필요합니다",UiThread.Find<TextBlock>(window,"PreflightTitle_1").Text);
            Assert.Contains("오후 1자리, 가능 0명",UiThread.Find<TextBlock>(window,"PreflightDetail_1").Text);
            Assert.Throws<KeyNotFoundException>(()=>UiThread.Find<TextBlock>(window,"PreflightTitle_2"));
        }
        finally{window.Close();}
    });

    [Fact]
    public Task FirstFormExplainsWhenAnEarlierShiftSendsSomeoneAheadOfTheRegularTurn()=>UiThread.Run(async()=>
    {
        var (settings,opening,am,pm)=Setup(false);
        settings=Restrict(WorkOnly(settings,[Work(D(31),am,pm)]),pm,null);
        var window=await Window(settings,opening);window.Show();
        try
        {
            window.Roster.SelectInitialPositions=null;
            Assert.True(await window.Roster.OpenMonthAsync("2026-12"),window.Roster.Message);
            window.Navigate("Roster");await window.LastNavigation;
            var page=Assert.IsType<SimpleRosterPage>(((ContentControl)window.FindName("PageHost")).Content);
            await page.Ready;
            UiThread.Click(window,"GenerateRoster");
            var watch=System.Diagnostics.Stopwatch.StartNew();
            while(!AppModal.IsOpen(window)&&!page.LastOperation.IsCompleted&&watch.ElapsedMilliseconds<3000)await Task.Delay(16);
            Assert.True(AppModal.IsOpen(window));
            var morning=UiThread.Find<ComboBox>(window,"InitialNext_"+am.Id);
            Assert.Equal(I("B"),morning.SelectedValue);
            Assert.Equal(I("C"),UiThread.Find<ComboBox>(window,"InitialNext_"+pm.Id).SelectedValue);
            var note=UiThread.Find<TextBlock>(window,"InitialPriority_"+pm.Id);
            Assert.Equal("정규 차례 가상C · 12월 31일 첫 배정 가상A (오전에서 빠진 차례 우선)",note.Text);
            morning.SelectedValue=I("D");Assert.Equal(Visibility.Collapsed,note.Visibility);
            morning.SelectedValue=I("B");Assert.Equal(Visibility.Visible,note.Visibility);
            UiThread.Click(window,"SaveInitialPositions");
            await page.LastOperation;
            Assert.Equal(I("A"),window.Roster.Draft!.Snapshot.OpeningPositions.QueueNext[am.Id]);
            var actual=Assert.Single(window.Roster.Draft!.Cells,c=>c.TrackId==pm.Id);
            Assert.Equal((D(31),I("A"),true),(actual.Date,actual.WorkerId,actual.FulfillsDeferredTurn));
        }
        finally{window.Close();}
    });

    [Fact]
    public Task SavedDesignRosterDisplaysTheGoldenCountsAndDates()=>UiThread.Run(async()=>
    {
        string[] days=["FAE","CHB","HCG","FDE","CAG","HEF","ABG","CEA","HDF","EHG",
            "BDF","EAC","AFG","HCB","EHG","CDA","HFG","CFA","HEG","EAC",
            "EBF","ACG","HDF","AEG","HBF","ECG","ACF","HDG","CEA","HBF","EHG"];
        var (settings,positions)=ShiftAvailabilityFlowTests.Setup();
        var types=settings.ShiftTypes;
        settings=settings with {Workers=settings.Workers.Select((w,i)=>w with
        {
            AvailableDays=i is 1 or 3?[DayOfWeek.Monday,DayOfWeek.Wednesday,DayOfWeek.Friday]:null,
            AvailableShiftTypeIds=i switch {3=>[types[1].Id],6=>[types[2].Id],7=>[types[0].Id,types[1].Id],_=>null}
        }).ToArray()};
        var w=await Window(settings,positions);w.Show();
        try
        {
            var cells=days.SelectMany((people,day)=>people.Select((who,type)=>
                new RosterCell(D(day+1),I(who.ToString()),types[type].Id,settings.Tracks[type].Id,CellState.Shift,CellOrigin.Manual))).ToArray();
            var draft=new DraftRoster("2026-12",cells,new(w.Session.Current,positions,[],42,new([],[])),
                positions,[],[],new(OutputLayout.Calendar,PaperKind.A4,PageOrientation.Landscape,null,new Dictionary<string,string>()));
            await new JsonStore(w.Session.Root).SaveAsync("drafts/2026-12.json",draft);
            Assert.True(await w.Roster.OpenMonthAsync("2026-12"),w.Roster.Message);
            w.Navigate("Roster");await w.LastNavigation;
            UiThread.Click(w,"OpenCountDetails");
            Assert.Equal("8명",UiThread.Find<TextBlock>(w,"CountDetailsPeople").Text);
            foreach(var (id,count) in new[]{("A",13),("B",7),("C",13),("D",6),("E",14),("F",13),("G",13),("H",14)})
                Assert.Equal(count+"회",UiThread.Find<TextBlock>(w,"Count_"+I(id)).Text);
            UiThread.Click(w,"CountDetails_"+I("D"));
            Assert.Equal("6회",UiThread.Find<TextBlock>(w,"CountType_"+types[1].Id).Text);
            Assert.Equal("–",UiThread.Find<TextBlock>(w,"CountType_"+types[0].Id).Text);
            Assert.Equal("–",UiThread.Find<TextBlock>(w,"CountType_"+types[2].Id).Text);
            Assert.Equal("12/4 (금) · 12/9 (수) · 12/11 (금) · 12/16 (수) · 12/23 (수) · 12/28 (월)",
                UiThread.Find<TextBlock>(w,"CountActualDates").Text);
            Assert.Equal("93회",UiThread.Find<TextBlock>(w,"CountGrandTotal").Text);
            foreach(var type in types)Assert.Equal("31",UiThread.Find<TextBlock>(w,"CountGrandType_"+type.Id).Text);
            Assert.Equal("월수금 · 오후만",UiThread.Find<TextBlock>(w,"CountWorkCondition").Text);
            UiThread.Click(w,"CountDetails_"+I("G"));
            Assert.Equal("13회",UiThread.Find<TextBlock>(w,"CountType_"+types[2].Id).Text);
            Assert.Equal("12/3 (목) · 12/5 (토) · 12/7 (월) · 12/10 (목) · 12/13 (일) · 12/15 (화) · 12/17 (목) · 12/19 (토) · 12/22 (화) · 12/24 (목) · 12/26 (토) · 12/28 (월) · 12/31 (목)",
                UiThread.Find<TextBlock>(w,"CountActualDates").Text);
            UiThread.Click(w,"CountOpenAvailability");await w.LastNavigation;
            var popup=UiThread.Find<System.Windows.Controls.Primitives.Popup>(w,"WorkerWeekdayEditor");
            Assert.True(popup.IsOpen);
            Assert.Equal("모든 요일 · 야간만",UiThread.Find<TextBlock>(popup,"WorkerAvailabilitySummary").Text);
        }
        finally{w.Close();}
    });

    private static RosterViewModel ViewModel(SettingsViewModel session)=>new(session){Confirm=_=>true,GenerateOperation=SimpleGenerationPolicy.Generate};
    private static (Settings Settings, StartPositions Opening,PatternTrack Morning,PatternTrack Afternoon) Setup(bool automatic,int shifts=2)
    {
        var card=SimpleSettingsMapper.Preset(SimpleDay.Weekday,shifts==3?ShiftPreset.Three:ShiftPreset.Two);
        card=card with {Shifts=[card.Shifts[0] with {Name="오전",Start=new(6,0),End=new(14,0)},
            card.Shifts[1] with {Name="오후",Start=new(14,0),End=new(22,0),Label="저"},
            ..card.Shifts.Skip(2).Select(shift=>shift with {Start=new(22,0),End=new(6,0)})]};
        var settings=Basic(4);
        settings=settings with {Workers=settings.Workers.Select(w=>w with {Name="가상"+w.Name}).ToArray()};
        var (s,p)=SimpleSettingsMapper.Write(settings,EmptyPositions,[card],new(false,false,false),automatic,ScheduleGrouping.AllTogether);
        var am=s.Tracks[0];var pm=s.Tracks[1];
        return (s,p with {QueueNext=new Dictionary<string,string>{{am.Id,I("A")},{pm.Id,I("C")}}},am,pm);
    }
    private static Settings Restrict(Settings settings,PatternTrack pm,IReadOnlyList<DayOfWeek>? days)=>settings with
    {
        Workers=settings.Workers.Select(w=>w.Id==I("A")?w with {AvailableDays=days,AvailableShiftTypeIds=[pm.QueueShiftTypeId!]}:w).ToArray()
    };
    private static Settings WorkOnly(Settings s,DateException[] dates)=>
        s with {DayClasses=s.DayClasses.Select(c=>c with {Working=false}).ToArray(),DateExceptions=dates};
    private static DateException Work(DateOnly date,params PatternTrack[] tracks)=>new(date,DateExceptionKind.Work,tracks.Select(t=>t.Id).ToArray(),[]);
}
