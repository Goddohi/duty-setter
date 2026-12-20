using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DutySetter.App.Simple;
using DutySetter.App.ViewModels;
using DutySetter.App.Views;
using DutySetter.Output;
using DutySetter.Output.Pdf;
using DutySetter.Storage;
using UglyToad.PdfPig;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class UiV2FeedbackTests
{
    [Theory]
    [InlineData(1280, 820, 1.0)]
    [InlineData(1100, 700, 1.25)]
    [InlineData(1440, 900, 1.50)]
    public Task SelectedNavigationKeepsTheMarkerAndFocusWithinItsInset(int width, int height, double scale) => UiThread.Run(async () =>
    {
        var w = await Window();
        try
        {
            w.Navigate("Workers");
            await w.LastNavigation;
            var root = Assert.IsType<Grid>(w.Content);
            VisualTreeHelper.SetRootDpi(root, new DpiScale(scale, scale));
            root.Measure(new Size(width, height));
            root.Arrange(new Rect(0, 0, width, height));
            root.UpdateLayout();

            var button = UiThread.Find<Button>(w, "NavWorkers");
            button.ApplyTemplate();
            var frame = Assert.IsType<Border>(button.Template.FindName("Frame", button));
            var marker = Assert.IsType<Border>(button.Template.FindName("NavMarker", button));
            var focus = Assert.IsType<Border>(button.Template.FindName("FocusRing", button));
            var icon = Assert.IsAssignableFrom<FrameworkElement>(button.Template.FindName("Icon", button));
            Capture(root,$"Navigation-{width}x{height}-{scale*100:0}",width,height,scale);
            Assert.Equal(scale, VisualTreeHelper.GetDpi(root).DpiScaleX);
            Assert.Equal(Visibility.Visible, marker.Visibility);
            Assert.InRange(frame.TranslatePoint(new Point(), root).X, 16, 24);
            double markerInset=marker.TranslatePoint(new Point(), frame).X;
            Assert.InRange(markerInset, 7.5, 8.5);
            Assert.InRange(marker.ActualWidth, 2.4, 3.6);
            Assert.True(icon.TranslatePoint(new Point(), frame).X >= markerInset+marker.ActualWidth+6);
            Assert.InRange(frame.TranslatePoint(new Point(frame.ActualWidth, 0), root).X, 164, 180);
            Assert.True(frame.TranslatePoint(new Point(), root).X+focus.Margin.Left>=12);
        }
        finally { w.Close(); }
    });

    [Fact]
    public Task HideRetiredKeepsStoredWorkersAndTurnsWhenReordering() => UiThread.Run(async () =>
    {
        var today=DateOnly.FromDateTime(DateTime.Today);
        var initial=Own();
        var together=new WorkRelationParams(RelationKind.Together,I("B"),I("C"),null,null){SharedSlot=true};
        var workers=initial.Workers.Select(w=>w with {Name="가상"+w.Name,EmploymentEnd=w.Id==I("C")?today.AddDays(-1):w.Id==I("D")?today:null}).ToArray();
        var w=await Window(initial with {Workers=workers,Rules=[Rule(RuleKind.WorkRelation,together,Severity.Required)]},OwnPositions);
        try
        {
            w.Navigate("Workers");await w.LastNavigation;
            var original=await File.ReadAllBytesAsync(Path.Combine(w.Session.Root,"configuration.json"));
            ShowSurface(w);
            await w.Dispatcher.InvokeAsync(()=>{},System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            Capture(Assert.IsType<Grid>(w.Content),"Workers-HideRetired",1280,820,1);
            var filter=UiThread.Find<CheckBox>(w,"HideRetiredWorkers");
            Assert.False(filter.IsChecked);
            filter.IsChecked=true;
            var hidden=Row(w,"C");
            Assert.Equal(Visibility.Collapsed,hidden.Visibility);
            Assert.Equal(Visibility.Visible,Row(w,"D").Visibility);
            Assert.Equal("총 5명 · 퇴사 1명 숨김",UiThread.Find<TextBlock>(w,"WorkerRosterSize").Text);
            Assert.Equal("같이 · 가상C",UiThread.Find<Button>(w,"AddRelation_"+I("B")).Content);
            Assert.False(w.Session.Dirty);
            Assert.Equal(original,await File.ReadAllBytesAsync(Path.Combine(w.Session.Root,"configuration.json")));
            await WaitForPreference(w.Session.Root);

            Assert.Equal("2",UiThread.Find<TextBlock>(w,"WorkerOrder_"+I("B")).Text);
            Assert.Equal("3",UiThread.Find<TextBlock>(w,"WorkerOrder_"+I("D")).Text);
            MoveDown(Row(w,"A"));
            Assert.True(await w.Session.SaveAsync(),w.Session.Message);
            var reload=new MainWindow(w.Session.Root,false){ConfirmUnsavedChanges=_=>true};
            try
            {
                await reload.Session.LoadAsync();reload.Navigate("Workers");await reload.LastNavigation;
                Assert.True(UiThread.Find<CheckBox>(reload,"HideRetiredWorkers").IsChecked);
                Assert.Equal(Visibility.Collapsed,Row(reload,"C").Visibility);
                string[] expected=[I("B"),I("A"),I("C"),I("D"),I("E")];
                Assert.Equal(expected,reload.Session.Current.Workers.OrderBy(p=>p.DisplayOrder).Select(p=>p.Id));
                Assert.All(reload.Session.Current.Tracks,t=>Assert.Equal(expected,t.QueueWorkerIds));
                Assert.Equal(I("A"),reload.Session.Positions.QueueNext[I("week")]);
                Assert.Equal(I("D"),reload.Session.Positions.QueueNext[I("sat")]);
                ShowSurface(reload);
                Capture(Assert.IsType<Grid>(reload.Content),"Workers-HideRetired",1280,820,1);
            }
            finally { reload.Close(); }
        }
        finally { w.Close(); }
    });

    [Theory]
    [InlineData("B",true,false,"ACDBE","ADBE")]
    [InlineData("B",true,true,"ACDBE","ADBE")]
    [InlineData("D",false,false,"ADBCE","ADBE")]
    [InlineData("D",false,true,"ADBCE","ADBE")]
    public Task VisibleNeighborReorderUsesTheSameSlotForArrowAndAlt(
        string source,bool down,bool keyboard,string storedOrder,string visibleOrder) => UiThread.Run(async () =>
    {
        var today=DateOnly.FromDateTime(DateTime.Today);
        var initial=Own();
        var employees=initial.Workers.Select(worker=>worker with
        {
            Name="가상"+worker.Name,
            EmploymentEnd=worker.Id==I("C")?today.AddDays(-1):null
        }).ToArray();
        var w=await Window(initial with {Workers=employees},OwnPositions);
        try
        {
            w.Navigate("Workers");w.UpdateLayout();
            UiThread.Find<CheckBox>(w,"HideRetiredWorkers").IsChecked=true;
            await WaitForPreference(w.Session.Root);
            Assert.Equal(Visibility.Collapsed,Row(w,"C").Visibility);
            Assert.False(UiThread.Find<Button>(w,"WorkerUp_"+I("A")).IsEnabled);
            Assert.False(UiThread.Find<Button>(w,"WorkerDown_"+I("E")).IsEnabled);
            var arrow=UiThread.Find<Button>(w,(down?"WorkerDown_":"WorkerUp_")+I(source));
            if(keyboard)
            {
                var binding=Assert.Single(Row(w,source).InputBindings.OfType<KeyBinding>(),
                    b=>b.Key==(down?Key.Down:Key.Up)&&b.Modifiers==ModifierKeys.Alt);
                Assert.True(binding.Command.CanExecute(null));binding.Command.Execute(null);
            }
            else
            {
                Assert.True(arrow.IsEnabled);
                arrow.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }

            Assert.Equal(new[]{"1","2","3","4"},visibleOrder.Select(worker=>UiThread.Find<TextBlock>(w,"WorkerOrder_"+I(worker.ToString())).Text));
            Assert.True(await w.Session.SaveAsync(),w.Session.Message);
            var reload=new SettingsViewModel(w.Session.Root);await reload.LoadAsync();
            var expected=storedOrder.Select(worker=>I(worker.ToString())).ToArray();
            Assert.Equal(expected,reload.Current.Workers.OrderBy(worker=>worker.DisplayOrder).Select(worker=>worker.Id));
            Assert.All(reload.Current.Tracks,t=>Assert.Equal(expected,t.QueueWorkerIds));
            Assert.Equal(I("A"),reload.Positions.QueueNext[I("week")]);
            Assert.Equal(I("D"),reload.Positions.QueueNext[I("sat")]);
        }
        finally{w.Close();}
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ASharedSeatShowsTwoNamesOneBadgeAndKeepsTheSixWeekMonth(bool longNames) => UiThread.Run(async () =>
    {
        var draft=SharedDraft("2026-05",longNames);
        var w=await Window(draft.Snapshot.Settings,draft.Snapshot.OpeningPositions);
        ShowSurface(w);
        try
        {
            await new JsonStore(w.Session.Root).SaveAsync("drafts/2026-05.json",draft);
            Assert.True(await w.Roster.OpenMonthAsync("2026-05"));
            w.Navigate("Roster");await w.LastNavigation;
            var page=Assert.IsType<SimpleRosterPage>(((ContentControl)w.FindName("PageHost")).Content);await page.Ready;
            var (first,second)=Names(longNames);
            if(longNames)
            {
                Capture(Assert.IsType<Grid>(w.Content),"Roster-SharedNames",1280,820,1);
                UiThread.Click(w,"ListView");await page.LastOperation;
                Capture(Assert.IsType<Grid>(w.Content),"RosterList-SharedNames",1280,820,1);
                UiThread.Click(w,"CalendarView");await page.LastOperation;
            }
            CheckSeat(w,draft,first,second,longNames);
            var scroll=UiThread.Find<ScrollViewer>(w,"CalendarScroll");Assert.True(scroll.ScrollableHeight<.5);
            Assert.True(UiThread.Find<Border>(w,"RosterDate_2026-05-31").ActualHeight>=48);
            UiThread.Click(w,"ListView");await page.LastOperation;
            CheckSeat(w,draft,first,second,false);
        }
        finally { w.Close(); }
    });

    [Theory]
    [InlineData(PdfForm.Calendar)]
    [InlineData(PdfForm.Wall)]
    public Task SharedNamesUseTwoPdfBaselinesAndFitTheActualPreview(PdfForm form) => UiThread.Run(async () =>
    {
        var draft=SharedDraft("2026-12",false);
        var w=await Window(draft.Snapshot.Settings,draft.Snapshot.OpeningPositions);
        ShowSurface(w);
        try
        {
            await new JsonStore(w.Session.Root).SaveAsync("drafts/2026-12.json",draft);
            Assert.True(await w.Roster.OpenMonthAsync("2026-12"));
            w.Navigate("Roster");await w.LastNavigation;
            var roster=Assert.IsType<SimpleRosterPage>(((ContentControl)w.FindName("PageHost")).Content);await roster.Ready;
            UiThread.Click(w,"PrintRoster");
            var panel=UiThread.Find<PrintPreviewPanel>(w,"PrintPreviewPanel");
            UiThread.Find<ComboBox>(w,"PdfForm").SelectedValue=form.ToString();await panel.LastUpdate;
            Assert.NotNull(panel.Prepared);
            using var pdf=PdfDocument.Open(panel.Prepared.Bytes);
            Assert.Equal(1,pdf.NumberOfPages);
            Capture(Assert.IsType<Grid>(w.Content),$"PrintPreview-{form}",1280,820,1);
            var pdfPage=Assert.Single(panel.Prepared.Pages);File.WriteAllBytes(Path.Combine(Output(),$"SharedNames-{form}.png"),pdfPage.Png);
            var shifts=PdfGoldenOracle.CalendarLetters(pdf.GetPage(1),1).GroupBy(l=>Math.Round(l.StartBaseLine.Y,2)).OrderByDescending(g=>g.Key).Select(g=>string.Concat(g.Select(l=>l.Value))).ToArray();
            Assert.Contains(shifts,l=>l.Contains("가상가람",StringComparison.Ordinal)&&!l.Contains("가상누리",StringComparison.Ordinal));
            Assert.Contains(shifts,l=>l.Contains("가상누리",StringComparison.Ordinal)&&!l.Contains("가상가람",StringComparison.Ordinal));
            var viewport=UiThread.Find<ScrollViewer>(w,"PdfViewport");w.UpdateLayout();Assert.Equal(0,viewport.ScrollableHeight);
            UiThread.Click(w,"ClosePrintPreview");await roster.LastOperation;
        }
        finally { if(AppModal.IsOpen(w))UiThread.Click(w,"ClosePrintPreview");w.Close(); }
    });

    [Theory]
    [InlineData(PdfForm.Calendar)]
    [InlineData(PdfForm.Wall)]
    public void LongSharedPdfNamesWrapWithoutLosingAnyLetters(PdfForm form)
    {
        var draft=SharedDraft("2026-12",true);
        var options=new PdfPrintSettings(form,PaperKind.A4,PageOrientation.Portrait,PdfNameMode.Full,D(20));
        var layout=PdfPrintComposer.Compose(OutputModel.Create(draft,false),options);
        using var pdf=PdfDocument.Open(PdfRenderer.Render(layout.Document));
        Assert.Equal(1,pdf.NumberOfPages);
        var (first,second)=Names(true);
        var ink=PdfGoldenOracle.CalendarLetters(pdf.GetPage(1),1).Where(letter=>
        {
            var (r,g,b)=letter.Color.ToRGBValues();
            return Math.Abs(r-27/255d)<.001&&Math.Abs(g-31/255d)<.001&&Math.Abs(b-39/255d)<.001;
        }).ToArray();
        Assert.Equal(first+second,string.Concat(ink.Select(l=>l.Value)));
        Assert.True(ink.Select(l=>Math.Round(l.StartBaseLine.Y,2)).Distinct().Count()>=3);
        Assert.All(ink,letter=>Assert.True(letter.FontSize>=7));
    }

    private static Grid Row(MainWindow w,string id)=>Assert.IsType<Grid>(UiThread.Find<TextBox>(w,"WorkerName_"+I(id)).Parent);

    private static void MoveDown(Grid row)
    {
        var binding=Assert.Single(row.InputBindings.OfType<KeyBinding>(),b=>b.Key==Key.Down&&b.Modifiers==ModifierKeys.Alt);
        binding.Command.Execute(null);
    }

    private static async Task WaitForPreference(string root)
    {
        for(int attempt=0;attempt<100&&!File.Exists(Path.Combine(root,"ui-preferences.json"));attempt++)await Task.Delay(10);
        Assert.True(File.Exists(Path.Combine(root,"ui-preferences.json")));
    }

    private static (string First,string Second) Names(bool longNames)=>longNames
        ?("가상가람아름다운한글근무이름","가상누리반짝이는한글근무이름"):("가상가람","가상누리");

    private static DraftRoster SharedDraft(string month,bool longNames)
    {
        var (first,second)=Names(longNames);var seed=Basic(3);
        var people=seed.Workers.Select((w,i)=>w with {Name=new[]{first,second,"가상보라"}[i]}).ToArray();
        var mapped=SimpleSettingsMapper.Write(seed with {Workers=people},EmptyPositions,[SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Duty)],new(false,false,false),grouping:ScheduleGrouping.AllTogether);
        var pair=new WorkRelationParams(RelationKind.Together,I("A"),I("B"),null,null){SharedSlot=true};
        var settings=mapped.Settings with {Rules=mapped.Settings.Rules.Append(Rule(RuleKind.WorkRelation,pair,Severity.Required)).ToArray()};
        var firstDay=DateOnly.ParseExact(month+"-01","yyyy-MM-dd");var track=Assert.Single(settings.Tracks);
        var cells=Enumerable.Range(0,31).SelectMany(day=>new[]{I("A"),I("B")}.Select(id=>new RosterCell(firstDay.AddDays(day),id,track.QueueShiftTypeId,track.Id,CellState.Shift,CellOrigin.Generated))).ToArray();
        return new(month,cells,new(settings,mapped.Positions,[],42,new([],[])),mapped.Positions,[],[],new(OutputLayout.Calendar,PaperKind.A4,PageOrientation.Landscape,null,new Dictionary<string,string>()));
    }

    private static void CheckSeat(MainWindow w,DraftRoster draft,string first,string second,bool compact)
    {
        var id=draft.YearMonth+"-01_"+I("A")+"_"+draft.Cells[0].ShiftTypeId;
        var seat=UiThread.Find<Button>(w,id);w.UpdateLayout();var text=Logical(seat).OfType<TextBlock>().ToArray();
        Assert.Single(text,block=>block.Text=="당");
        var a=Assert.Single(text,block=>block.Text==first);var b=Assert.Single(text,block=>block.Text==second);
        Assert.True(a.TranslatePoint(new Point(),seat).Y<b.TranslatePoint(new Point(),seat).Y);
        Assert.Equal(TextWrapping.NoWrap,a.TextWrapping);Assert.Equal(TextWrapping.NoWrap,b.TextWrapping);
        if(compact){Assert.Equal(11,a.FontSize);Assert.Equal(11,b.FontSize);Assert.Equal(TextTrimming.CharacterEllipsis,a.TextTrimming);}
        Assert.Equal(first+" · "+second+" 같이 근무",seat.ToolTip);
        Assert.EndsWith(" — "+first+"·"+second,AutomationProperties.GetName(seat));
    }

    private static IEnumerable<DependencyObject> Logical(DependencyObject item)
    {
        yield return item;
        foreach(var child in LogicalTreeHelper.GetChildren(item).OfType<DependencyObject>())
            foreach(var descendant in Logical(child))yield return descendant;
    }

    private static void ShowSurface(MainWindow w)
    {
        w.WindowStyle=WindowStyle.None;w.ResizeMode=ResizeMode.NoResize;w.Width=1280;w.Height=820;w.Left=20000;w.Top=0;w.Show();
    }

    private static string Output()
    {
        var path=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../../artifacts/ui-v2-match/feedback-1220/after"));
        Directory.CreateDirectory(path);return path;
    }

    private static void Capture(FrameworkElement element,string name,int width,int height,double scale)
    {
        element.UpdateLayout();
        var bitmap=new RenderTargetBitmap((int)(width*scale),(int)(height*scale),96*scale,96*scale,PixelFormats.Pbgra32);bitmap.Render(element);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream=File.Create(Path.Combine(Output(),name+".png"));encoder.Save(stream);
    }
}
