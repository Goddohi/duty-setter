using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DutySetter.App.Simple;
using DutySetter.App.ViewModels;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class V2DateLockFlowTests
{
    [Fact]
    public Task HoldingOneSharedSeatSurvivesReloadAndRegenerationThenCanBeUnlocked() => UiThread.Run(async () =>
    {
        var (s,p)=V2ReviewSettingsTests.Setup(ScheduleGrouping.AllTogether);
        s=s with {Rules=s.Rules.Append(new RuleConfig("가상-공동",RuleKind.WorkRelation,true,Severity.Required,
            new WorkRelationParams(RelationKind.Together,I("A"),I("B"),null,null){SharedSlot=true})).ToArray()};
        var w=await Window(s,p);ShowForCapture(w);
        try
        {
            w.Roster.Confirm=_=>true;
            await Create(w.Roster,p);w.Navigate("Roster");await w.LastNavigation;
            var page=Assert.IsType<SimpleRosterPage>(((ContentControl)w.FindName("PageHost")).Content);
            await page.Ready;
            string seat=$"2026-12-01_{I("A")}_{s.Tracks[0].QueueShiftTypeId}";
            UiThread.Click(w,seat);
            UiThread.Click(w,"LockDateSeat");await page.LastOperation;
            Assert.True(await w.Roster.OpenMonthAsync("2026-12"));
            Assert.Equal("확정 1칸 유지하고 다시 생성",UiThread.Find<TextBlock>(w,"LockedSeatSummary").Text);
            Assert.Contains("고정 1",UiThread.Find<TextBlock>(w,"CountSplit_"+I("A")).Text);
            Assert.Contains("고정 1",UiThread.Find<TextBlock>(w,"CountSplit_"+I("B")).Text);
            await Snapshot(w,"DateLock");
            UiThread.Click(w,"GenerateRoster");await page.LastOperation;
            var cells=w.Roster.Draft!.Cells;
            Assert.Equal(new[]{I("A"),I("B")}.Order(),cells.Where(c=>c.Date==D(1)&&c.State==CellState.Shift).Select(c=>c.WorkerId).Order());
            Assert.Equal(new[]{I("A"),I("B")}.Order(),cells.Where(c=>c.Date==D(2)&&c.State==CellState.Shift).Select(c=>c.WorkerId).Order());
            UiThread.Click(w,seat);
            Assert.Throws<KeyNotFoundException>(()=>UiThread.Find<Button>(w,"RemoveCell"));
            UiThread.Click(w,"ToastClose");
            await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
            var popup=UiThread.Find<System.Windows.Controls.Primitives.Popup>(w,"CellEditorPopup");
            HelpPopupTests.SaveOverlay(Assert.IsType<Grid>(w.Content),Assert.IsAssignableFrom<FrameworkElement>(popup.Child),CapturePath("DateLockPopup"));
            UiThread.Click(w,"UnlockDateSeat");await page.LastOperation;
            Assert.Equal(Visibility.Collapsed,UiThread.Find<TextBlock>(w,"LockedSeatSummary").Visibility);
        }
        finally {w.Close();}
    });

    [Fact]
    public Task AnUnavailableDateLockWarnsBeforeGenerationAndRemainsAssigned() => UiThread.Run(async () =>
    {
        var (s,p)=V2ReviewSettingsTests.Setup(ScheduleGrouping.AllTogether);
        var w=await Window(s,p);ShowForCapture(w);
        try
        {
            w.Roster.Confirm=_=>true;
            await Create(w.Roster,p);w.Navigate("Roster");await w.LastNavigation;
            var page=Assert.IsType<SimpleRosterPage>(((ContentControl)w.FindName("PageHost")).Content);
            await page.Ready;
            string shift=s.Tracks[0].QueueShiftTypeId!;
            UiThread.Click(w,$"2026-12-01_{I("A")}_{shift}");UiThread.Click(w,"LockDateSeat");await page.LastOperation;
            int oldSeed=w.Roster.Draft!.Snapshot.Seed;
            Assert.True(w.Session.Change(w.Session.Current with
                {Workers=w.Session.Current.Workers.Select(worker=>worker.Id==I("A")?worker with {EmploymentEnd=new(2026,11,30)}:worker).ToArray()}));
            Assert.True(await w.Session.SaveAsync(),w.Session.Message);
            UiThread.Click(w,"RegenerateWithCurrentSettings");await page.LastOperation;
            var warning=UiThread.Find<TextBlock>(w,"PreflightDetail_1").Text;
            Assert.Contains("12월 1일(화)",warning);Assert.Contains("퇴사",warning);
            await Snapshot(w,"DateLockWarning");
            UiThread.Click(w,"ContinueAfterPreflight");await page.LastOperation;
            Assert.Equal(unchecked(oldSeed+1),w.Roster.Draft!.Snapshot.Seed);
            var lockCell=Assert.Single(w.Roster.Draft!.Cells,c=>c.Date==D(1));
            Assert.True(lockCell.IsDateLocked);Assert.Equal(I("A"),lockCell.WorkerId);
            Assert.Equal(I("B"),Assert.Single(w.Roster.Draft!.Cells,c=>c.Date==D(2)).WorkerId);
        }
        finally {w.Close();}
    });

    [Fact]
    public Task SelectingAlternatingWeeksInTheEditorSavesAndReloadsTheStartWeek() => UiThread.Run(async () =>
    {
        var (s,p)=V2ReviewSettingsTests.Setup(ScheduleGrouping.AllTogether);
        var w=await Window(s,p);ShowForCapture(w);
        try
        {
            w.Navigate("Workers");await w.LastNavigation;
            await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);w.UpdateLayout();
            UiThread.Click(w,"ToastClose");
            UiThread.Click(w,"WorkerDays_"+I("A"));
            UiThread.SelectRadio(w,"FrequencyAlternate");
            var start=UiThread.Find<DateInput>(w,"BiweeklyStart");start.Text="2026-12-01";
            await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
            Assert.Equal(0,UiThread.Find<ScrollViewer>(w,"WeekdayEditorScroll").ScrollableHeight);
            var popup=UiThread.Find<System.Windows.Controls.Primitives.Popup>(w,"WorkerWeekdayEditor");
            HelpPopupTests.SaveOverlay(Assert.IsType<Grid>(w.Content),Assert.IsAssignableFrom<FrameworkElement>(popup.Child),CapturePath("Biweekly"));
            UiThread.Click(w,"ApplyWorkerDays");
            Assert.True(await w.Session.SaveAsync(),w.Session.Message);
            var reopened=new SettingsViewModel(w.Session.Root);await reopened.LoadAsync();
            var worker=JsonSerializer.SerializeToElement(reopened.Current.Workers.Single(w=>w.Id==I("A")));
            Assert.Equal("2026-12-01",worker.GetProperty("BiweeklyStart").GetString());
        }
        finally {w.Close();}
    });

    private static void ShowForCapture(MainWindow w)
    {
        w.WindowStyle=WindowStyle.None;w.ResizeMode=ResizeMode.NoResize;
        w.Width=1280;w.Height=820;w.Left=20;w.Top=20;w.Show();
    }

    private static string CapturePath(string name)
    {
        var dir=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../../artifacts/v2-match/app"));
        Directory.CreateDirectory(dir);return Path.Combine(dir,name+".png");
    }
    private static async Task Snapshot(MainWindow w,string name)
    {
        UiThread.Click(w,"ToastClose");
        await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);w.UpdateLayout();
        var bitmap=new RenderTargetBitmap(1280,820,96,96,PixelFormats.Pbgra32);
        bitmap.Render(Assert.IsType<Grid>(w.Content));
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
        using var output=File.Create(CapturePath(name));png.Save(output);
    }
}
