using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DutySetter.App;
using DutySetter.App.Simple;
using DutySetter.App.ViewModels;
using DutySetter.Domain.Rules;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class ShiftAvailabilityFlowTests
{
    [Fact]
    public Task SelectingAndRestoringShiftsPreservesWeekdaysAndUpdatesTheRosterAndCounts()=>UiThread.Run(async()=>
    {
        var (settings,opening)=Setup();
        var morning=settings.ShiftTypes[0];
        var afternoon=settings.ShiftTypes[1];
        var night=settings.ShiftTypes[2];
        settings=settings with {Workers=settings.Workers.Select((person,i)=>person with
        {
            EmploymentStart=new DateOnly(2024,4,1+i),
            AvailableShiftTypeIds=i switch {6=>[night.Id],7=>[morning.Id,afternoon.Id],_=>null}
        }).ToArray()};
        var window=await Window(settings,opening);
        Show(window);
        try
        {
            window.Navigate("Workers");await window.LastNavigation;await Idle(window);
            var popup=UiThread.Find<Popup>(window,"WorkerWeekdayEditor");
            void Open()=>UiThread.Click(window,"WorkerDays_"+I("D"));
            ToggleButton Choice(ShiftType type)=>UiThread.Find<ToggleButton>(popup,"AvailableShift_"+type.Id);
            Open();await Idle(window);
            Assert.All(new[]{morning,afternoon,night},type=>Assert.True(Choice(type).IsChecked));
            Assert.Equal("모든 요일 · 모든 근무",UiThread.Find<TextBlock>(popup,"WorkerAvailabilitySummary").Text);
            await Overlay(window,popup,"AllShifts");
            UiThread.Click(popup,"DaysPreset_Mwf");
            Choice(morning).IsChecked=false;Choice(night).IsChecked=false;Choice(afternoon).IsChecked=false;
            Assert.False(UiThread.Find<Button>(popup,"ApplyWorkerDays").IsEnabled);
            Assert.Equal("근무를 하나 이상 선택하세요.",UiThread.Find<TextBlock>(popup,"FixedWeekdayError").Text);
            Choice(afternoon).IsChecked=true;
            Assert.Equal("월수금 · 오후만",UiThread.Find<TextBlock>(popup,"WorkerAvailabilitySummary").Text);
            UiThread.Click(popup,"ApplyWorkerDays");
            Assert.True(await window.Session.SaveAsync(),window.Session.Message);

            var reloaded=new SettingsViewModel(window.Session.Root);await reloaded.LoadAsync();
            var worker=reloaded.Current.Workers.Single(w=>w.Id==I("D"));
            Assert.Equal(new[]{afternoon.Id},worker.AvailableShiftTypeIds);
            Assert.Equal(new[]{DayOfWeek.Monday,DayOfWeek.Wednesday,DayOfWeek.Friday},worker.AvailableDays);
            Assert.Equal("오후만",Badge(window,"WorkerShiftBadge_"+I("D")));
            await Capture(window,"Workers");
            Open();await Idle(window);await Overlay(window,popup,"Availability");
            UiThread.Click(popup,"SelectAllWorkerShifts");
            Assert.Equal("월수금 · 모든 근무",UiThread.Find<TextBlock>(popup,"WorkerAvailabilitySummary").Text);
            UiThread.Click(popup,"CancelWorkerDays");
            Assert.Equal("오후만",Badge(window,"WorkerShiftBadge_"+I("D")));

            await Create(window.Roster,opening);
            window.Navigate("Roster");await window.LastNavigation;
            var page=Assert.IsType<SimpleRosterPage>(((ContentControl)window.FindName("PageHost")).Content);
            await page.Ready;await Idle(window);
            var draft=window.Roster.Draft!;
            Assert.Equal(93,draft.Cells.Count(c=>c.State==CellState.Shift));
            var person=draft.Cells.Where(c=>c.WorkerId==I("D")).ToArray();
            Assert.NotEmpty(person);
            Assert.All(person,c=>{Assert.Equal(afternoon.Id,c.ShiftTypeId);Assert.Contains(c.Date.DayOfWeek,worker.AvailableDays!);});
            Assert.Equal("오후만",Badge(window,"CountShiftBadge_"+I("D")));
            var bars=UiThread.Find<Grid>(window,"CountTypeMeter_"+I("D"));
            Assert.Equal(new[]{0d,(double)person.Length,0d},bars.ColumnDefinitions.Take(3).Select(column=>column.Width.Value));
            UiThread.Click(window,"ListView");
            await Capture(window,"Roster");
            UiThread.Click(window,"OpenCountDetails");
            UiThread.Click(window,"CountDetails_"+I("D"));
            Assert.Equal("오후만",Badge(window,"CountSelectedShiftBadge_"+I("D")));
            Assert.Equal("–",UiThread.Find<TextBlock>(window,"CountType_"+morning.Id).Text);
            Assert.Equal($"{person.Length}회",UiThread.Find<TextBlock>(window,"CountType_"+afternoon.Id).Text);
            Assert.Equal("–",UiThread.Find<TextBlock>(window,"CountType_"+night.Id).Text);
            await Capture(window,"Counts");

            UiThread.Click(window,"CloseCountDetails");
            window.Navigate("Workers");await window.LastNavigation;
            popup=UiThread.Find<Popup>(window,"WorkerWeekdayEditor");
            Open();UiThread.Click(popup,"SelectAllWorkerShifts");UiThread.Click(popup,"ApplyWorkerDays");
            Assert.True(await window.Session.SaveAsync());
            await reloaded.LoadAsync();
            worker=reloaded.Current.Workers.Single(w=>w.Id==I("D"));
            Assert.Null(worker.AvailableShiftTypeIds);
            Assert.Equal(new[]{DayOfWeek.Monday,DayOfWeek.Wednesday,DayOfWeek.Friday},worker.AvailableDays);
            Assert.Throws<KeyNotFoundException>(()=>UiThread.Find<Border>(window,"WorkerShiftBadge_"+I("D")));
        }
        finally{window.Close();}
    });

    [Fact]
    public Task FixedShiftCannotBeDisabledUntilTheExistingFixedTurnIsRemoved()=>UiThread.Run(async()=>
    {
        var (s,p)=Setup();
        var pm=s.Tracks[1];
        s=s with {Rules=[..s.Rules,Rule(RuleKind.FixedWeekday,new FixedWeekdayParams(I("A"),[DayOfWeek.Monday],pm.Id),Severity.Required)]};
        var w=await Window(s,p);Show(w);
        try
        {
            w.Navigate("Workers");await w.LastNavigation;
            UiThread.Click(w,"WorkerDays_"+I("A"));
            var popup=UiThread.Find<Popup>(w,"WorkerWeekdayEditor");
            UiThread.Find<ToggleButton>(popup,"AvailableShift_"+pm.QueueShiftTypeId).IsChecked=false;
            Assert.Equal("오후 고정 담당을 확인하세요.",UiThread.Find<TextBlock>(popup,"FixedWeekdayError").Text);
            Assert.False(UiThread.Find<Button>(popup,"ApplyWorkerDays").IsEnabled);
            UiThread.Find<ComboBox>(popup,"FixedWeekdayTrack").SelectedValue=pm.Id;
            var day=UiThread.Find<ToggleButton>(popup,"Fixed_"+pm.Id+"_Monday");
            Assert.True(day.IsEnabled);day.IsChecked=false;
            Assert.True(UiThread.Find<Button>(popup,"ApplyWorkerDays").IsEnabled);
            UiThread.Click(popup,"CancelWorkerDays");
            Assert.Contains(w.Session.Current.Rules,r=>r.Params is FixedWeekdayParams);
            Assert.Null(w.Session.Current.Workers.First().AvailableShiftTypeIds);
        }
        finally{w.Close();}
    });

    [Fact]
    public Task IdenticalShiftCaptionsInSeparateQueuesKeepTheirDayNames()=>UiThread.Run(async()=>
    {
        var cards=new[]{SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Duty),
            SimpleSettingsMapper.Preset(SimpleDay.Saturday,ShiftPreset.Duty)};
        var (settings,positions)=SimpleSettingsMapper.Write(Basic(4),EmptyPositions,cards,new(false,false,false));
        var w=await Window(settings,positions);Show(w);
        try
        {
            w.Navigate("Workers");await w.LastNavigation;
            UiThread.Click(w,"WorkerDays_"+I("A"));
            var popup=UiThread.Find<Popup>(w,"WorkerWeekdayEditor");
            var weekday=UiThread.Find<ToggleButton>(popup,"AvailableShift_"+settings.Tracks[0].QueueShiftTypeId);
            var saturday=UiThread.Find<ToggleButton>(popup,"AvailableShift_"+settings.Tracks[1].QueueShiftTypeId);
            Assert.Equal("평일 당직",System.Windows.Automation.AutomationProperties.GetName(weekday));
            Assert.Equal("토요일 당직",System.Windows.Automation.AutomationProperties.GetName(saturday));
            saturday.IsChecked=false;
            Assert.Equal("모든 요일 · 평일 당직만",UiThread.Find<TextBlock>(popup,"WorkerAvailabilitySummary").Text);
            UiThread.Click(popup,"ApplyWorkerDays");
            Assert.True(await w.Session.SaveAsync(),w.Session.Message);
            Assert.Equal(new[]{settings.Tracks[0].QueueShiftTypeId!},w.Session.Current.Workers.First().AvailableShiftTypeIds);
        }
        finally{w.Close();}
    });

    [Fact]
    public Task PreflightSeparatesShortageAndRepeatedSingleWorkerCoverage()=>UiThread.Run(async()=>
    {
        var (s,p)=Setup();
        var afternoon=s.Tracks[1];
        var night=s.Tracks[2];
        s=s with
        {
            DayClasses=s.DayClasses.Select(day=>day with {Working=false}).ToArray(),
            DateExceptions=[new(D(4),DateExceptionKind.Work,[afternoon.Id],[new(afternoon.Id,afternoon.QueueShiftTypeId!,3)]),
                ..Enumerable.Range(7,5).Select(day=>new DateException(D(day),DateExceptionKind.Work,[night.Id],[]))],
            Workers=s.Workers.Select(w=>w with {AvailableShiftTypeIds=[w.Id==I("G")?night.QueueShiftTypeId!:
                w.Id==I("A")||w.Id==I("B")?afternoon.QueueShiftTypeId!:s.Tracks[0].QueueShiftTypeId!]}).ToArray()
        };
        var w=await Window(s,p);Show(w);
        try
        {
            Assert.True(await w.Roster.OpenMonthAsync("2026-12"));
            w.Navigate("Roster");await w.LastNavigation;
            var page=Assert.IsType<SimpleRosterPage>(((ContentControl)w.FindName("PageHost")).Content);
            await page.Ready;
            UiThread.Click(w,"GenerateRoster");await page.LastOperation;
            Assert.Equal("오후 근무에 1명이 더 필요합니다",UiThread.Find<TextBlock>(w,"PreflightTitle_1").Text);
            Assert.Contains("오후 3자리, 가능 2명",UiThread.Find<TextBlock>(w,"PreflightDetail_1").Text);
            Assert.Equal("야간 근무가 가상사에게 몰립니다",UiThread.Find<TextBlock>(w,"PreflightTitle_2").Text);
            Assert.Contains("야간 5회",UiThread.Find<TextBlock>(w,"PreflightDetail_2").Text);
            await Capture(w,"Preflight");
            Assert.True(w.Session.Change(w.Session.Current with {DateExceptions=s.DateExceptions.Take(2).ToArray()}));
            UiThread.Click(w,"RecheckAvailability");await page.LastOperation;
            Assert.Contains("오후 3자리, 가능 2명",UiThread.Find<TextBlock>(w,"PreflightDetail_1").Text);
            Assert.Throws<KeyNotFoundException>(()=>UiThread.Find<TextBlock>(w,"PreflightTitle_2"));
        }
        finally{w.Close();}
    });

    internal static (Settings Settings,StartPositions Positions) Setup()
    {
        var card=SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Three);
        var names=new[]{"오전","오후","야간"};
        card=card with {Shifts=card.Shifts.Select((shift,i)=>shift with {Name=names[i]}).ToArray()};
        var s=Basic(8);
        var suffixes=new[]{"가","나","다","라","마","바","사","아"};
        s=s with {Workers=s.Workers.Select((person,i)=>person with {Name="가상"+suffixes[i]}).ToArray()};
        return SimpleSettingsMapper.Write(s,EmptyPositions,[card],new(false,true,false),true,ScheduleGrouping.AllTogether);
    }

    [Theory]
    [InlineData(1.25)]
    [InlineData(1.5)]
    public Task FourTypesWrapAndKeepTheirKeyboardToggleAndHighContrastAtScale(double scale)=>UiThread.Run(async()=>
    {
        var (settings,positions)=Setup();
        var extra=settings.ShiftTypes[0] with {Id=I("EXT"),Name=new('가',50),ShortLabel="추"};
        settings=settings with {AllowMultipleShiftsPerDay=true,ShiftTypes=[..settings.ShiftTypes,extra],
            Tracks=[..settings.Tracks,settings.Tracks[0] with {Id=I("EXT"),Name="가상 추가 순번",QueueShiftTypeId=extra.Id}],
            Workers=settings.Workers.Select(person=>person with {AvailableShiftTypeIds=person.Id==I("D")?[extra.Id]:null}).ToArray()};
        positions=positions with {QueueNext=new Dictionary<string,string>(positions.QueueNext){[extra.Id]=I("D")}};
        var window=await Window(settings,positions);Show(window);
        var app=Application.Current;
        var apply=app.GetType().GetMethod("ApplyHighContrast",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
        try
        {
            window.Navigate("Workers");await window.LastNavigation;
            VisualTreeHelper.SetRootDpi(PresentationSource.FromVisual(window).RootVisual,new DpiScale(scale,scale));
            UiThread.Click(window,"WorkerDays_"+I("D"));await Idle(window);
            var popup=UiThread.Find<Popup>(window,"WorkerWeekdayEditor");
            VisualTreeHelper.SetRootDpi(PresentationSource.FromVisual(popup.Child).RootVisual,new DpiScale(scale,scale));
            apply.Invoke(app,[true]);await Idle(window);
            var badge=UiThread.Find<Border>(window,"WorkerShiftBadge_"+I("D"));
            Assert.Equal(SystemColors.HighlightBrush.Color,Assert.IsType<SolidColorBrush>(badge.Background).Color);
            var control=UiThread.Find<ToggleButton>(popup,"AvailableShift_"+extra.Id);
            Assert.Equal(scale,VisualTreeHelper.GetDpi(control).DpiScaleX);
            Assert.True(control.Focusable);
            var automation=new System.Windows.Automation.Peers.ToggleButtonAutomationPeer(control);
            Assert.Equal(extra.Name,automation.GetName());
            var toggle=Assert.IsAssignableFrom<System.Windows.Automation.Provider.IToggleProvider>(
                automation.GetPattern(System.Windows.Automation.Peers.PatternInterface.Toggle));
            Assert.Equal(System.Windows.Automation.ToggleState.On,toggle.ToggleState);
            var label=Assert.IsType<TextBlock>(control.Content);
            Assert.Equal(TextWrapping.Wrap,label.TextWrapping);
            Assert.True(label.ActualHeight>=label.FontSize*2);
            var area=UiThread.Find<ScrollViewer>(popup,"WeekdayEditorScroll");
            Assert.True(control.ActualWidth<=area.ViewportWidth);
            Assert.Equal(0,area.ScrollableWidth);
            toggle.Toggle();Assert.False(control.IsChecked);
            Assert.False(UiThread.Find<Button>(popup,"ApplyWorkerDays").IsEnabled);
            toggle.Toggle();Assert.True(control.IsChecked);
        }
        finally{apply.Invoke(app,[SystemParameters.HighContrast]);window.Close();}
    });

    [Fact]
    public void RemovingTheLastAllowedTypeRequiresReselectionAndRetainsOtherLegacyRules()
    {
        var (s,p)=Setup();
        var oldPm=s.ShiftTypes[1];
        var night=s.ShiftTypes[2];
        s=s with
        {
            Workers=s.Workers.Select(w=>w.Id==I("A")?w with {AvailableShiftTypeIds=[oldPm.Id]}:w).ToArray(),
            Rules=[..s.Rules,Rule(RuleKind.ShiftSpecific,new AllowedWorkersParams(night.Id,[I("B"),I("D")]),Severity.Required)]
        };
        var card=Assert.Single(SimpleSettingsMapper.GroupCards(SimpleSettingsMapper.Read(s),s.ScheduleGrouping));
        card=card with {Shifts=card.Shifts.Where(shift=>shift.Name!="오후").ToArray()};
        var (updated,_)=SimpleSettingsMapper.Write(s,p,[card],new(false,false,false),grouping:ScheduleGrouping.AllTogether);
        Assert.Empty(updated.Workers.First().AvailableShiftTypeIds!);
        var retained=Assert.Single(updated.Rules.Select(r=>r.Params).OfType<AllowedWorkersParams>());
        Assert.Equal(night.Id,retained.ShiftTypeId);
        Assert.Equal(new[]{I("B"),I("D")},retained.WorkerIds);
        Assert.Empty(SettingsValidator.ValidateStored(updated));
        Assert.Contains(SettingsValidator.ValidateForGeneration(updated,"2026-12"),issue=>issue.MessageKo.Contains("가능 근무를 하나 이상 선택하세요"));
    }

    [Fact]
    public Task SavingLoseTurnOnlyClearsLeaveDebt()=>UiThread.Run(async()=>
    {
        var (settings,positions)=Setup();
        var track=settings.Tracks[0] with {LeaveTurnPolicy=LeaveTurnPolicy.ReturnFirst};
        settings=settings with {Tracks=[track,..settings.Tracks.Skip(1)]};
        var leave=new DeferredTurn(I("B"),D(7),1);
        var weekday=new DeferredTurn(I("C"),D(7),2){Reason=DeferredReason.Weekday};
        var shift=new DeferredTurn(I("D"),D(7),3){Reason=DeferredReason.Shift};
        positions=positions with {QueueDeferred=new Dictionary<string,IReadOnlyList<DeferredTurn>>{[track.Id]=[leave,weekday,shift]}};
        var window=await Window(settings,positions);
        try
        {
            Assert.True(window.Session.PutTrack(track with {LeaveTurnPolicy=LeaveTurnPolicy.LoseTurn},I("D")));
            Assert.True(await window.Session.SaveAsync(),window.Session.Message);
            var reopened=new SettingsViewModel(window.Session.Root);await reopened.LoadAsync();
            Assert.Equal(new[]{weekday,shift},reopened.Positions.QueueDeferred[track.Id]);
        }
        finally{window.Close();}
    });

    private static string Badge(DependencyObject root,string id)=>Assert.IsType<TextBlock>(UiThread.Find<Border>(root,id).Child).Text;
    private static void Show(MainWindow window)
    {
        window.WindowStyle=WindowStyle.None;window.ResizeMode=ResizeMode.NoResize;
        window.Width=1280;window.Height=820;window.Left=20;window.Top=20;window.Show();
    }
    private static async Task Idle(MainWindow window)
    {
        await window.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
        window.UpdateLayout();
    }
    private static string Artifact(string name)
    {
        var dir=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../../artifacts/v2.1-match/app"));
        Directory.CreateDirectory(dir);
        return Path.Combine(dir,name+".png");
    }
    private static async Task Overlay(MainWindow window,Popup popup,string name)
    {
        window.ShowToast("");
        await Idle(window);
        var child=Assert.IsAssignableFrom<FrameworkElement>(popup.Child);
        var deadline=System.Diagnostics.Stopwatch.StartNew();
        bool Settled()=>child.Opacity==1&&child.RenderTransform.Value.M11==1&&child.RenderTransform.Value.M22==1;
        while(!Settled()&&deadline.ElapsedMilliseconds<1500)
        {
            await Task.Delay(16);
            await Idle(window);
        }
        Assert.True(Settled(),"가능 근무 팝오버 전환이 끝나야 캡처할 수 있습니다.");
        HelpPopupTests.SaveOverlay((FrameworkElement)window.Content,child,Artifact(name));
    }
    private static async Task Capture(MainWindow window,string name)
    {
        window.ShowToast("");
        await Idle(window);
        var surface=(FrameworkElement)window.Content;
        var image=new RenderTargetBitmap((int)Math.Ceiling(surface.ActualWidth),(int)Math.Ceiling(surface.ActualHeight),96,96,PixelFormats.Pbgra32);
        image.Render(surface);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var output=File.Create(Artifact(name));
        encoder.Save(output);
    }
}
