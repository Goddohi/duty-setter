using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DutySetter.App.ViewModels;
using DutySetter.App.Views;

namespace DutySetter.App.UiTests;

public class SettingsControlsTests
{
    [Fact] public Task PolicyControlsFourTogglesCriteriaAndModeRoundTrip()=>UiThread.Run(async()=>{
        var vm=new SettingsViewModel(UiThread.Root());Assert.True(vm.Change(Own()));foreach(var t in vm.Current.Tracks.ToArray())Assert.True(vm.PutTrack(t,t.QueueWorkerIds[0]));
        var page=new SchedulePolicyPage(vm);UiThread.Find<ComboBox>(page,"ScheduleMode").SelectedValue="Fairness";UiThread.Find<ComboBox>(page,"CarryMode").SelectedValue="Equalize";
        foreach(var id in new[]{"AdjustmentEnabled","CorrectLeaveDaysNextMonth","AllowMultipleShiftsPerDay"})UiThread.Find<CheckBox>(page,id).IsChecked=true;
        UiThread.Click(page,"ApplyPolicy");Assert.Equal(ScheduleMode.Fairness,vm.Current.Mode);Assert.Equal(CarryMode.Equalize,vm.Current.Carry);Assert.True(vm.Current.AdjustmentEnabled);Assert.True(vm.Current.CorrectLeaveDaysNextMonth);Assert.True(vm.Current.AllowMultipleShiftsPerDay);
        Assert.True(vm.Current.Fairness.Total.Enabled);Assert.True(vm.Current.Fairness.WeekendHoliday.Enabled);Assert.True(vm.Current.Fairness.PerShiftType.Enabled);Assert.True(vm.Current.Fairness.Hours.Enabled);
        UiThread.Find<CheckBox>(page,"FairTotal").IsChecked=false;UiThread.Find<ComboBox>(page,"ScheduleMode").SelectedValue="Sequential";UiThread.Click(page,"ApplyPolicy");UiThread.Find<ComboBox>(page,"ScheduleMode").SelectedValue="Fairness";UiThread.Click(page,"ApplyPolicy");Assert.False(vm.Current.Fairness.Total.Enabled);Assert.True(await vm.SaveAsync());
        var again=new SettingsViewModel(vm.Root);await again.LoadAsync();Assert.True(again.Current.AdjustmentEnabled);Assert.False(again.Current.Fairness.Total.Enabled);Assert.Equal(2,again.Current.MaxShiftsPerDay);
    });
    [Fact] public Task PatternControlsEditStageAndHolidayCoverageNotice()=>UiThread.Run(async()=>{
        var vm=new SettingsViewModel(UiThread.Root());Assert.True(vm.Change(Pattern()));Assert.True(vm.PutTrack(vm.Current.Tracks[0],null));
        var page=new PatternPage(vm);UiThread.Find<ListBox>(page,"TrackList").SelectedIndex=0;UiThread.Find<ListBox>(page,"PatternSteps").SelectedIndex=0;UiThread.Find<TextBox>(page,"StepDays").Text="3";UiThread.Click(page,"UpdateStep");UiThread.Click(page,"ApplyTrack");
        Assert.Equal(3,vm.Current.Tracks[0].Steps[0].Days);Assert.True(await vm.SaveAsync());var again=new SettingsViewModel(vm.Root);await again.LoadAsync();Assert.Equal(3,again.Current.Tracks[0].Steps[0].Days);
        var holidays=new HolidaysPage(vm);UiThread.Find<DatePicker>(holidays,"HolidayDate").SelectedDate=new DateTime(2029,1,1);Assert.Contains("휴일 정보 미포함",UiThread.Find<TextBlock>(holidays,"HolidayCoverage").Text,StringComparison.Ordinal);
    });
    [Fact] public Task FirstRunFiveStepsSaveAndRestartWithChosenNextPerson()=>UiThread.Run(async()=>{
        var root=UiThread.Root();var window=new MainWindow(root,false);
        foreach(var name in new[]{"김하늘","박지훈","이서연"}){UiThread.Find<TextBox>(window,"WorkerName").Text=name;UiThread.Click(window,"ApplyWorker");}
        UiThread.Click(window,"WizardNext");
        foreach(var name in new[]{"평일당직","토요일당직"}){UiThread.Find<TextBox>(window,"ShiftName").Text=name;UiThread.Click(window,"ApplyShift");}
        UiThread.Click(window,"WizardNext");UiThread.Click(window,"ApplyDays");UiThread.Click(window,"WizardNext");UiThread.Click(window,"CreateDefaultQueues");
        Assert.Equal(2,window.Session.Current.Tracks.Count);Assert.Equal(new[]{DayClass.Weekday,DayClass.Saturday},window.Session.Current.DayClasses.Where(d=>d.Working).Select(d=>d.Class));
        UiThread.Find<ListBox>(window,"TrackList").SelectedIndex=0;var third=window.Session.Current.Workers[2].Id;UiThread.Find<ComboBox>(window,"QueueNext").SelectedValue=third;UiThread.Click(window,"ApplyTrack");
        UiThread.Click(window,"WizardNext");UiThread.Click(window,"WizardNext");while(window.Session.Busy)await Task.Delay(10);
        Assert.False(window.Session.Dirty);Assert.False(window.Session.IsFirstRun);
        var restarted=new SettingsViewModel(root);await restarted.LoadAsync();Assert.Equal(third,restarted.Positions.QueueNext[restarted.Current.Tracks.Single(t=>t.DayClasses.Contains(DayClass.Weekday)).Id]);Assert.Equal(3,restarted.Current.Workers.Count);
        window.Close();
    });
    [Fact] public Task RulesControlsAllSubtypesAndStrengthsPersist()=>UiThread.Run(async()=>{
        var vm=new SettingsViewModel(UiThread.Root());Assert.True(vm.Change(Pattern()));Assert.True(vm.PutTrack(vm.Current.Tracks[0],null));
        foreach(var family in new[]{"ShiftMax","RestAfter","Forbidden","Allowed"})
        {
            var page=new RulesPage(vm);UiThread.Find<ComboBox>(page,"RuleFamily").SelectedValue=family;
            UiThread.Find<ComboBox>(page,"RuleShift").SelectedValue=I("morning");UiThread.Find<ComboBox>(page,"RuleToShift").SelectedValue=I("night");UiThread.Find<TextBox>(page,"RuleNumber").Text="2";
            UiThread.Find<ComboBox>(page,"RuleSeverity").SelectedValue="Required";UiThread.Click(page,"ApplyRule");
        }
        foreach(var family in new[]{"DailyStaffing","Fairness","Unavailable","MaxConsecutiveWork","PatternOrder","PatternRunLength","MinRestHours","DayBalance"})
        {
            var page=new RulesPage(vm);UiThread.Find<ComboBox>(page,"RuleFamily").SelectedValue=family;UiThread.Find<TextBox>(page,"RuleNumber").Text="2";UiThread.Find<CheckBox>(page,"RuleEnabled").IsChecked=true;UiThread.Find<ComboBox>(page,"RuleSeverity").SelectedValue="Required";UiThread.Click(page,"ApplyRule");
            var kind=Enum.Parse<RuleKind>(family);Assert.True(vm.Current.Rules.Single(r=>r.Kind==kind).Enabled);Assert.Equal(Severity.Required,vm.Current.Rules.Single(r=>r.Kind==kind).Severity);
        }
        Assert.Equal(4,vm.Current.Rules.Count(r=>r.Kind==RuleKind.ShiftSpecific));Assert.All(vm.Current.Rules.Where(r=>r.Kind==RuleKind.ShiftSpecific),r=>Assert.Equal(Severity.Required,r.Severity));Assert.True(await vm.SaveAsync());
        var duplicate=vm.Current.Rules.First(r=>r.Kind==RuleKind.ShiftSpecific) with{RuleId=Guid.NewGuid().ToString()};Assert.False(vm.Change(vm.Current with{Rules=vm.Current.Rules.Append(duplicate).ToArray()}));
        var again=new SettingsViewModel(vm.Root);await again.LoadAsync();Assert.Equal(4,again.Current.Rules.Count(r=>r.Kind==RuleKind.ShiftSpecific));
    });
    [Fact] public Task ExceptionControlsDisableAndDiscardDemandForOffAndRestoreInheritance()=>UiThread.Run(async()=>{
        var vm=new SettingsViewModel(UiThread.Root());var s=Own();Assert.True(vm.Change(s));foreach(var t in s.Tracks)Assert.True(vm.PutTrack(t,t.QueueWorkerIds[0]));
        var page=new DateExceptionsPage(vm);UiThread.Find<DatePicker>(page,"ExceptionDate").SelectedDate=D(9).ToDateTime(TimeOnly.MinValue);UiThread.Find<ComboBox>(page,"ExceptionKind").SelectedValue="Work";
        UiThread.Find<CheckBox>(page,"ExceptionTrack_"+I("week")).IsChecked=true;UiThread.Find<ComboBox>(page,"ExceptionDemandTrack").SelectedValue=I("week");UiThread.Find<TextBox>(page,"ExceptionPeople").Text="2";UiThread.Click(page,"AddExceptionDemand");UiThread.Click(page,"ApplyException");
        Assert.Equal(2,Assert.Single(vm.Current.DateExceptions).Demand.Single().Required);
        UiThread.Find<ListBox>(page,"ExceptionList").SelectedIndex=0;UiThread.Find<ComboBox>(page,"ExceptionKind").SelectedValue="Off";Assert.False(UiThread.Find<TextBox>(page,"ExceptionPeople").IsEnabled);UiThread.Click(page,"ApplyException");
        Assert.Empty(Assert.Single(vm.Current.DateExceptions).Demand);UiThread.Find<ListBox>(page,"ExceptionList").SelectedIndex=0;UiThread.Click(page,"DeleteException");Assert.Empty(vm.Current.DateExceptions);Assert.True(await vm.SaveAsync());
    });
    [Fact] public Task ReferencedShiftCannotBeArchivedAndQueueDemandUsesPeoplePerDay()=>UiThread.Run(async()=>{
        var vm=new SettingsViewModel(UiThread.Root());Assert.True(vm.Change(Own()));foreach(var t in vm.Current.Tracks.ToArray())Assert.True(vm.PutTrack(t,t.QueueWorkerIds[0]));
        var page=new ShiftTypesPage(vm);UiThread.Find<ListBox>(page,"ShiftList").SelectedIndex=0;UiThread.Click(page,"ArchiveShift");Assert.False(vm.Current.ShiftTypes[0].Archived);Assert.Contains("참조",vm.Message,StringComparison.Ordinal);
        var rules=new RulesPage(vm);UiThread.Find<ComboBox>(rules,"DemandTrack").SelectedValue=I("week");UiThread.Find<TextBox>(rules,"DemandCount").Text="2";UiThread.Click(rules,"AddDemand");Assert.Equal(2,vm.Current.Tracks.Single(t=>t.Id==I("week")).PeoplePerDay);
        Assert.DoesNotContain(vm.Current.Rules.SelectMany(r=>r.Params is DailyStaffingParams d?d.Demands:[]),d=>d.TrackId==I("week"));Assert.True(await vm.SaveAsync());
    });
    [Fact] public Task RenderShellAndRepresentativePagesForDesignReview()=>UiThread.Run(async()=>{
        var directory=new DirectoryInfo(AppContext.BaseDirectory);while(directory is not null&&!File.Exists(Path.Combine(directory.FullName,"DutySetter.sln")))directory=directory.Parent;
        Assert.NotNull(directory);var artifacts=Path.Combine(directory.FullName,"artifacts","step4","screens");Directory.CreateDirectory(artifacts);
        var window=new MainWindow(UiThread.Root(),false);window.Show();
        foreach(var key in new[]{"FirstRun","Workers","Queue","Policy","Rules"})
        {
            if(key=="Workers")
            {
                var sample=Own();string[] names=["김하늘","박지훈","이서연","정다은","최민준"];
                Assert.True(window.Session.Change(sample with{Workers=sample.Workers.Select((w,i)=>w with{Name=names[i],DisplayOrder=i}).ToArray(),ShiftTypes=sample.ShiftTypes.Select((s,i)=>s with{Name=i==0?"평일당직":"토요일당직"}).ToArray()}));
                foreach(var t in window.Session.Current.Tracks.ToArray())Assert.True(window.Session.PutTrack(t,t.QueueWorkerIds[0]));Assert.True(await window.Session.SaveAsync());
            }
            window.Navigate(key);await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);window.UpdateLayout();
            var surface=(FrameworkElement)window.Content;
            var drawing=new DrawingVisual();using(var dc=drawing.RenderOpen()){dc.DrawRectangle(window.Background,null,new Rect(0,0,surface.ActualWidth,surface.ActualHeight));dc.DrawRectangle(new VisualBrush(surface),null,new Rect(0,0,surface.ActualWidth,surface.ActualHeight));}
            var image=new RenderTargetBitmap((int)surface.ActualWidth,(int)surface.ActualHeight,96,96,PixelFormats.Pbgra32);image.Render(drawing);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));using var stream=File.Create(Path.Combine(artifacts,key+".png"));encoder.Save(stream);
            Assert.InRange(image.PixelWidth,1200,1280);Assert.InRange(image.PixelHeight,700,800);
        }
        window.Close();
    });
}
