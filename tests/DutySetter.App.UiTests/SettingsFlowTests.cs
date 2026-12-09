using System.Windows.Controls;
using DutySetter.App.ViewModels;
using DutySetter.App.Views;
using DutySetter.Domain.Calendar;
using DutySetter.Domain.Holidays;

namespace DutySetter.App.UiTests;

public class SettingsFlowTests
{
    [Fact] public Task T01_T32_CountNameBoundsArchiveAndDuplicateNameIds()=>UiThread.Run(async()=>{
        var vm=new SettingsViewModel(UiThread.Root());var workers=Enumerable.Range(0,30).Select(i=>Worker("사람"+i) with{DisplayOrder=i}).ToArray();
        Assert.True(vm.Change(vm.Current with{Workers=workers}));Assert.False(vm.Change(vm.Current with{Workers=workers.Append(Worker("31번째")).ToArray()}));
        Assert.True(vm.ArchiveWorker(workers[0].Id));Assert.True(vm.Change(vm.Current with{Workers=vm.Current.Workers.Append(Worker("사람1") with {Id=Guid.NewGuid().ToString()}).ToArray()}));
        Assert.False(vm.Change(vm.Current with{Workers=vm.Current.Workers.Select((w,i)=>i==1?w with{Name=new string('한',51)}:w).ToArray()}));
        Assert.True(vm.Change(vm.Current with{Workers=vm.Current.Workers.Select((w,i)=>i==1?w with{Name=new string('한',50)}:w).ToArray()}));Assert.True(await vm.SaveAsync());
        var again=new SettingsViewModel(vm.Root);await again.LoadAsync();Assert.Equal(30,again.Current.Workers.Count(w=>!w.Archived));
    });
    [Theory] [InlineData(0,false)] [InlineData(.25,false)] [InlineData(.5,true)] [InlineData(24,true)] [InlineData(24.5,false)]
    public Task T02_ShiftControlsValidateHoursAndRestart(double hours,bool accepted)=>UiThread.Run(async()=>{
        var vm=new SettingsViewModel(UiThread.Root());var page=new ShiftTypesPage(vm);
        UiThread.Find<TextBox>(page,"ShiftName").Text=new string('한',20);UiThread.Find<TextBox>(page,"ShortLabel").Text="한글표";UiThread.Find<TextBox>(page,"Hours").Text=hours.ToString();UiThread.Click(page,"ApplyShift");
        Assert.Equal(accepted?1:0,vm.Current.ShiftTypes.Count);if(accepted){Assert.True(await vm.SaveAsync());var again=new SettingsViewModel(vm.Root);await again.LoadAsync();Assert.Equal((decimal)hours,Assert.Single(again.Current.ShiftTypes).Hours);}
    });
    [Fact] public Task AllElevenPagesRenderAndFirstRunHasBothBranches()=>UiThread.Run(async()=>{
        var window=new MainWindow(UiThread.Root(),false);
        foreach(var key in new[]{"FirstRun","Workers","Shifts","Days","Queue","Pattern","Policy","Rules","Holidays","Exceptions","Relations"})window.Navigate(key);
        window.Navigate("FirstRun");Assert.NotNull(UiThread.Find<Button>(window,"WizardPattern"));Assert.NotNull(UiThread.Find<Button>(window,"WizardFairness"));
        UiThread.Click(window,"WizardFairness");Assert.Equal(ScheduleMode.Fairness,window.Session.Current.Mode);Assert.True(window.Session.Current.Fairness.Total.Enabled);Assert.True(await window.Session.SaveAsync());window.Close();
    });
    [Fact] public Task T08_T24_QueueCountOrderPointerAndLoseTurnClearLiveDebt()=>UiThread.Run(async()=>{
        var vm=new SettingsViewModel(UiThread.Root());var s=Own();Assert.True(vm.Change(s));Assert.True(vm.PutTrack(s.Tracks[0],I("C")));Assert.True(vm.PutTrack(s.Tracks[1],I("D")));
        var t=s.Tracks[0] with{QueueWorkerIds=new[]{"C","A","B","D","E"}.Select(I).ToArray(),PeoplePerDay=2,LeaveTurnPolicy=LeaveTurnPolicy.ReturnFirst};Assert.True(vm.PutTrack(t,I("C")));
        Assert.True(vm.Change(vm.Current,vm.Positions with{QueueDeferred=new Dictionary<string,IReadOnlyList<DeferredTurn>>{{t.Id,[new(I("B"),D(2),1)]}}}));Assert.True(await vm.SaveAsync());
        var restarted=new SettingsViewModel(vm.Root);await restarted.LoadAsync();Assert.Equal(I("C"),restarted.Positions.QueueNext[t.Id]);Assert.Equal(2,restarted.Current.Tracks.Single(x=>x.Id==t.Id).PeoplePerDay);Assert.Single(restarted.Positions.QueueDeferred[t.Id]);
        Assert.True(restarted.PutTrack(t with{LeaveTurnPolicy=LeaveTurnPolicy.LoseTurn},I("C")));Assert.Single(restarted.Positions.QueueDeferred[t.Id]);Assert.True(await restarted.SaveAsync());Assert.Empty(restarted.Positions.QueueDeferred[t.Id]);var lost=new SettingsViewModel(vm.Root);await lost.LoadAsync();Assert.Empty(lost.Positions.QueueDeferred[t.Id]);
    });
    [Fact] public Task T04_T31_T38_T39_HolidayDeleteMergeAndOffExceptionDiscardDemand()=>UiThread.Run(async()=>{
        var vm=new SettingsViewModel(UiThread.Root());Assert.True(vm.Change(Own()));foreach(var t in vm.Current.Tracks.ToArray())Assert.True(vm.PutTrack(t,t.QueueWorkerIds[0]));
        var holidays=new HolidaysPage(vm);UiThread.Find<DatePicker>(holidays,"HolidayDate").SelectedDate=D(25).ToDateTime(TimeOnly.MinValue);UiThread.Find<TextBox>(holidays,"HolidayName").Text="회사 성탄절";UiThread.Click(holidays,"ApplyHoliday");Assert.Single(vm.Current.Holidays,h=>h.Date==D(25));
        Assert.True(vm.Change(vm.Current with{Holidays=vm.Current.Holidays.Select(h=>h.Date==D(25)?h with{UserDeleted=true}:h).ToArray()}));
        Assert.True(vm.Change(vm.Current with{DateExceptions=[new(D(9),DateExceptionKind.Work,[I("week")],[new(I("week"),I("weekday"),0)]),new(D(28),DateExceptionKind.Off,[I("week")],[new(I("week"),I("weekday"),2)])]}));
        Assert.Empty(vm.Current.DateExceptions.Single(e=>e.Date==D(28)).Demand);Assert.Empty(DayResolver.Resolve(D(9),vm.Current).Tracks);Assert.Equal(0,vm.Current.DateExceptions.Single(e=>e.Date==D(9)).Demand.Single().Required);Assert.True(await vm.SaveAsync());
        var again=new SettingsViewModel(vm.Root);await again.LoadAsync();Assert.True(again.Current.Holidays.Single(h=>h.Date==D(25)).UserDeleted);Assert.Contains("성탄절",again.Current.Holidays.Single(h=>h.Date==D(25)).Aliases);Assert.False(HolidayCatalog.Covers(2029));
    });
    [Fact] public Task AC3_T14_PatternPhasesPersistAndAdjacentSameStepsRejected()=>UiThread.Run(async()=>{
        var vm=new SettingsViewModel(UiThread.Root());Assert.True(vm.Change(Pattern()));var t=vm.Current.Tracks[0];
        Assert.True(vm.PutTrack(t,null,new Dictionary<string,TrackPosition>{{I("A"),new(0,1)},{I("B"),new(1,1)},{I("C"),new(2,1)},{I("D"),new(3,1)}}));Assert.True(await vm.SaveAsync());
        var again=new SettingsViewModel(vm.Root);await again.LoadAsync();Assert.Equal(new TrackPosition(1,1),again.Positions.Map[I("B")][t.Id]);
        Assert.False(vm.PutTrack(t with{Steps=[new(I("morning"),1),new(I("morning"),1)]},null));
    });
    [Fact] public Task AC21_24_PeriodRelationBoundariesAndModeChoicesPersist()=>UiThread.Run(async()=>{
        var vm=new SettingsViewModel(UiThread.Root());Assert.True(vm.Change(Own()));foreach(var t in vm.Current.Tracks.ToArray())Assert.True(vm.PutTrack(t,t.QueueWorkerIds[0]));
        Assert.False(vm.Change(vm.Current with{Workers=vm.Current.Workers.Select(w=>w.Name=="A"?w with{EmploymentStart=D(3),EmploymentEnd=D(2)}:w).ToArray()}));
        Assert.True(vm.Change(vm.Current with{Workers=vm.Current.Workers.Select(w=>w.Name=="A"?w with{EmploymentStart=D(3),EmploymentEnd=D(3)}:w).ToArray()}));
        var page=new WorkRelationsPage(vm);Assert.NotNull(UiThread.Find<ComboBox>(page,"RelationFirst").SelectedItem);Assert.NotNull(UiThread.Find<ComboBox>(page,"RelationSecond").SelectedItem);Assert.NotEqual(UiThread.Find<ComboBox>(page,"RelationFirst").SelectedItem,UiThread.Find<ComboBox>(page,"RelationSecond").SelectedItem);UiThread.Click(page,"ApplyRelation");Assert.True(vm.Current.Rules.Any(r=>r.Kind==RuleKind.WorkRelation),vm.Message);UiThread.Click(page,"ApplyRelation");Assert.Single(vm.Current.Rules,r=>r.Kind==RuleKind.WorkRelation); // same row is rejected as duplicate.
        Assert.True(vm.SetMode(ScheduleMode.Fairness));Assert.True(vm.Current.FairnessCriteriaInitialized);Assert.True(vm.Change(vm.Current with{Fairness=vm.Current.Fairness with{Hours=new(false,60)}}));Assert.True(vm.SetMode(ScheduleMode.Sequential));Assert.True(vm.SetMode(ScheduleMode.Fairness));Assert.False(vm.Current.Fairness.Hours.Enabled);Assert.True(await vm.SaveAsync());
        var again=new SettingsViewModel(vm.Root);await again.LoadAsync();Assert.Equal(D(3),again.Current.Workers.Single(w=>w.Name=="A").EmploymentStart);Assert.Single(again.Current.Rules,r=>r.Kind==RuleKind.WorkRelation);
    });
}
