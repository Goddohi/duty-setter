using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DutySetter.App.Simple;
using DutySetter.App.ViewModels;
using DutySetter.Domain.Calendar;
using DutySetter.Domain.Defaults;
using DutySetter.Domain.Validation;
using DutySetter.Engine.Ports;
using static DutySetter.App.UiTests.Step5Fixtures;
namespace DutySetter.App.UiTests;

public class SimpleUiTests
{
    private static SimpleRosterPage Page(MainWindow w)=>(SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content;
    private static async Task Save(MainWindow w){Assert.True(await w.Session.SaveAsync(),w.Session.Message);}
    [Fact] public Task FourMenusDefaultsAndNoAdvancedRoutes()=>UiThread.Run(async()=>{
        var w=new MainWindow(UiThread.Root(),false){ConfirmUnsavedChanges=_=>true};try{
            var navigation=(StackPanel)w.FindName("Navigation");Assert.Equal(new[]{"명단","휴일 관리","근무 설정","근무표"},navigation.Children.OfType<Button>().Select(b=>b.Content));
            Assert.All(navigation.Children.OfType<Button>(), button=>Assert.NotEmpty(UiChrome.GetIcon(button)));
            Assert.Throws<ArgumentException>(()=>w.Navigate("Pattern"));Assert.Throws<ArgumentException>(()=>w.Navigate("Output"));
            w.Navigate("Shifts");Assert.Equal("Auto",UiThread.Find<ComboBox>(w,"AssignmentMethod").SelectedValue);Assert.True(UiThread.Find<CheckBox>(w,"NightRest").IsChecked);await Save(w);
            var values=SimpleSettingsMapper.Read(w.Session.Current);Assert.Equal(new[]{ShiftPreset.Three,ShiftPreset.Two,ShiftPreset.Two},values.Select(v=>v.Preset));Assert.Equal(new TimeOnly(7,0),values[0].Shifts[0].Start);Assert.Equal(new TimeOnly(23,0),values[0].Shifts[2].Start);
            Assert.Equal(1,w.Session.Current.SchemaVersion);Assert.Equal(ScheduleMode.Fairness,w.Session.Current.Mode);
        }finally{w.Close();}
    });
    [Theory][InlineData(ShiftPreset.Three,3,"07:00","15:00")][InlineData(ShiftPreset.Two,2,"08:00","20:00")][InlineData(ShiftPreset.Duty,1,"09:00","09:00")][InlineData(ShiftPreset.None,0,"","")]
    public Task PresetsHaveFixedTimesAndCounts(ShiftPreset preset,int count,string start,string end)=>UiThread.Run(async()=>{
        var w=await Window();try{w.Navigate("Shifts");if(preset!=ShiftPreset.None)UiThread.Click(w,"Mode_Weekday_None");UiThread.Click(w,"Mode_Weekday_"+preset);await Save(w);var c=SimpleSettingsMapper.Read(w.Session.Current)[0];Assert.Equal(count,c.Shifts.Count);if(count>0){Assert.Equal(start,c.Shifts[0].Start.ToString("HH:mm"));Assert.Equal(end,c.Shifts[0].End.ToString("HH:mm"));Assert.Equal(1,c.Shifts[0].Count);}
            var reload=new SettingsViewModel(w.Session.Root);await reload.LoadAsync();Assert.Equal(count,SimpleSettingsMapper.Read(reload.Current)[0].Shifts.Count);
        }finally{w.Close();}
    });
    [Theory][InlineData("Auto",ScheduleMode.Fairness)][InlineData("Strict",ScheduleMode.Sequential)]
    public Task MethodRulesAndCustomTimesPersist(string method,ScheduleMode expected)=>UiThread.Run(async()=>{
        var w=await Window(Own() with {AllowMultipleShiftsPerDay=true,MaxShiftsPerDay=2});try{w.Navigate("Shifts");UiThread.Click(w,"Mode_Weekday_Two");UiThread.Find<TextBox>(w,"Start_Weekday_0").Text="06:30";UiThread.Find<TextBox>(w,"Count_Weekday_0").Text="2";UiThread.Find<ComboBox>(w,"AssignmentMethod").SelectedValue=method;UiThread.Find<CheckBox>(w,"HolidayBalance").IsChecked=false;await Save(w);
            var reload=new SettingsViewModel(w.Session.Root);await reload.LoadAsync();Assert.Equal(expected,reload.Current.Mode);var c=SimpleSettingsMapper.Read(reload.Current)[0];Assert.Equal(new TimeOnly(6,30),c.Shifts[0].Start);Assert.Equal(2,c.Shifts[0].Count);Assert.False(SimpleSettingsMapper.ReadRules(reload.Current).HolidayBalance);Assert.Empty(SettingsValidator.ValidateStored(reload.Current));
        }finally{w.Close();}
    });
    [Theory][InlineData("25:00","1")][InlineData("07:00","0")][InlineData("07:00","31")][InlineData("07:00","x")]
    public Task InvalidShiftsDoNotWrite(string time,string count)=>UiThread.Run(async()=>{
        var w=await Window();try{var path=Path.Combine(w.Session.Root,"configuration.json");var before=await File.ReadAllBytesAsync(path);w.Navigate("Shifts");UiThread.Click(w,"Mode_Weekday_Three");UiThread.Find<TextBox>(w,"Start_Weekday_0").Text=time;UiThread.Find<TextBox>(w,"Count_Weekday_0").Text=count;Assert.False(await w.Session.SaveAsync());Assert.Equal(before,await File.ReadAllBytesAsync(path));Assert.True(w.Session.Dirty);}finally{w.Close();}
    });
    [Fact] public Task ModalPeopleDatesRelationsSaveReloadAndArchive()=>UiThread.Run(async()=>{
        var w=await Window();try{w.Navigate("Workers");UiThread.Find<TextBox>(w,"WorkerName_"+I("A")).Text="가상근무자A";UiThread.Find<DateInput>(w,"EmploymentStart_"+I("A")).SelectedDate=D(2).ToDateTime(TimeOnly.MinValue);UiThread.Find<DateInput>(w,"EmploymentEnd_"+I("A")).SelectedDate=D(20).ToDateTime(TimeOnly.MinValue);
            UiThread.Click(w,"AddRelation_"+I("A"));UiThread.Find<RadioButton>(w,"RelationTogether").IsChecked=true;UiThread.Find<ComboBox>(w,"RelationPartner").SelectedValue=I("B");UiThread.Find<DateInput>(w,"RelationFrom").SelectedDate=D(3).ToDateTime(TimeOnly.MinValue);UiThread.Find<DateInput>(w,"RelationTo").SelectedDate=D(9).ToDateTime(TimeOnly.MinValue);UiThread.Click(w,"SaveRelation");await Save(w);
            var reload=new SettingsViewModel(w.Session.Root);await reload.LoadAsync();var person=reload.Current.Workers.Single(w=>w.Id==I("A"));Assert.Equal("가상근무자A",person.Name);Assert.Equal(D(2),person.EmploymentStart);Assert.Equal(D(20),person.EmploymentEnd);var rule=Assert.Single(reload.Current.Rules,r=>r.Kind==RuleKind.WorkRelation);Assert.True(rule.Enabled);Assert.Equal(Severity.Required,rule.Severity);Assert.Equal(new WorkRelationParams(RelationKind.Together,I("A"),I("B"),D(3),D(9)){SharedSlot=true},rule.Params);
            UiThread.Click(w,"DeleteWorker_"+I("B"));await Save(w);Assert.True(w.Session.Current.Workers.Single(x=>x.Id==I("B")).Archived);Assert.DoesNotContain(w.Session.Current.Rules,r=>r.Kind==RuleKind.WorkRelation);
        }finally{w.Close();}
    });
    [Fact] public Task AddingPeopleToFreshDefaultsCreatesQueuesWithoutSchemaChange()=>UiThread.Run(async()=>{
        var w=new MainWindow(UiThread.Root(),false){ConfirmUnsavedChanges=_=>true};try{
            for(int i=0;i<6;i++){UiThread.Click(w,"AddWorker");var inputs=LogicalNames(w);var box=inputs.Last();box.Text="근무자"+i;}
            await Save(w);Assert.Equal(6,w.Session.Current.Workers.Count);Assert.Equal(7,w.Session.Current.Tracks.Count);Assert.All(w.Session.Current.Tracks,t=>Assert.Equal(6,t.QueueWorkerIds.Count));Assert.Empty(SettingsValidator.ValidatePositions(w.Session.Current,w.Session.Positions));
        }finally{w.Close();}
    });
    private static TextBox[] LogicalNames(DependencyObject root)
    {var found=new List<TextBox>();void Visit(DependencyObject d){if(d is TextBox b&&System.Windows.Automation.AutomationProperties.GetAutomationId(b).StartsWith("WorkerName_"))found.Add(b);foreach(var c in LogicalTreeHelper.GetChildren(d).OfType<DependencyObject>())Visit(c);}Visit(root);return found.ToArray();}
    [Theory][InlineData(2,1)][InlineData(1,2)]
    public Task InvalidWorkerPeriodPreservesPreviousFile(int from,int to)=>UiThread.Run(async()=>{
        var w=await Window();try{w.Navigate("Workers");UiThread.Find<DateInput>(w,"EmploymentStart_"+I("A")).SelectedDate=D(from).ToDateTime(TimeOnly.MinValue);UiThread.Find<DateInput>(w,"EmploymentEnd_"+I("A")).SelectedDate=D(to).ToDateTime(TimeOnly.MinValue);Assert.Equal(from<=to,await w.Session.SaveAsync());}finally{w.Close();}
    });
    [Fact] public Task HolidayToggleAndAddedWorkOffMapToExistingCalendar()=>UiThread.Run(async()=>{
        var w=await Window();try{w.Navigate("Holidays");UiThread.Find<CheckBox>(w,"HolidayEnabled_2026-12-25").RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent)); // click behavior reads the new checked value
            var box=UiThread.Find<CheckBox>(w,"HolidayEnabled_2026-12-25");box.IsChecked=false;box.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));await Save(w);
            Assert.Equal(DayClass.Weekday,DayResolver.Resolve(D(25),w.Session.Current).ActualClass);Assert.True(DayResolver.Resolve(D(25),w.Session.Current).Working);
            UiThread.Find<DateInput>(w,"HolidayDate").SelectedDate=D(24).ToDateTime(TimeOnly.MinValue);UiThread.Find<TextBox>(w,"HolidayName").Text="회사 휴일";UiThread.Click(w,"HolidayOff");UiThread.Click(w,"AddHoliday");await Save(w);Assert.Equal(DayClass.Holiday,DayResolver.Resolve(D(24),w.Session.Current).ActualClass);
            UiThread.Find<DateInput>(w,"HolidayDate").SelectedDate=D(26).ToDateTime(TimeOnly.MinValue);UiThread.Find<TextBox>(w,"HolidayName").Text="토요일 추가 근무";UiThread.Click(w,"HolidayWork");await Save(w);Assert.True(DayResolver.Resolve(D(26),w.Session.Current).Working);Assert.Equal(I("sat"),Assert.Single(DayResolver.Resolve(D(26),w.Session.Current).Tracks).TrackId);
            var reload=new SettingsViewModel(w.Session.Root);await reload.LoadAsync();Assert.True(reload.Current.Holidays.Single(h=>h.Date==D(25)).UserDeleted);Assert.Contains(reload.Current.DateExceptions,e=>e.Date==D(26)&&e.Kind==DateExceptionKind.Work);
        }finally{w.Close();}
    });
    [Theory][InlineData(false)][InlineData(true)]
    public Task PendingInputsNavigationAndCloseAreProtected(bool discard)=>UiThread.Run(()=>{
        var w=new MainWindow(UiThread.Root(),false);w.Show();try{UiThread.Click(w,"AddWorker");LogicalNames(w).Single().Text="미저장";w.ConfirmUnsavedChanges=_=>discard;w.Navigate("Holidays");Assert.Equal(!discard,w.Session.HasPendingInputs);if(!discard){Assert.Equal("미저장",LogicalNames(w).Single().Text);w.Close();Assert.True(w.IsVisible);}}finally{w.ConfirmUnsavedChanges=_=>true;w.Close();}return Task.CompletedTask;
    });
    [Fact] public Task NewRosterCalendarListEditCountsExcelPrintConfirmAndMonth()=>UiThread.Run(async()=>{
        var w=await Window();try{await Create(w.Roster,OwnPositions);w.Navigate("Roster");var page=Page(w);await page.Ready;Assert.NotNull(UiThread.Find<UniformGrid>(w,"SimpleCalendar"));UiThread.Click(w,"ListView");Assert.NotNull(UiThread.Find<StackPanel>(w,"SimpleRosterList"));UiThread.Click(w,$"2026-12-02_{I("B")}_{I("weekday")}");UiThread.Find<ComboBox>(w,"EditWorker").SelectedValue=I("C");UiThread.Click(w,"ApplyCell");await page.LastOperation;Assert.Contains(w.Roster.Draft!.Cells,c=>c.Date==D(2)&&c.WorkerId==I("C")&&c.Origin==CellOrigin.Manual);
            Assert.Equal("C",UiThread.Find<TextBlock>(w,"CountName_"+I("C")).Text);Assert.Equal("5회",UiThread.Find<TextBlock>(w,"Count_"+I("C")).Text);var path=Path.Combine(w.Session.Root,"한글-출력.xlsx");page.SelectExcelPath=()=>path;UiThread.Click(w,"ExcelRoster");await page.LastOperation;Assert.True(new FileInfo(path).Length>100);int printed=0;page.PrintAction=m=>{printed++;Assert.Equal("A",m.People[0].Name);return Task.CompletedTask;};UiThread.Click(w,"PrintRoster");await page.LastOperation;Assert.Equal(1,printed);
            UiThread.Click(w,"ConfirmRoster");await page.LastOperation;Assert.NotNull(w.Roster.Confirmed);UiThread.Click(w,"NextMonth");await page.LastOperation;Assert.Equal("2027-01",w.Roster.YearMonth);UiThread.Click(w,"PreviousMonth");await page.LastOperation;Assert.NotNull(w.Roster.Confirmed);
        }finally{w.Close();}
    });
    [Fact] public Task ReadOnlySchemaPreservesOriginalAndDisablesSave()=>UiThread.Run(async()=>{
        var root=UiThread.Root();Directory.CreateDirectory(root);var path=Path.Combine(root,"configuration.json");const string data="{\"settings\":{\"schemaVersion\":5},\"future\":true}";await File.WriteAllTextAsync(path,data);var w=new MainWindow(root,false);try{await w.Session.LoadAsync();w.Navigate("Workers");Assert.True(w.Session.ReadOnly);Assert.False(UiThread.Find<Button>(w,"SaveSettings").IsEnabled);Assert.Equal(data,await File.ReadAllTextAsync(path));}finally{w.Close();}
    });
    [Fact] public Task ApprovedFourScreensRender()=>UiThread.Run(async()=>{
        var w=await Window();w.Width=1280;w.Height=820;w.Show();try{await Create(w.Roster,OwnPositions);foreach(var key in new[]{"Workers","Holidays","Shifts","Roster"}){w.Navigate(key);if(key=="Roster")await Page(w).Ready;w.UpdateLayout();var bitmap=new RenderTargetBitmap(1280,820,96,96,PixelFormats.Pbgra32);bitmap.Render(w);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../../artifacts/simple-ui/screens"));Directory.CreateDirectory(root);using var stream=File.Create(Path.Combine(root,key+".png"));encoder.Save(stream);Assert.True(w.ActualWidth>=1100);}}finally{w.Close();}
    });
}


