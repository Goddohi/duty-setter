using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DutySetter.App.Simple;
using DutySetter.Engine;
using DutySetter.Engine.Carry;
using DutySetter.Engine.Ports;
using static DutySetter.App.UiTests.Step5Fixtures;
namespace DutySetter.App.UiTests;
public class GroupingRecheckTests
{
    // Columns are weekday / Saturday / holiday. Source pointers are deliberately
    // different so ID reuse cannot hide selection of the wrong source card.
    [Theory]
    [InlineData(0,0,"BCD","BCD")][InlineData(0,1,"BCD","BCC")][InlineData(0,2,"BCD","BBD")][InlineData(0,3,"BCD","BBB")]
    [InlineData(1,0,"BCC","BCC")][InlineData(1,1,"BCC","BCC")][InlineData(1,2,"BCC","BBC")][InlineData(1,3,"BCC","BBB")]
    [InlineData(2,0,"CCD","CCD")][InlineData(2,1,"CCD","CCC")][InlineData(2,2,"CCD","CCD")][InlineData(2,3,"CCD","CCC")]
    [InlineData(3,0,"CCC","CCC")][InlineData(3,1,"CCC","CCC")][InlineData(3,2,"CCC","CCC")][InlineData(3,3,"CCC","CCC")]
    public Task AllScheduleTransitionsInheritFirstDayCardPointer(int from,int to,string input,string expected)=>UiThread.Run(async()=>{
        var m=SimpleSettingsMapper.Write(Basic(4),EmptyPositions,Enum.GetValues<SimpleDay>().Select(d=>SimpleSettingsMapper.Preset(d,ShiftPreset.Duty)).ToArray(),new(false,false,false),grouping:(ScheduleGrouping)from);
        var opening=m.Positions with {QueueNext=m.Settings.Tracks.ToDictionary(t=>t.Id,t=>I(input[t.DayClasses.Contains(DayClass.Weekday)?0:t.DayClasses.Contains(DayClass.Saturday)?1:2].ToString()))};
        var w=await Window(m.Settings,opening);try{w.Navigate("Shifts");UiThread.Find<RadioButton>(w,"ScheduleMode_"+to).IsChecked=true;Assert.True(await w.Session.SaveAsync(),w.Session.Message);
            var reload=new DutySetter.App.ViewModels.SettingsViewModel(w.Session.Root);await reload.LoadAsync();Assert.Equal((ScheduleGrouping)to,reload.Current.ScheduleGrouping);
            foreach(var (day,person) in new[]{(DayClass.Weekday,expected[0]),(DayClass.Saturday,expected[1]),(DayClass.Sunday,expected[2]),(DayClass.Holiday,expected[2])})
                Assert.Equal(I(person.ToString()),reload.Positions.QueueNext[Assert.Single(reload.Current.Tracks,t=>t.DayClasses.Contains(day)).Id]);
        }finally{w.Close();}
    });

    [Fact]
    public Task WeekendGroupingInheritsSaturdayParticipantsAndStartWhenReusingHolidayId() => UiThread.Run(async () =>
    {
        var cards = Enum.GetValues<SimpleDay>().Select(day => SimpleSettingsMapper.Preset(day, ShiftPreset.Duty)).ToArray();
        var setup = SimpleSettingsMapper.Write(Basic(4), EmptyPositions, cards, new(false, false, false), grouping: ScheduleGrouping.WeekdaySaturdayTogether);
        var weekdaySaturday = Assert.Single(setup.Settings.Tracks, t => t.DayClasses.Contains(DayClass.Saturday)) with { QueueWorkerIds = [I("A"), I("C")] };
        var holiday = Assert.Single(setup.Settings.Tracks, t => t.DayClasses.Contains(DayClass.Holiday)) with { QueueWorkerIds = [I("B"), I("D")] };
        var opening = setup.Positions with { QueueNext = new Dictionary<string, string> { [weekdaySaturday.Id] = I("C"), [holiday.Id] = I("D") } };
        var w = await Window(setup.Settings with { Tracks = [weekdaySaturday, holiday] }, opening);
        try
        {
            w.Navigate("Shifts");
            await w.LastNavigation;
            UiThread.Find<RadioButton>(w, "ScheduleMode_1").IsChecked = true;
            Assert.True(await w.Session.SaveAsync(), w.Session.Message);

            var reload = new DutySetter.App.ViewModels.SettingsViewModel(w.Session.Root);
            await reload.LoadAsync();
            Assert.Equal(ScheduleGrouping.WeekendTogether, reload.Current.ScheduleGrouping);
            Assert.Equal(ScheduleMode.Sequential, reload.Current.Mode);
            var weekday = Assert.Single(reload.Current.Tracks, t => t.DayClasses.Contains(DayClass.Weekday));
            var weekend = Assert.Single(reload.Current.Tracks, t => t.DayClasses.Contains(DayClass.Saturday));
            Assert.Equal(weekdaySaturday.Id, weekday.Id);
            Assert.Equal(holiday.Id, weekend.Id);
            Assert.Equal([DayClass.Saturday, DayClass.Sunday, DayClass.Holiday], weekend.DayClasses);
            foreach (var track in new[] { weekday, weekend })
            {
                Assert.Equal([I("A"), I("C")], track.QueueWorkerIds);
                Assert.Equal(I("C"), reload.Positions.QueueNext[track.Id]);
            }

            var result = SimpleGenerationPolicy.Generate(new("2026-12", reload.Current, reload.Positions, Seed: 42), null, default);
            Assert.NotNull(result.Draft);
            Assert.Equal(I("C"), Assert.Single(result.Draft.Cells, c => c.Date == D(5) && c.TrackId == weekend.Id).WorkerId);
            Assert.Equal(I("A"), Assert.Single(result.Draft.Cells, c => c.Date == D(6) && c.TrackId == weekend.Id).WorkerId);
            Assert.DoesNotContain(result.Draft.Cells, c => c.WorkerId == I("B") || c.WorkerId == I("D"));
        }
        finally { w.Close(); }
    });

