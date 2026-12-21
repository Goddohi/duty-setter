using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DutySetter.App.Simple;
using DutySetter.App.Views;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class V2WeekdayFlowTests
{
    [Fact]
    public Task WeekdayEditorsAndTheRosterShareTheSavedPolicy() => UiThread.Run(async () =>
    {
        var source=Own();
        string[] names=["가하늘","나도윤","다서준","라유나","마민재"];
        source=source with
        {
            Workers=source.Workers.Select((w,i)=>w with {Name=names[i], EmploymentStart=i==2?D(3):null,
                AvailableDays=i switch {0=>[DayOfWeek.Monday,DayOfWeek.Wednesday,DayOfWeek.Friday],
                    1=>[DayOfWeek.Wednesday,DayOfWeek.Friday,DayOfWeek.Saturday],_=>null},
                UnavailableDates=i==2?[D(17)]:[]}).ToArray(),
            Holidays=source.Holidays.Append(new(D(26),"가상 창립기념일",HolidaySource.User,[],true,false)).ToArray(),
            Rules=[Rule(RuleKind.WorkRelation,new WorkRelationParams(RelationKind.Together,I("A"),I("B"),null,null){SharedSlot=true},Severity.Required)]
        };
        var mapped=SimpleSettingsMapper.Write(source,EmptyPositions,
            Enum.GetValues<SimpleDay>().Select(day=>SimpleSettingsMapper.Preset(day,ShiftPreset.Duty)).ToArray(),
            new(false,false,false),automaticAdjustment:false);
        var track=mapped.Settings.Tracks.Single(t=>t.DayClasses.Contains(DayClass.Weekday));
        var settings=mapped.Settings with {Rules=mapped.Settings.Rules.Append(new RuleConfig("가상-고정",RuleKind.FixedWeekday,true,Severity.Required,
            new FixedWeekdayParams(I("C"),[DayOfWeek.Tuesday,DayOfWeek.Thursday],track.Id))).ToArray()};
        var w=await Window(settings,mapped.Positions);
        w.WindowStyle=WindowStyle.None;w.ResizeMode=ResizeMode.NoResize;
        w.Width=1280;w.Height=820;w.Left=20;w.Top=20;w.Show();
        try
        {
            await Navigate(w,"Workers");
            await Capture(w,"Workers");
            UiThread.Click(w,"WorkerDays_"+I("C"));await Idle(w);
            var fixedThursday=UiThread.Find<ToggleButton>(w,"Fixed_"+track.Id+"_Thursday");
            Assert.True(fixedThursday.IsChecked);
            var note=UiThread.Find<TextBlock>(w,"FixedWeekdayScope");
            Assert.Equal("(이 근무표 기준으로 고정합니다)",note.Text);
            var fixedCard=UiThread.Find<Border>(w,"FixedWeekdayCard");
            Assert.Equal(16,fixedCard.Padding.Top);
            var footer=UiThread.Find<TextBlock>(w,"WeekdayCalendarBasis");
            var apply=UiThread.Find<Button>(w,"ApplyWorkerDays");
            Assert.True(apply.TranslatePoint(new Point(),footer).Y>=footer.ActualHeight+16);
            await CapturePopup(w,"WeekdayFixed");
            UiThread.Click(w,"CancelWorkerDays");
            UiThread.Click(w,"WorkerDays_"+I("A"));await Idle(w);
            Assert.Contains("수·금",UiThread.Find<TextBlock>(w,"WeekdayOverlap").Text);
            await CapturePopup(w,"PairOverlap");
            UiThread.Click(w,"DaysPreset_Tt");
            Assert.Contains("둘 다 가능한 요일이 없습니다",UiThread.Find<TextBlock>(w,"WeekdayOverlap").Text);
            await Idle(w);
            Assert.Equal(0,UiThread.Find<ScrollViewer>(w,"WeekdayEditorScroll").ScrollableHeight);
            await CapturePopup(w,"PairConflict");
            UiThread.Click(w,"DaysPreset_Mwf");UiThread.Click(w,"ApplyWorkerDays");
            Assert.True(await w.Session.SaveAsync(),w.Session.Message);

            await Navigate(w,"Shifts");
            var ignore=UiThread.Find<CheckBox>(w,"IgnoreStatutoryHolidays");
            Assert.False(ignore.IsChecked);await Capture(w,"Shifts");
            ignore.IsChecked=true;await Capture(w,"ShiftsOn");
            Assert.True(await w.Session.SaveAsync(),w.Session.Message);
            Assert.True(w.Session.Current.IgnoreStatutoryHolidays);

            await Navigate(w,"Holidays");
            for(int year=DateTime.Today.Year;year>2026;year--)UiThread.Click(w,"PreviousYear");
            for(int year=DateTime.Today.Year;year<2026;year++)UiThread.Click(w,"NextYear");
            await Capture(w,"Holidays");
            UiThread.Click(w,"StatutoryAllWork");await Capture(w,"HolidaysBulk");
            Assert.True(await w.Session.SaveAsync(),w.Session.Message);
            Assert.Contains(w.Session.Current.Holidays,h=>h.Date==D(25)&&h.Source==HolidaySource.Statutory&&h.UserDeleted);
            Assert.Contains(w.Session.Current.Holidays,h=>h.Date==D(26)&&h.Source==HolidaySource.User&&!h.UserDeleted);
            UiThread.Click(w,"StatutoryAllHoliday");Assert.True(await w.Session.SaveAsync(),w.Session.Message);
            Assert.Contains(w.Session.Current.Holidays,h=>h.Date==D(25)&&h.Source==HolidaySource.Statutory&&!h.UserDeleted);

            await Navigate(w,"Roster");
            var opening=w.Session.Positions;
            var first=InitialPositionsDialog.OpenAsync(w,w.Session.Current,opening,"2026-12");
            await Capture(w,"StartTurn");UiThread.Click(w,"ModalCancel");Assert.Null(await first);
            var next=InitialPositionsDialog.ContinueAsync(w,w.Session.Current,opening,"2026-12");
            await Capture(w,"NextTurn");UiThread.Click(w,"ModalCancel");Assert.Null(await next);

            await Create(w.Roster,opening);
            Assert.Contains(w.Roster.Draft!.Cells,c=>c.Date==D(3)&&c.WorkerId==I("C")&&c.IsFixedWeekday);
            Assert.Contains(w.Roster.Draft.Cells,c=>c.Date==D(17)&&c.WorkerId!=I("C")&&c.FixedReplacementFor==I("C"));
            Assert.Contains(w.Roster.Draft.Cells,c=>c.Date==D(25)&&c.State==CellState.Shift);
            await Navigate(w,"Roster");
            var page=Assert.IsType<SimpleRosterPage>(((ContentControl)w.FindName("PageHost")).Content);
            await page.Ready;
            Assert.StartsWith("고정 8 · 순번 ",UiThread.Find<TextBlock>(w,"CountSplit_"+I("C")).Text);
            await Capture(w,"Roster");
            UiThread.Click(w,"OpenCountDetails");
            UiThread.Click(w,"CountDetails_"+I("C"));
            Assert.Equal("12/3 (목) · 12/8 (화) · 12/10 (목) · 12/15 (화) · 12/22 (화) · 12/24 (목) · 12/29 (화) · 12/31 (목)",UiThread.Find<TextBlock>(w,"CountFixedDates").Text);
            Assert.Contains("12월 17일(목)",UiThread.Find<TextBlock>(w,"CountReplacementDates").Text);
            await Capture(w,"Counts");
            UiThread.Click(w,"CloseCountDetails");
            UiThread.Click(w,"ListView");await page.LastOperation;await Capture(w,"RosterList");
            UiThread.Click(w,"CalendarView");await page.LastOperation;
            UiThread.Click(w,"PrintRoster");
            await Idle(w);
            var preview=UiThread.Find<PrintPreviewPanel>(w,"PrintPreviewPanel");
            await preview.LastUpdate;
            UiThread.Find<ComboBox>(preview,"PdfForm").SelectedIndex=1;
            await preview.LastUpdate;
            Assert.NotNull(preview.Prepared);
            await Capture(w,"PrintPreview");
            UiThread.Click(w,"ClosePrintPreview");await page.LastOperation;
            UiThread.Click(w,"GenerateRoster");await page.LastOperation;
            Assert.NotNull(UiThread.Find<Button>(w,"ContinueAfterPreflight"));
            await Capture(w,"Preflight");
            UiThread.Click(w,"DismissPreflight");
            Assert.True(await w.Roster.ConfirmAsync(),w.Roster.Message);
            string confirmedPath=Path.Combine(w.Session.Root,"confirmed","2026-12.json");
            var original=await File.ReadAllBytesAsync(confirmedPath);
            Assert.True(w.Session.Change(w.Session.Current with {IgnoreStatutoryHolidays=false}));
            Assert.True(await w.Session.SaveAsync(),w.Session.Message);
            Assert.True(await w.Roster.OpenMonthAsync("2026-12"));
            Assert.True(w.Roster.Confirmed!.Snapshot.Settings.IgnoreStatutoryHolidays);
            Assert.Equal(original,await File.ReadAllBytesAsync(confirmedPath));
        }
        finally
        {
            if(AppModal.IsOpen(w))
            {
                try{UiThread.Click(w,"ClosePrintPreview");}
                catch(KeyNotFoundException){UiThread.Click(w,"ModalCancel");}
            }
            w.Close();
        }
    });

    private static async Task Navigate(MainWindow w,string menu)
    {
        w.Navigate(menu);await w.LastNavigation;await Idle(w);
    }

    private static async Task Idle(MainWindow w)
    {
        await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);w.UpdateLayout();
    }

    private static string Artifact(string name)
    {
        string folder=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../../artifacts/v2-match/app"));
        Directory.CreateDirectory(folder);return Path.Combine(folder,name+".png");
    }

    private static async Task Capture(MainWindow w,string name)
    {
        UiThread.Click(w,"ToastClose");
        await Idle(w);
        var bmp=new RenderTargetBitmap(1280,820,96,96,PixelFormats.Pbgra32);
        bmp.Render(Assert.IsType<Grid>(w.Content));
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
        using var output=File.Create(Artifact(name));encoder.Save(output);
    }

    private static async Task CapturePopup(MainWindow w,string name)
    {
        await Idle(w);
        var popup=UiThread.Find<Popup>(w,"WorkerWeekdayEditor");
        Assert.True(popup.IsOpen);
        HelpPopupTests.SaveOverlay(Assert.IsType<Grid>(w.Content),Assert.IsAssignableFrom<FrameworkElement>(popup.Child),Artifact(name));
    }
}
