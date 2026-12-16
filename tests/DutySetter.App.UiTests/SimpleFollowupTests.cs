using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DutySetter.App.Simple;
using DutySetter.Domain.Calendar;
using DutySetter.Engine.Ports;
using static DutySetter.App.UiTests.Step5Fixtures;
namespace DutySetter.App.UiTests;
public class SimpleFollowupTests
{
    [Theory]
    [InlineData(false,1,"A","B","C")]
    [InlineData(true,1,"A","B","C")]
    [InlineData(false,2,"A,B","C","D")]
    [InlineData(true,2,"A,B","C","D")]
    public Task InputOrderKeepsFixedFirstDayWorkers(bool settingsFirst,int morningCount,string morning,string evening,string night)=>UiThread.Run(async()=>{
        var card=SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Three);
        card=card with {Shifts=[card.Shifts[0] with {Count=morningCount},card.Shifts[1],card.Shifts[2]]};
        var mapped=SimpleSettingsMapper.Write(Basic(settingsFirst?0:6),EmptyPositions,[card],new(false,false,false),false);
        if(settingsFirst)mapped=SimpleSettingsMapper.Workers(mapped.Settings,mapped.Positions,Basic(6).Workers);
        var w=await Window(mapped.Settings,mapped.Positions);try{
            // Go through persisted positions and the actual roster generate button.
            await w.Session.LoadAsync();Assert.False(w.Session.ReadOnly);
            w.Navigate("Roster");var page=(SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content;await page.Ready;
            UiThread.Click(w,"GenerateRoster");await page.LastOperation;var draft=w.Roster.Draft;Assert.NotNull(draft);
            Assert.Equal(ScheduleMode.Sequential,draft.Snapshot.Settings.Mode);
            string People(int day,string label)=>string.Join(",",draft.Cells.Where(c=>c.Date==D(day)&&c.State==CellState.Shift&&draft.Snapshot.Settings.ShiftTypes.Single(t=>t.Id==c.ShiftTypeId).ShortLabel==label).Select(c=>draft.Snapshot.Settings.Workers.Single(p=>p.Id==c.WorkerId).Name).Order(StringComparer.Ordinal));
            Assert.Equal(morning,People(1,"주"));Assert.Equal(evening,People(1,"저"));Assert.Equal(night,People(1,"야"));
            Assert.DoesNotContain(draft.Cells,c=>c.Date==D(1)&&c.State==CellState.Unfilled);
            if(morningCount==1){Assert.Equal("B",People(2,"주"));Assert.Equal("C",People(2,"저"));Assert.Equal("D",People(2,"야"));Assert.DoesNotContain(draft.Cells,c=>c.Date==D(2)&&c.State==CellState.Unfilled);}
        }finally{w.Close();}
    });
    private static (Settings Settings,StartPositions Positions) Three(int people=6)
    {
        var two=SimpleSettingsMapper.Write(Basic(0),EmptyPositions,[SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Two)],new(false,false,false));
        var card=SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Three);
        card=card with {Shifts=[card.Shifts[0],card.Shifts[1] with {Count=2},card.Shifts[2] with {Count=3}]};
        var three=SimpleSettingsMapper.Write(two.Settings,two.Positions,[card],new(false,false,false));
        return people==0?three:SimpleSettingsMapper.Workers(three.Settings,three.Positions,Basic(people).Workers);
    }
    [Fact] public void AddingFirstRosterPreservesStoredRoleIdsThroughEngineInput()
    {
        var m=Three();string[] names=["평일 주간","평일 저녁","평일 야간"];
        string[] ids=["51a00000-0000-0000-0000-000000000000","51a00002-0000-0000-0000-000000000000","51a00001-0000-0000-0000-000000000000"];
        for(int i=0;i<3;i++){var track=Assert.Single(m.Settings.Tracks,t=>t.Name==names[i]);Assert.Equal(ids[i],track.QueueShiftTypeId);Assert.Equal(i+1,track.PeoplePerDay);}
        var input=DayResolver.Resolve(D(1),m.Settings).Tracks.SelectMany(t=>t.Demand).ToArray();
        for(int i=0;i<3;i++)Assert.Equal(i+1,Assert.Single(input,d=>d.ShiftTypeId==ids[i]).Required);
        var result=SimpleGenerationPolicy.Generate(new("2026-12",m.Settings,m.Positions,Seed:42),null,default);Assert.NotNull(result.Draft);
        string[][] expected=[["A"],["B","C"],["D","E","F"]];
        for(int i=0;i<3;i++)Assert.Equal(expected[i],result.Draft.Cells.Where(c=>c.Date==D(1)&&c.ShiftTypeId==ids[i]&&c.State==CellState.Shift).Select(c=>m.Settings.Workers.Single(w=>w.Id==c.WorkerId).Name).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(result.Draft.Cells,c=>c.Date==D(1)&&c.State==CellState.Unfilled);
    }
    [Fact] public Task InitialDatePickerTextAndNavigationDoNotDirtySavedSettings()=>UiThread.Run(async()=>{
        var w=await Window(Own() with {Workers=Own().Workers.Select(x=>x with {EmploymentStart=new DateOnly(2024,3,2)}).ToArray()});w.Show();try{
            foreach(var page in new[]{"Workers","Holidays","Shifts","Workers"}){
                w.Navigate(page);await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
                Assert.False(w.Session.Dirty);Assert.False(w.Session.HasPendingInputs);Assert.Null(w.FindName("SaveState"));Assert.Equal("변경 내용 저장",((Button)w.FindName("SaveButton")).Content);
            }
        }finally{w.Close();}
    });
    [Fact] public Task GenuineEditCannotDisplayOldSaveSuccess()=>UiThread.Run(async()=>{
        var w=await Window();try{w.Navigate("Workers");UiThread.Find<TextBox>(w,"WorkerName_"+I("A")).Text="이름 변경";Assert.True(w.Session.Dirty);Assert.Equal("변경 내용 저장 · 수정 중",((Button)w.FindName("SaveButton")).Content);Assert.Equal("변경 내용을 저장해 주세요.",UiThread.Find<TextBlock>(w,"ToastText").Text);}finally{w.Close();}
    });
    [Fact] public Task RequiredPeopleTotalUpdatesImmediately()=>UiThread.Run(async()=>{
        var mapped=SimpleSettingsMapper.Write(Basic(6),EmptyPositions,[SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Three)],new(false,false,false));var w=await Window(mapped.Settings,mapped.Positions);try{
            w.Navigate("Shifts");Assert.Contains(Descendants(w).OfType<TextBlock>(),t=>t.Text=="하루 필요 인원  3명");UiThread.Find<TextBox>(w,"Count_Weekday_0").Text="2";
            Assert.Contains(Descendants(w).OfType<TextBlock>(),t=>t.Text=="하루 필요 인원  4명");Assert.DoesNotContain(Descendants(w).OfType<TextBlock>(),t=>t.Text=="하루 필요 인원  3명");
        }finally{w.Close();}
    });
    [Theory][InlineData("2026-12")][InlineData("2026-08")]
    public Task RosterFitsFiveAndSixWeeksWithoutPageScrolling(string month)=>UiThread.Run(async()=>{
        var mapped=SimpleSettingsMapper.Write(Basic(6),EmptyPositions,Enum.GetValues<SimpleDay>().Select(d=>SimpleSettingsMapper.Preset(d,d==SimpleDay.Weekday?ShiftPreset.Three:ShiftPreset.Two)).ToArray(),new(false,false,false));var w=await Window(mapped.Settings,mapped.Positions);w.Width=1280;w.Height=820;w.Show();try{
            await Create(w.Roster,mapped.Positions,month);w.Navigate("Roster");await ((SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content).Ready;await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);w.UpdateLayout();
            var scroll=(ScrollViewer)w.FindName("PageScroll");Assert.True(scroll.ScrollableHeight<.5,$"{month} outer overflow={scroll.ScrollableHeight}");Assert.Equal("근무표",UiThread.Find<TextBlock>(w,"RosterHeading").Text);
            var calendar=UiThread.Find<ScrollViewer>(w,"CalendarScroll");Assert.True(calendar.ScrollableHeight<.5,$"{month} calendar overflow={calendar.ScrollableHeight}");Assert.True(calendar.ActualHeight>400);
        }finally{w.Close();}
    });
    private static IEnumerable<DependencyObject> Descendants(DependencyObject root){yield return root;foreach(var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())foreach(var value in Descendants(child))yield return value;}
}