    [Theory][InlineData(0,3,"C")][InlineData(1,2,"D")][InlineData(2,2,"C")]
    public Task SplittingSharedScheduleInheritsCForEveryNewQueue(int mode,int count,string sunday)=>UiThread.Run(async()=>{
        var m=SimpleSettingsMapper.Write(Basic(4),EmptyPositions,[SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Duty)],new(false,false,false),grouping:ScheduleGrouping.AllTogether);var opening=m.Positions with {QueueNext=m.Settings.Tracks.ToDictionary(t=>t.Id,_=>I("C"))};
        var w=await Window(m.Settings,opening);try{w.Navigate("Shifts");UiThread.Find<RadioButton>(w,"ScheduleMode_"+mode).IsChecked=true;Assert.True(await w.Session.SaveAsync(),w.Session.Message);
            var reload=new DutySetter.App.ViewModels.SettingsViewModel(w.Session.Root);await reload.LoadAsync();Assert.Equal(count,reload.Current.Tracks.Count);Assert.All(reload.Current.Tracks,t=>Assert.Equal(I("C"),reload.Positions.QueueNext[t.Id]));
            var generated=SimpleGenerationPolicy.Generate(new("2026-12",reload.Current,reload.Positions,Seed:42),null,default);Assert.NotNull(generated.Draft);string Person(int day)=>reload.Current.Workers.Single(p=>p.Id==Assert.Single(generated.Draft.Cells,c=>c.Date==D(day)&&c.State==CellState.Shift).WorkerId).Name;
            Assert.Equal("C",Person(1));Assert.Equal("C",Person(5));Assert.Equal(sunday,Person(6));Assert.DoesNotContain(generated.Draft.Cells,c=>c.State==CellState.Unfilled);
        }finally{w.Close();}
    });
    [Fact] public Task AllTogetherLegacyPairContinuesAcrossWeekendThroughUi()=>UiThread.Run(async()=>{
        var m=SevenLegacy();var legacy=await Session(m.Settings,m.Positions);var w=new MainWindow(legacy.Root,false){ConfirmUnsavedChanges=_=>true};try{w.Roster.SelectInitialPositions=p=>Task.FromResult<StartPositions?>(p);await w.Session.LoadAsync();w.Navigate("Shifts");UiThread.Find<RadioButton>(w,"ScheduleMode_3").IsChecked=true;Assert.True(await w.Session.SaveAsync(),w.Session.Message);w.Navigate("Roster");var page=(SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content;await page.Ready;UiThread.Click(w,"GenerateRoster");await page.LastOperation;Assert.NotNull(w.Roster.Draft);string Names(int day)=>string.Join(",",w.Roster.Draft.Cells.Where(c=>c.Date==D(day)&&c.State==CellState.Shift).Select(c=>w.Session.Current.Workers.Single(p=>p.Id==c.WorkerId).Name).Order(StringComparer.Ordinal));Assert.Equal("A,C",Names(1));Assert.Equal("B",Names(2));Assert.Equal("F",Names(5));Assert.Equal("G",Names(6));Assert.Equal("A,C",Names(7));Assert.DoesNotContain(w.Roster.Draft.Cells,c=>c.State==CellState.Unfilled);Assert.Equal(6,w.Roster.Draft.Cells.Count(c=>c.WorkerId==I("A")&&c.State==CellState.Shift));Assert.Equal(6,w.Roster.Draft.Cells.Count(c=>c.WorkerId==I("C")&&c.State==CellState.Shift));}finally{w.Close();}
    });
    [Fact] public Task LoadingLegacyTogetherAndSavingWithoutEditingUpgradesFlag()=>UiThread.Run(async()=>{
        var m=SevenLegacy();var store=await Session(m.Settings,m.Positions);var w=new MainWindow(store.Root,false){ConfirmUnsavedChanges=_=>true};try{await w.Session.LoadAsync();Assert.False(((WorkRelationParams)w.Session.Current.Rules.Single(r=>r.Kind==RuleKind.WorkRelation).Params).SharedSlot);w.Navigate("Workers");Assert.True(await w.Session.SaveAsync(),w.Session.Message);var loaded=new DutySetter.App.ViewModels.SettingsViewModel(store.Root);await loaded.LoadAsync();Assert.True(((WorkRelationParams)loaded.Current.Rules.Single(r=>r.Kind==RuleKind.WorkRelation).Params).SharedSlot);Assert.Equal(1,loaded.Current.SchemaVersion);Assert.Equal(m.Positions.QueueNext.OrderBy(p=>p.Key),loaded.Positions.QueueNext.OrderBy(p=>p.Key));}finally{w.Close();}
    });
    [Fact] public Task GroupingSwitchRetainsExplicitZeroExceptionAndOffDay()=>UiThread.Run(async()=>{
        var m=SimpleSettingsMapper.Write(Basic(4),EmptyPositions,[SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Duty),SimpleSettingsMapper.Preset(SimpleDay.Saturday,ShiftPreset.Duty),SimpleSettingsMapper.Preset(SimpleDay.Holiday,ShiftPreset.None)],new(false,false,false));const string oldSat="51a00010-0000-0000-0000-000000000000",common="51a00000-0000-0000-0000-000000000000";var s=m.Settings with {DateExceptions=[new(D(5),DateExceptionKind.Work,[oldSat],[new(oldSat,oldSat,0)]),new(D(10),DateExceptionKind.Off,[],[])]};var w=await Window(s,m.Positions);try{w.Navigate("Shifts");UiThread.Find<RadioButton>(w,"ScheduleMode_2").IsChecked=true;Assert.True(await w.Session.SaveAsync(),w.Session.Message);var e=Assert.Single(w.Session.Current.DateExceptions,x=>x.Date==D(5));Assert.Equal(new[]{common},e.TrackIds);Assert.Equal(new DayDemand(common,common,0),Assert.Single(e.Demand));Assert.Equal(s.DateExceptions[1],w.Session.Current.DateExceptions[1]);}finally{w.Close();}
    });
    [Fact] public void GroupedSettingsBeforePeoplePreserveRolesAndOldFilesDefaultSeparate()
    {
        var card=SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Three);card=card with {Shifts=[card.Shifts[0],card.Shifts[1] with {Count=2},card.Shifts[2] with {Count=3}]};var m=SimpleSettingsMapper.Write(Basic(0),EmptyPositions,[card],new(false,false,false),grouping:ScheduleGrouping.AllTogether);var people=SimpleSettingsMapper.Workers(m.Settings,m.Positions,Basic(6).Workers);Assert.Equal(3,people.Settings.Tracks.Count);Assert.All(people.Settings.Tracks,t=>Assert.Equal(Enum.GetValues<DayClass>(),t.DayClasses));var r=SimpleGenerationPolicy.Generate(new("2026-12",people.Settings,people.Positions,Seed:42),null,default);Assert.NotNull(r.Draft);string Names(string label)=>string.Join(",",r.Draft.Cells.Where(c=>c.Date==D(1)&&c.State==CellState.Shift&&people.Settings.ShiftTypes.Single(t=>t.Id==c.ShiftTypeId).ShortLabel==label).Select(c=>people.Settings.Workers.Single(w=>w.Id==c.WorkerId).Name).Order(StringComparer.Ordinal));Assert.Equal("A",Names("주"));Assert.Equal("B,C",Names("저"));Assert.Equal("D,E,F",Names("야"));var old=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(Basic(4)))!;Assert.Equal(ScheduleGrouping.Separate,old.ScheduleGrouping);Assert.DoesNotContain("ScheduleGrouping",JsonSerializer.Serialize(old));
        var none=SimpleSettingsMapper.Write(Basic(0),EmptyPositions,[],new(false,false,false),grouping:ScheduleGrouping.AllTogether);Assert.Equal(ScheduleGrouping.AllTogether,JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(none.Settings))!.ScheduleGrouping);
    }
    internal static (Settings Settings,StartPositions Positions) SevenLegacy()
    {
        var m=SimpleSettingsMapper.Write(Basic(7),EmptyPositions,[SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Duty),SimpleSettingsMapper.Preset(SimpleDay.Saturday,ShiftPreset.Duty),SimpleSettingsMapper.Preset(SimpleDay.Holiday,ShiftPreset.None)],new(false,false,false));
        return(m.Settings with {Rules=m.Settings.Rules.Append(Rule(RuleKind.WorkRelation,new WorkRelationParams(RelationKind.Together,I("A"),I("C"),null,null),Severity.Required)).ToArray()},m.Positions);
    }
    [Fact] public void SevenPeopleLegacyTogetherIsOneSeatAndNoGapsInStrictMode()
    {
        var m=SevenLegacy();var r=SimpleGenerationPolicy.Generate(new("2026-12",m.Settings,m.Positions,Seed:42),null,default);Assert.NotNull(r.Draft);
        string Names(int d)=>string.Join(",",r.Draft.Cells.Where(c=>c.Date==D(d)&&c.State==CellState.Shift).Select(c=>m.Settings.Workers.Single(w=>w.Id==c.WorkerId).Name).Order(StringComparer.Ordinal));
        Assert.Equal("A,C",Names(1));Assert.Equal("B",Names(2));Assert.Equal("D",Names(3));Assert.Equal("E",Names(4));Assert.Equal("A,C",Names(5));Assert.Equal("F",Names(7));Assert.Equal("G",Names(8));Assert.Equal("A,C",Names(9));Assert.DoesNotContain(r.Draft.Cells,c=>c.State==CellState.Unfilled);Assert.Equal(5,r.Draft.Cells.Count(c=>c.WorkerId==I("A")&&c.State==CellState.Shift));Assert.Equal(5,r.Draft.Cells.Count(c=>c.WorkerId==I("C")&&c.State==CellState.Shift));Assert.True(Assert.IsType<WorkRelationParams>(r.Draft.Snapshot.Settings.Rules.Single(q=>q.Kind==RuleKind.WorkRelation).Params).SharedSlot);
    }
    [Fact] public void ManualLastSharedSeatACSuggestsBNotD()
    {
        var m=SimpleSettingsMapper.Write(Basic(4),EmptyPositions,[SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Duty)],new(false,false,false));var s=m.Settings with {Rules=m.Settings.Rules.Append(Rule(RuleKind.WorkRelation,new WorkRelationParams(RelationKind.Together,I("A"),I("C"),null,null){SharedSlot=true},Severity.Required)).ToArray(),DateExceptions=Enumerable.Range(1,30).Select(d=>new DateException(D(d),DateExceptionKind.Off,[],[])).ToArray()};var track=s.Tracks[0];var p=m.Positions with {QueueNext=new Dictionary<string,string>{{track.Id,I("B")}}};var r=Generator.Generate(new("2026-12",s,p,Seed:42));Assert.NotNull(r.Draft);var c=Assert.Single(r.Draft.Cells,x=>x.State==CellState.Shift);var history=new ConfirmedRoster(r.Draft.YearMonth,[c with {WorkerId=I("A"),Origin=CellOrigin.Manual},c with {WorkerId=I("C"),Origin=CellOrigin.Manual}],r.Draft.Snapshot,r.Draft.EndPositions,r.Draft.Baselines,[],[],r.Draft.Output);
        var current=s with {DateExceptions=[]};
        var recovery=QueueStateRecovery.Recover("2027-01",current,[history]);
        Assert.True(recovery.NeedsConfirmation);
        Assert.Equal(I("D"),recovery.Suggested.QueueNext[track.Id]);
        var proposal=recovery.QueueTurnDifferences[track.Id].RecalculatedWorkerId;
        Assert.Equal(I("B"),proposal);
        var accepted=recovery.Suggested with {QueueNext=new Dictionary<string,string>{{track.Id,proposal}}};
        var next=Generator.Generate(new("2027-01",current,accepted,[history],Seed:42));
        Assert.NotNull(next.Draft);
        Assert.Equal(I("B"),Assert.Single(next.Draft.Cells,x=>x.Date==new DateOnly(2027,1,1)&&x.State==CellState.Shift).WorkerId);
    }
    [Theory][InlineData(0,3,"0|1|2,3","A","A","A")][InlineData(1,2,"0|1,2,3","A","B","A")][InlineData(2,2,"0,1|2,3","A","A","B")][InlineData(3,1,"0,1,2,3","A","B","C")]
    public Task FourScheduleModesShareExactlyOneQueue(int mode,int tracks,string classes,string sat,string sun,string mon)=>UiThread.Run(async()=>{
        var m=SimpleSettingsMapper.Write(Basic(4),EmptyPositions,Enum.GetValues<SimpleDay>().Select(d=>SimpleSettingsMapper.Preset(d,ShiftPreset.Duty)).ToArray(),new(false,false,false));var w=await Window(m.Settings,m.Positions);try{w.Navigate("Shifts");var radio=UiThread.Find<RadioButton>(w,"ScheduleMode_"+mode);radio.IsChecked=true;Assert.True(await w.Session.SaveAsync(),w.Session.Message);var reload=new DutySetter.App.ViewModels.SettingsViewModel(w.Session.Root);await reload.LoadAsync();Assert.Equal(tracks,reload.Current.Tracks.Count);Assert.Equal(classes,string.Join("|",reload.Current.Tracks.Select(t=>string.Join(",",t.DayClasses.Order().Select(d=>(int)d))).Order(StringComparer.Ordinal)));var r=SimpleGenerationPolicy.Generate(new("2026-12",reload.Current,reload.Positions,Seed:42),null,default);Assert.NotNull(r.Draft);string Person(int day)=>reload.Current.Workers.Single(p=>p.Id==Assert.Single(r.Draft.Cells,c=>c.Date==D(day)&&c.State==CellState.Shift).WorkerId).Name;Assert.Equal("A",Person(1));Assert.Equal(sat,Person(5));Assert.Equal(sun,Person(6));Assert.Equal(mon,Person(7));Assert.DoesNotContain(r.Draft.Cells,c=>c.State==CellState.Unfilled);w.Navigate("Workers");w.Navigate("Shifts");Assert.True(UiThread.Find<RadioButton>(w,"ScheduleMode_"+mode).IsChecked);}
        finally{w.Close();}
    });
    [Fact] public Task StaffingMessageContainsDateAndDutyInsteadOfGuid()=>UiThread.Run(async()=>{
        var m=SimpleSettingsMapper.Write(Basic(1),EmptyPositions,[SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Duty)],new(false,false,false));var w=await Window(m.Settings,m.Positions);try{await Create(w.Roster,m.Positions);var c=Assert.Single(w.Roster.Draft!.Cells,x=>x.Date==D(9)&&x.State==CellState.Shift);Assert.True(await w.Roster.EditAsync(c,c with {WorkerId=null,State=CellState.Unfilled}));Assert.Equal("12월 9일(수) 당직: 필요 1명, 배정 0명",Assert.Single(w.Roster.Evaluation!.Violations,v=>v.Kind==RuleKind.DailyStaffing&&v.Dates.Contains(D(9))).MessageKo);}finally{w.Close();}
    });
    [Fact] public Task CountTitleRemainsVisibleWhenShortCardScrolled()=>UiThread.Run(async()=>{
        var fixture=SevenLegacy();var settings=fixture.Settings with {Workers=fixture.Settings.Workers.Select(p=>p with {Name="가상"+p.Name}).ToArray()};var w=await Window(settings,fixture.Positions);w.Width=1100;w.Height=640;w.Show();try{await Create(w.Roster,fixture.Positions);w.Navigate("Roster");await ((SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content).Ready;await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);var title=UiThread.Find<TextBlock>(w,"CountsTitle");var scroll=UiThread.Find<ScrollViewer>(w,"CountsScroll");scroll.ScrollToEnd();w.UpdateLayout();Assert.True(title.IsVisible);Assert.Equal("이번 달 근무 횟수",title.Text);Assert.True(title.ActualHeight+title.Margin.Top+title.Margin.Bottom>=title.DesiredSize.Height-.01);Assert.False(IsInside(title,scroll));var viewport=(ScrollViewer)w.FindName("PageScroll");var point=title.TranslatePoint(new Point(0,0),viewport);Assert.True(point.X+title.ActualWidth<=viewport.ActualWidth+.5,$"Title right={point.X+title.ActualWidth}, viewport={viewport.ActualWidth}");Assert.True(viewport.ScrollableWidth<.5);}finally{w.Close();}
    });
    private static bool IsInside(DependencyObject element,DependencyObject ancestor){for(var p=LogicalTreeHelper.GetParent(element);p is not null;p=LogicalTreeHelper.GetParent(p))if(p==ancestor)return true;return false;}
}



