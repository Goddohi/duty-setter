using System.Windows.Controls;
using DutySetter.App.ViewModels;
using DutySetter.App.Views;

namespace DutySetter.App.UiTests;

public class QaStep4RecheckTests
{
    private static async Task<MainWindow> ConfiguredWindow()
    {
        var window=new MainWindow(UiThread.Root(),false);window.ConfirmUnsavedChanges=_=>true;
        Assert.True(window.Session.Change(Own()));foreach(var t in window.Session.Current.Tracks.ToArray())Assert.True(window.Session.PutTrack(t,t.QueueWorkerIds[0]));Assert.True(await window.Session.SaveAsync());return window;
    }
    private static async Task HeaderSave(MainWindow window)
    {
        UiThread.Click(window,"SaveSettings");while(window.Session.Busy)await Task.Delay(10);Assert.False(window.Session.Dirty,window.Session.Message);
    }
    [Fact] public Task QueueDemandOnlyHeaderSavePreservesAllRuleValues()=>UiThread.Run(async()=>{
        var window=await ConfiguredWindow();try
        {
            var before=window.Session.Current.Rules;var daily=before.Single(r=>r.Kind==RuleKind.DailyStaffing);Assert.False(daily.Enabled);Assert.Equal(Severity.Required,daily.Severity);
            window.Navigate("Rules");UiThread.Find<ComboBox>(window,"DemandTrack").SelectedValue=I("week");UiThread.Find<TextBox>(window,"DemandCount").Text="2";await HeaderSave(window);
            Assert.Equal(2,window.Session.Current.Tracks.Single(t=>t.Id==I("week")).PeoplePerDay);Assert.False(window.Session.Current.Rules.Single(r=>r.Kind==RuleKind.DailyStaffing).Enabled);Assert.Equal(Severity.Required,window.Session.Current.Rules.Single(r=>r.Kind==RuleKind.DailyStaffing).Severity);
            var reload=new SettingsViewModel(window.Session.Root);await reload.LoadAsync();Assert.Equal(2,reload.Current.Tracks.Single(t=>t.Id==I("week")).PeoplePerDay);Assert.Equivalent(before,reload.Current.Rules,strict:true);
        }finally{window.Close();}
    });
    [Fact] public Task PatternDemandOnlyPreservesStaffingStrengthAndActivation()=>UiThread.Run(async()=>{
        var vm=new SettingsViewModel(UiThread.Root());Assert.True(vm.Change(Pattern()));Assert.True(vm.PutTrack(vm.Current.Tracks[0],null));var page=new RulesPage(vm);
        UiThread.Find<ComboBox>(page,"DemandTrack").SelectedValue=I("pattern");UiThread.Find<ComboBox>(page,"DemandShift").SelectedValue=I("morning");UiThread.Find<TextBox>(page,"DemandCount").Text="2";Assert.True(await vm.SaveAsync());
        var reload=new SettingsViewModel(vm.Root);await reload.LoadAsync();var rule=reload.Current.Rules.Single(r=>r.Kind==RuleKind.DailyStaffing);Assert.False(rule.Enabled);Assert.Equal(Severity.Required,rule.Severity);
        Assert.Equal(new StaffingDemand(DayClass.Weekday,I("pattern"),I("morning"),2),Assert.Single(Assert.IsType<DailyStaffingParams>(rule.Params).Demands));
    });
    [Fact] public Task MixedRuleAndDemandChangesBothPersistWithoutTouchingOtherRules()=>UiThread.Run(async()=>{
        var window=await ConfiguredWindow();try
        {
            window.Navigate("Rules");var list=UiThread.Find<ListBox>(window,"RuleList");list.SelectedItem=list.Items.Cast<ListBoxItem>().Single(i=>((RuleConfig)i.Tag).Kind==RuleKind.MaxConsecutiveWork);
            UiThread.Find<CheckBox>(window,"RuleEnabled").IsChecked=true;UiThread.Find<ComboBox>(window,"RuleSeverity").SelectedValue="Required";UiThread.Find<TextBox>(window,"RuleNumber").Text="5";
            UiThread.Find<ComboBox>(window,"DemandTrack").SelectedValue=I("week");UiThread.Find<TextBox>(window,"DemandCount").Text="2";await HeaderSave(window);
            var reload=new SettingsViewModel(window.Session.Root);await reload.LoadAsync();var max=reload.Current.Rules.Single(r=>r.Kind==RuleKind.MaxConsecutiveWork);Assert.True(max.Enabled);Assert.Equal(Severity.Required,max.Severity);Assert.Equal(5,Assert.IsType<MaxConsecutiveParams>(max.Params).Days);Assert.Equal(2,reload.Current.Tracks.Single(t=>t.Id==I("week")).PeoplePerDay);
            var daily=reload.Current.Rules.Single(r=>r.Kind==RuleKind.DailyStaffing);Assert.False(daily.Enabled);Assert.Equal(Severity.Required,daily.Severity);
        }finally{window.Close();}
    });
    [Fact] public Task ExplicitRuleApplyStillAppliesItsVisibleValues()=>UiThread.Run(()=>{
        var vm=new SettingsViewModel(UiThread.Root());var page=new RulesPage(vm);UiThread.Click(page,"ApplyRule");var daily=vm.Current.Rules.Single(r=>r.Kind==RuleKind.DailyStaffing);Assert.True(daily.Enabled);Assert.Equal(Severity.Recommended,daily.Severity);return Task.CompletedTask;
    });
    [Fact] public Task OrdinaryPatternPageFirstCreationSetsSixDayRecommendedDefault()=>UiThread.Run(async()=>{
        var vm=new SettingsViewModel(UiThread.Root());Assert.True(vm.Change(Pattern() with{Tracks=[]}));Assert.False(vm.Current.Rules.Single(r=>r.Kind==RuleKind.MaxConsecutiveWork).Enabled);
        var page=new PatternPage(vm);Assert.False(vm.Current.Rules.Single(r=>r.Kind==RuleKind.MaxConsecutiveWork).Enabled); // opening a page alone must not change policy.
        foreach(var type in new[]{"morning","mid","night","off"}){UiThread.Find<ComboBox>(page,"StepShift").SelectedValue=type=="off"?"off":I(type);UiThread.Find<TextBox>(page,"StepDays").Text="2";UiThread.Click(page,"AddStep");}
        UiThread.Click(page,"ApplyTrack");Assert.Single(vm.Current.Tracks);var rule=vm.Current.Rules.Single(r=>r.Kind==RuleKind.MaxConsecutiveWork);Assert.True(rule.Enabled);Assert.Equal(Severity.Recommended,rule.Severity);Assert.Equal(6,Assert.IsType<MaxConsecutiveParams>(rule.Params).Days);Assert.True(await vm.SaveAsync());
        var reload=new SettingsViewModel(vm.Root);await reload.LoadAsync();var saved=reload.Current.Rules.Single(r=>r.Kind==RuleKind.MaxConsecutiveWork);Assert.True(saved.Enabled);Assert.Equal(6,Assert.IsType<MaxConsecutiveParams>(saved.Params).Days);Assert.Equal(Severity.Recommended,saved.Severity);
    });
    [Theory] [InlineData(false)] [InlineData(true)]
    public Task WorkerSelectionUsesSameDiscardConfirmationAsNavigation(bool discard)=>UiThread.Run(async()=>{
        var window=await ConfiguredWindow();try
        {
            window.Navigate("Workers");var list=UiThread.Find<ListBox>(window,"WorkerList");var a=list.Items.Cast<ListBoxItem>().Single(i=>((Worker)i.Tag).Id==I("A"));var b=list.Items.Cast<ListBoxItem>().Single(i=>((Worker)i.Tag).Id==I("B"));list.SelectedItem=a;
            UiThread.Find<TextBox>(window,"WorkerName").Text="수정한 A";int confirmations=0;window.ConfirmUnsavedChanges=_=>{confirmations++;return discard;};list.SelectedItem=b;
            Assert.Equal(1,confirmations);Assert.Same(discard?b:a,list.SelectedItem);Assert.Equal(discard?"B":"수정한 A",UiThread.Find<TextBox>(window,"WorkerName").Text);Assert.Equal(!discard,window.Session.HasPendingInputs);
            await HeaderSave(window);var reload=new SettingsViewModel(window.Session.Root);await reload.LoadAsync();Assert.Equal(discard?"A":"수정한 A",reload.Current.Workers.Single(w=>w.Id==I("A")).Name);Assert.Equal("B",reload.Current.Workers.Single(w=>w.Id==I("B")).Name);
        }finally{window.ConfirmUnsavedChanges=_=>true;window.Close();}
    });
}
