using System.Windows.Controls;
using DutySetter.App.ViewModels;
using DutySetter.App.Views;

namespace DutySetter.App.UiTests;

public class QaStep4DefectTests
{
    [Fact] public Task InvalidDateTextCannotReportSuccessfulSaveOfPreviousValue()=>UiThread.Run(async()=>{
        var vm=Configured(UiThread.Root());var page=new WorkersPage(vm);UiThread.Find<ListBox>(page,"WorkerList").SelectedIndex=0;UiThread.Find<DatePicker>(page,"EmploymentStart").Text="잘못된 날짜";
        Assert.True(vm.Dirty);Assert.False(await vm.SaveAsync());Assert.Contains("날짜",vm.Message,StringComparison.Ordinal);
    });
    [Fact] public Task SaveIncludesSelectedPatternStageWithoutSeparateUpdateButton()=>UiThread.Run(async()=>{
        var vm=new SettingsViewModel(UiThread.Root());Assert.True(vm.Change(Pattern()));Assert.True(vm.PutTrack(vm.Current.Tracks[0],null));var page=new PatternPage(vm);
        UiThread.Find<ListBox>(page,"TrackList").SelectedIndex=0;UiThread.Find<ListBox>(page,"PatternSteps").SelectedIndex=0;UiThread.Find<TextBox>(page,"StepDays").Text="3";
        Assert.True(await vm.SaveAsync());var reload=new SettingsViewModel(vm.Root);await reload.LoadAsync();Assert.Equal(3,reload.Current.Tracks[0].Steps[0].Days);
    });
    [Fact] public Task SaveIncludesQueueDemandRowWithoutSeparateAddButton()=>UiThread.Run(async()=>{
        var vm=Configured(UiThread.Root());var page=new RulesPage(vm);UiThread.Find<ComboBox>(page,"DemandTrack").SelectedValue=I("week");UiThread.Find<TextBox>(page,"DemandCount").Text="2";
        Assert.True(await vm.SaveAsync());var reload=new SettingsViewModel(vm.Root);await reload.LoadAsync();Assert.Equal(2,reload.Current.Tracks.Single(t=>t.Id==I("week")).PeoplePerDay);
    });
    [Fact] public Task SaveIncludesExceptionDemandRowWithoutSeparateAddButton()=>UiThread.Run(async()=>{
        var vm=Configured(UiThread.Root());var page=new DateExceptionsPage(vm);UiThread.Find<DatePicker>(page,"ExceptionDate").SelectedDate=D(9).ToDateTime(TimeOnly.MinValue);UiThread.Find<ComboBox>(page,"ExceptionKind").SelectedValue="Work";UiThread.Find<CheckBox>(page,"ExceptionTrack_"+I("week")).IsChecked=true;
        UiThread.Find<ComboBox>(page,"ExceptionDemandTrack").SelectedValue=I("week");UiThread.Find<TextBox>(page,"ExceptionPeople").Text="2";
        Assert.True(await vm.SaveAsync());var reload=new SettingsViewModel(vm.Root);await reload.LoadAsync();Assert.Equal(2,Assert.Single(Assert.Single(reload.Current.DateExceptions).Demand).Required);
    });
    private static SettingsViewModel Configured(string root)
    {
        var vm=new SettingsViewModel(root);Assert.True(vm.Change(Own()));foreach(var t in vm.Current.Tracks.ToArray())Assert.True(vm.PutTrack(t,t.QueueWorkerIds[0]));return vm;
    }
    [Fact] public Task T24_QueueEditorRemovingNextCSelectsD()=>UiThread.Run(async()=>{
        var vm=Configured(UiThread.Root());var track=vm.Current.Tracks.Single(t=>t.Id==I("week"));Assert.True(vm.PutTrack(track,I("C")));var page=new QueueEditor(vm);
        var list=UiThread.Find<ListBox>(page,"TrackList");list.SelectedItem=list.Items.Cast<ListBoxItem>().Single(i=>((PatternTrack)i.Tag).Id==I("week"));UiThread.Find<CheckBox>(page,"Member_"+I("C")).IsChecked=false;UiThread.Click(page,"ApplyTrack");
        Assert.DoesNotContain(I("C"),vm.Current.Tracks.Single(t=>t.Id==track.Id).QueueWorkerIds);Assert.Equal(I("D"),vm.Positions.QueueNext[track.Id]);Assert.True(await vm.SaveAsync());
        var reload=new SettingsViewModel(vm.Root);await reload.LoadAsync();Assert.Equal(I("D"),reload.Positions.QueueNext[track.Id]);
    });
    [Fact] public Task LoseTurnThenReturnFirstBeforeSavePreservesDeferredTurn()=>UiThread.Run(async()=>{
        var vm=Configured(UiThread.Root());var track=vm.Current.Tracks.Single(t=>t.Id==I("week")) with{LeaveTurnPolicy=LeaveTurnPolicy.ReturnFirst};Assert.True(vm.PutTrack(track,I("C")));
        Assert.True(vm.Change(vm.Current,vm.Positions with{QueueDeferred=new Dictionary<string,IReadOnlyList<DeferredTurn>>{{track.Id,[new(I("B"),D(2),1)]}}}));Assert.True(await vm.SaveAsync());
        Assert.True(vm.PutTrack(track with{LeaveTurnPolicy=LeaveTurnPolicy.LoseTurn},I("C")));Assert.True(vm.PutTrack(track,I("C")));Assert.True(await vm.SaveAsync());
        var reload=new SettingsViewModel(vm.Root);await reload.LoadAsync();Assert.Equal(new DeferredTurn(I("B"),D(2),1),Assert.Single(reload.Positions.QueueDeferred[track.Id]));
    });
    [Fact] public Task T24_ArchiveNextCChoosesOldSuccessorDNotFirstA()=>UiThread.Run(async()=>{
        var vm=Configured(UiThread.Root());var track=vm.Current.Tracks.Single(t=>t.Id==I("week"));Assert.True(vm.PutTrack(track,I("C")));Assert.True(await vm.SaveAsync());
        Assert.True(vm.ArchiveWorker(I("C")));Assert.Equal(I("D"),vm.Positions.QueueNext[track.Id]);Assert.True(await vm.SaveAsync());
        var reload=new SettingsViewModel(vm.Root);await reload.LoadAsync();Assert.Equal(I("D"),reload.Positions.QueueNext[track.Id]);
    });
    [Theory] [InlineData(DayOfWeek.Tuesday)] [InlineData(DayOfWeek.Wednesday)] [InlineData(DayOfWeek.Thursday)] [InlineData(DayOfWeek.Friday)] [InlineData(DayOfWeek.Saturday)]
    public Task S12_AllWeekStartsSurviveUnrelatedPolicyApply(DayOfWeek day)=>UiThread.Run(async()=>{
        var vm=Configured(UiThread.Root());Assert.True(vm.Change(vm.Current with{WeekStart=day}));Assert.True(await vm.SaveAsync());var page=new SchedulePolicyPage(vm);
        Assert.Equal(7,UiThread.Find<ComboBox>(page,"WeekStart").Items.Count);Assert.Equal(day.ToString(),UiThread.Find<ComboBox>(page,"WeekStart").SelectedValue);
        UiThread.Find<CheckBox>(page,"AdjustmentEnabled").IsChecked=true;UiThread.Click(page,"ApplyPolicy");Assert.Equal(day,vm.Current.WeekStart);Assert.True(await vm.SaveAsync());
        var reload=new SettingsViewModel(vm.Root);await reload.LoadAsync();Assert.Equal(day,reload.Current.WeekStart);
    });
    [Fact] public Task S46_NewRelationDefaultsToEnabledRequired()=>UiThread.Run(async()=>{
        var vm=Configured(UiThread.Root());var page=new WorkRelationsPage(vm);UiThread.Click(page,"ApplyRelation");var rule=Assert.Single(vm.Current.Rules,r=>r.Kind==RuleKind.WorkRelation);
        Assert.True(rule.Enabled);Assert.Equal(Severity.Required,rule.Severity);Assert.True(await vm.SaveAsync());
    });
    [Fact] public Task S27_WizardPatternEnablesSixDayRecommendedLimit()=>UiThread.Run(()=>{
        var vm=new SettingsViewModel(UiThread.Root());var page=new FirstRunPage(vm);UiThread.Click(page,"WizardPattern");
        var rule=Assert.Single(vm.Current.Rules,r=>r.Kind==RuleKind.MaxConsecutiveWork);Assert.True(rule.Enabled);Assert.Equal(Severity.Recommended,rule.Severity);Assert.Equal(6,Assert.IsType<MaxConsecutiveParams>(rule.Params).Days);return Task.CompletedTask;
    });
    [Fact] public Task UnappliedTextCountsAsDirtyAndNavigationCancelKeepsInput()=>UiThread.Run(()=>{
        var window=new MainWindow(UiThread.Root(),false);window.ConfirmUnsavedChanges=_=>true;
        try
        {
            window.Navigate("Workers");UiThread.Find<TextBox>(window,"WorkerName").Text="아직 반영 안 한 이름";
            Assert.True(window.Session.Dirty);int confirmations=0;window.ConfirmUnsavedChanges=_=>{confirmations++;return false;};window.Navigate("Shifts");
            Assert.Equal(1,confirmations);Assert.Equal("아직 반영 안 한 이름",UiThread.Find<TextBox>(window,"WorkerName").Text);
        }
        finally{window.ConfirmUnsavedChanges=_=>true;window.Close();}
        return Task.CompletedTask;
    });
    [Fact] public Task HeaderSaveIncludesUnappliedWorkerInput()=>UiThread.Run(async()=>{
        var root=UiThread.Root();var window=new MainWindow(root,false);window.ConfirmUnsavedChanges=_=>true;
        try
        {
            window.Navigate("Workers");UiThread.Find<TextBox>(window,"WorkerName").Text="상단 저장한 이름";UiThread.Click(window,"SaveSettings");while(window.Session.Busy)await Task.Delay(10);
            var reload=new SettingsViewModel(root);await reload.LoadAsync();Assert.Equal("상단 저장한 이름",Assert.Single(reload.Current.Workers).Name);Assert.False(window.Session.Dirty);
        }
        finally{window.Close();}
    });
    [Fact] public Task CloseCancelProtectsUnappliedInput()=>UiThread.Run(()=>{
        var window=new MainWindow(UiThread.Root(),false);window.Show();int confirmations=0;window.ConfirmUnsavedChanges=_=>{confirmations++;return false;};
        try
        {
            window.Navigate("Workers");UiThread.Find<TextBox>(window,"WorkerName").Text="닫기 전 입력";window.Close();Assert.Equal(1,confirmations);Assert.True(window.IsVisible);Assert.Equal("닫기 전 입력",UiThread.Find<TextBox>(window,"WorkerName").Text);
        }
        finally{window.ConfirmUnsavedChanges=_=>true;if(window.IsVisible)window.Close();}
        return Task.CompletedTask;
    });
    [Theory] [InlineData(3,3,true)] [InlineData(3,2,false)]
    public Task AC22_WorkerPeriodControlsAndHeaderSaveReload(int start,int end,bool valid)=>UiThread.Run(async()=>{
        var root=UiThread.Root();var window=new MainWindow(root,false);window.ConfirmUnsavedChanges=_=>true;Assert.True(window.Session.Change(Own()));foreach(var t in window.Session.Current.Tracks.ToArray())Assert.True(window.Session.PutTrack(t,t.QueueWorkerIds[0]));Assert.True(await window.Session.SaveAsync());
        try
        {
            window.Navigate("Workers");UiThread.Find<ListBox>(window,"WorkerList").SelectedIndex=0;UiThread.Find<DatePicker>(window,"EmploymentStart").SelectedDate=D(start).ToDateTime(TimeOnly.MinValue);UiThread.Find<DatePicker>(window,"EmploymentEnd").SelectedDate=D(end).ToDateTime(TimeOnly.MinValue);
            UiThread.Click(window,"SaveSettings");while(window.Session.Busy)await Task.Delay(10);var reload=new SettingsViewModel(root);await reload.LoadAsync();var a=reload.Current.Workers.Single(w=>w.Id==I("A"));
            if(valid){Assert.Equal(D(3),a.EmploymentStart);Assert.Equal(D(3),a.EmploymentEnd);}else{Assert.Null(a.EmploymentStart);Assert.Contains("퇴사일",window.Session.Message,StringComparison.Ordinal);Assert.True(window.Session.Dirty);}
        }
        finally{window.Close();}
    });
    [Fact] public Task AC24_RelationPeoplePeriodSeverityControlsAndHeaderSaveReload()=>UiThread.Run(async()=>{
        var root=UiThread.Root();var window=new MainWindow(root,false);window.ConfirmUnsavedChanges=_=>true;Assert.True(window.Session.Change(Own()));foreach(var t in window.Session.Current.Tracks.ToArray())Assert.True(window.Session.PutTrack(t,t.QueueWorkerIds[0]));Assert.True(await window.Session.SaveAsync());
        try
        {
            window.Navigate("Relations");UiThread.Find<ComboBox>(window,"RelationFirst").SelectedValue=I("B");UiThread.Find<ComboBox>(window,"RelationSecond").SelectedValue=I("C");UiThread.Find<ComboBox>(window,"RelationKind").SelectedValue="Separate";
            UiThread.Find<DatePicker>(window,"RelationFrom").SelectedDate=D(2).ToDateTime(TimeOnly.MinValue);UiThread.Find<DatePicker>(window,"RelationTo").SelectedDate=D(3).ToDateTime(TimeOnly.MinValue);UiThread.Find<ComboBox>(window,"RelationSeverity").SelectedValue="Recommended";UiThread.Find<CheckBox>(window,"RelationEnabled").IsChecked=false;
            UiThread.Click(window,"SaveSettings");while(window.Session.Busy)await Task.Delay(10);var reload=new SettingsViewModel(root);await reload.LoadAsync();var rule=Assert.Single(reload.Current.Rules,r=>r.Kind==RuleKind.WorkRelation);var relation=Assert.IsType<WorkRelationParams>(rule.Params);
            Assert.Equal(I("B"),relation.WorkerA);Assert.Equal(I("C"),relation.WorkerB);Assert.Equal(D(2),relation.From);Assert.Equal(D(3),relation.To);Assert.Equal(RelationKind.Separate,relation.Relation);Assert.Equal(Severity.Recommended,rule.Severity);Assert.False(rule.Enabled);
        }
        finally{window.Close();}
    });
}
