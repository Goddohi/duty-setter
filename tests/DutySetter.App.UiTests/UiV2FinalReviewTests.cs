using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using ClosedXML.Excel;
using DutySetter.App.Simple;
using DutySetter.App.ViewModels;
using DutySetter.App.Views;
using DutySetter.Domain.Validation;
using UglyToad.PdfPig;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class UiV2FinalReviewTests
{
    [Fact]
    public Task ShiftCardsShowDistinguishingSuffixAndExposeLongNames() => UiThread.Run(async () =>
    {
        var settings=Own();
        var types=settings.ShiftTypes.Select((type,i)=>type with {Name=$"평일 야간지원{i+1}"}).ToArray();
        var w=await Window(settings with {ShiftTypes=types});
        w.Width=1280;
        w.Height=820;
        w.Show();
        try
        {
            w.Navigate("Shifts");
            w.UpdateLayout();
            foreach(var (expected,day) in new[]{("야간지원1","Weekday"),("야간지원2","Saturday")})
            {
                var title=FindText(w,expected);
                var formatted=new FormattedText(expected,CultureInfo.GetCultureInfo("ko-KR"),
                    FlowDirection.LeftToRight,new Typeface(title.FontFamily,title.FontStyle,title.FontWeight,title.FontStretch),
                    title.FontSize,title.Foreground,VisualTreeHelper.GetDpi(title).PixelsPerDip);
                Assert.True(title.ActualWidth>=formatted.Width,expected);
                var start=UiThread.Find<TextBox>(w,$"Start_{day}_0");
                Assert.True(title.TranslatePoint(new Point(formatted.Width,0),start).X<=0,expected);
            }

            var longName=new string('가',48)+"지원";
            Assert.True(w.Session.Change(settings with {ShiftTypes=[types[0] with {Name=longName},types[1]]}));
            Assert.True(await w.Session.SaveAsync());
            w.Navigate("Workers");
            w.Navigate("Shifts");
            w.UpdateLayout();
            var longTitle=FindText(w,longName);
            Assert.Equal(TextTrimming.CharacterEllipsis,longTitle.TextTrimming);
            Assert.Equal(longName,AutomationProperties.GetName(longTitle));
            Assert.Equal(longName,longTitle.ToolTip);
            Assert.True(longTitle.Focusable);
            Assert.True(ToolTipService.GetShowsToolTipOnKeyboardFocus(longTitle));
        }
        finally { w.Close(); }
    });

    [Fact]
    public void SplittingAFullLengthShiftBeforeAddingWorkersCreatesDistinctQueues()
    {
        var source=Own();
        var name=new string('가',48)+"지원";
        var type=source.ShiftTypes[0] with {Name=name};
        source=source with
        {
            ScheduleGrouping=ScheduleGrouping.AllTogether,Workers=[],Tracks=[],ShiftTypes=[type],
            Rules=[Rule(RuleKind.DailyStaffing,new DailyStaffingParams([
                new(DayClass.Weekday,null,type.Id,1),new(DayClass.Saturday,null,type.Id,1),
                new(DayClass.Sunday,null,type.Id,1),new(DayClass.Holiday,null,type.Id,1)]),Severity.Required)]
        };
        var split=SimpleSettingsMapper.Write(source,EmptyPositions,SimpleSettingsMapper.Read(source),
            new(false,false,false),grouping:ScheduleGrouping.Separate);
        var mapped=SimpleSettingsMapper.Workers(split.Settings,split.Positions,[Worker("가상한솔")]);
        Assert.Equal(name,Assert.Single(mapped.Settings.ShiftTypes).Name);
        Assert.Equal(3,mapped.Settings.Tracks.Select(track=>track.Id).Distinct().Count());
        Assert.All(mapped.Settings.Tracks,track=>Assert.Equal(I("weekday"),track.QueueShiftTypeId));
        Assert.Empty(SettingsValidator.ValidateStored(mapped.Settings));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task CountEditsPreserveFiftyCharacterShiftNameAndIdentity(bool mergeDays) => UiThread.Run(async () =>
    {
        string expected=mergeDays?"평일 "+new string('가',45)+"지원":new string('가',48)+"지원";
        var settings=Own();
        var w=await Window(settings with {ShiftTypes=[settings.ShiftTypes[0] with {Name=expected},settings.ShiftTypes[1]]});
        try
        {
            w.Navigate("Shifts");
            if(mergeDays)UiThread.SelectRadio(w,"ScheduleMode_3");
            UiThread.Find<TextBox>(w,"Count_Weekday_0").Text="2";
            Assert.True(await w.Session.SaveAsync(),w.Session.Message);

            var restored=new SettingsViewModel(w.Session.Root);
            await restored.LoadAsync();
            Assert.Equal(expected,restored.Current.ShiftTypes.Single(type=>type.Id==I("weekday")).Name);
            var queue=Assert.Single(restored.Current.Tracks,track=>track.Id==I("week"));
            Assert.Equal(I("weekday"),queue.QueueShiftTypeId);
            Assert.Equal(2,queue.PeoplePerDay);
            Assert.Equal(mergeDays?ScheduleGrouping.AllTogether:ScheduleGrouping.Separate,restored.Current.ScheduleGrouping);
        }
        finally { w.Close(); }
    });

    [Fact]
    public Task ReorderedNamesakesKeepTheSameNumbersInRosterPreviewPdfAndExcel() => UiThread.Run(async () =>
    {
        var settings=SingleQueue(2);
        var opening=EmptyPositions with {QueueNext=new Dictionary<string,string>{[I("week")]=I("B")}};
        var w=await Window(settings with
        {
            Workers=settings.Workers.Select(person=>person with {Name="가상가람"}).ToArray(),
            ShiftTypes=[settings.ShiftTypes[0] with {Name="당직",ShortLabel="당"}]
        },opening);
        w.Show();
        try
        {
            w.Navigate("Workers");
            var workers=Assert.IsType<SimpleWorkersPage>(((ContentControl)w.FindName("PageHost")).Content);
            workers.MoveWorker(I("B"),I("A"));
            Assert.True(await w.Session.SaveAsync(),w.Session.Message);
            await Create(w.Roster,opening);
            Assert.Equal(I("B"),Assert.Single(w.Roster.Draft!.Cells,cell=>cell.Date==D(1)).WorkerId);
            Assert.Equal(I("A"),Assert.Single(w.Roster.Draft.Cells,cell=>cell.Date==D(2)).WorkerId);
            w.Navigate("Roster");
            var roster=Assert.IsType<SimpleRosterPage>(((ContentControl)w.FindName("PageHost")).Content);
            await roster.Ready;
            Assert.EndsWith("가상가람 (2)",AutomationProperties.GetName(
                UiThread.Find<Button>(w,$"2026-12-01_{I("B")}_{I("weekday")}")));
            Assert.EndsWith("가상가람 (1)",AutomationProperties.GetName(
                UiThread.Find<Button>(w,$"2026-12-02_{I("A")}_{I("weekday")}")));
            Assert.Equal("가상가람 (2)",UiThread.Find<TextBlock>(w,"CountName_"+I("B")).Text);
            Assert.Equal("가상가람 (1)",UiThread.Find<TextBlock>(w,"CountName_"+I("A")).Text);

            var excel=Path.Combine(w.Session.Root,"namesakes.xlsx");
            roster.SelectExcelPath=()=>excel;
            UiThread.Click(w,"ExcelRoster");
            await roster.LastOperation;
            using var workbook=new XLWorkbook(excel);
            var calendar=workbook.Worksheet("달력형");
            Assert.Equal(D(1).ToDateTime(TimeOnly.MinValue),calendar.Cell("C4").GetDateTime());
            Assert.Equal(D(2).ToDateTime(TimeOnly.MinValue),calendar.Cell("D4").GetDateTime());
            Assert.Equal("가상가람 (2)\n당직",calendar.Cell("C5").GetString());
            Assert.Equal("가상가람 (1)\n당직",calendar.Cell("D5").GetString());
            var people=workbook.Worksheet("사람별");
            Assert.Equal("가상가람 (2)",people.Cell("A4").GetString());
            Assert.Equal("당",people.Cell("B4").GetString());
            Assert.Equal("가상가람 (1)",people.Cell("A5").GetString());
            Assert.Equal("당",people.Cell("C5").GetString());

            var path=Path.Combine(w.Session.Root,"namesakes.pdf");
            roster.Printing.SelectPdfPath=_=>path;
            UiThread.Click(w,"PrintRoster");
            var preview=UiThread.Find<PrintPreviewPanel>(w,"PrintPreviewPanel");
            await preview.LastUpdate;
            Assert.NotNull(preview.Prepared);
            UiThread.Click(w,"SavePreviewPdf");
            await preview.LastOperation;
            Assert.Equal(preview.Prepared.Bytes,await File.ReadAllBytesAsync(path));
            using var pdf=PdfDocument.Open(path);
            Assert.Contains("1가상가람 (2)2가상가람 (1)3",Assert.Single(pdf.GetPages()).Text);
            UiThread.Click(w,"ClosePrintPreview");
            await roster.LastOperation;
        }
        finally
        {
            if(AppModal.IsOpen(w))UiThread.Click(w,"ClosePrintPreview");
            w.Close();
        }
    });

    private static TextBlock FindText(DependencyObject root,string value) =>
        Assert.Single(Descendants(root).OfType<TextBlock>(),text=>text.Text==value);

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root) =>
        LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>().SelectMany(child=>Descendants(child).Prepend(child));
}
