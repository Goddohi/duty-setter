using System.Windows;
using System.Windows.Controls;
using DutySetter.App.Simple;
using DutySetter.Storage;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class MonthlyQueueUiTests
{
    [Theory]
    [InlineData(false,"D")]
    [InlineData(true,"G")]
    public Task FirstMonthFiltersCandidatesButKeepsInclusiveEmploymentBoundaries(bool shared,string expected) => UiThread.Run(async () =>
    {
        var settings=NamedWorkers() with
        {
            Workers=NamedWorkers().Workers.Select(person=>person.Id switch
            {
                var id when id==I("B")=>person with {EmploymentEnd=D(1)},
                var id when id==I("C")=>person with {EmploymentEnd=new(2026,11,30)},
                var id when id==I("E")=>person with {EmploymentStart=D(31)},
                var id when id==I("F")=>person with {EmploymentStart=new(2027,1,1)},
                _=>person
            }).ToArray()
        };
        if(shared)settings=settings with {Rules=settings.Rules.Append(
            Rule(RuleKind.WorkRelation,new WorkRelationParams(RelationKind.Together,I("C"),I("D"),null,null){SharedSlot=true},
                Severity.Required)).ToArray()};
        var opening=Opening("C");
        var w=await Window(settings,opening);
        w.Roster.SelectInitialPositions=null;
        try
        {
            string configuration=Path.Combine(w.Session.Root,"configuration.json");
            var saved=await File.ReadAllBytesAsync(configuration);
            var page=await Open(w,"2026-12");
            UiThread.Click(w,"GenerateRoster");
            await WaitForDialog(w,page);
            var week=UiThread.Find<ComboBox>(w,"InitialNext_"+I("week"));
            var saturday=UiThread.Find<ComboBox>(w,"InitialNext_"+I("sat"));
            Assert.Equal((shared?new[]{"A","B","E","G"}:new[]{"A","B","D","E","G"}).Select(I),Values(week));
            Assert.Equal((shared?new[]{"A","G"}:new[]{"A","D","G"}).Select(I),Values(saturday));
            Assert.Equal(I(expected),week.SelectedValue);
            Assert.Equal(I(expected),saturday.SelectedValue);
            Assert.Contains("가상B · 12월 1일까지",Labels(week));
            Assert.Contains("가상E · 12월 31일부터 · 첫 배정 가능 12월 31일",Labels(week));
            Assert.Equal($"가상C(퇴사)를 건너뛰고 가상{expected}부터",UiThread.Find<TextBlock>(w,"InitialSkip_"+I("week")).Text);
            UiThread.Click(w,"SaveInitialPositions");
            await page.LastOperation;
            Assert.Equal(I(expected),Assert.Single(w.Roster.Draft!.Cells,cell=>cell.Date==D(1)).WorkerId);
            Assert.Equal(I(expected),Assert.Single(w.Roster.Draft.Cells,cell=>cell.Date==D(5)).WorkerId);
            Assert.Equal(saved,await File.ReadAllBytesAsync(configuration));
            Assert.Equal(I("C"),w.Session.Positions.QueueNext[I("week")]);
        }
        finally { if(AppModal.IsOpen(w))UiThread.Click(w,"ModalCancel");w.Close(); }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ContinuedMonthUsesEligiblePointerAndCanOverrideForOneGeneration(bool openFromCard) => UiThread.Run(async () =>
    {
        var settings=NamedWorkers();
        var weekTrack=settings.Tracks[0] with {Name="평일 당직"};
        settings=settings with
        {
            Tracks=[weekTrack],
            DayClasses=settings.DayClasses.Select(day=>day with {Working=day.Class==DayClass.Weekday}).ToArray(),
            DateExceptions=Enumerable.Range(3,26).Select(day=>new DateException(new(2027,2,day),DateExceptionKind.Off,[],[])).ToArray(),
            Workers=settings.Workers.Select(person=>person.Id switch
            {
                var id when id==I("B")=>person with {EmploymentEnd=new(2027,2,14)},
                var id when id==I("C")=>person with {EmploymentEnd=new(2026,11,30)},
                var id when id==I("F")=>person with {EmploymentStart=new(2027,2,16)},
                var id when id==I("G")=>person with {EmploymentStart=new(2027,3,1)},
                _=>person
            }).ToArray()
        };
        var opening=EmptyPositions with {QueueNext=new Dictionary<string,string>{[I("week")]=I("D")}};
        var w=await Window(settings,opening);
        try
        {
            await Create(w.Roster,opening,"2027-01");
            Assert.True(await w.Roster.ConfirmAsync(),w.Roster.Message);
            var january=w.Roster.Confirmed!;
            Assert.Equal(I("B"),Assert.Single(january.Cells,cell=>cell.Date==new DateOnly(2027,1,29)).WorkerId);
            Assert.Equal(I("C"),january.EndPositions.QueueNext[I("week")]);
            // Missing debt requires a review; a complete record can use the card without a forced review.
            var store=new JsonStore(w.Session.Root);
            if(!openFromCard)await store.SaveAsync("confirmed/2027-01.json",january with
            {
                EndPositions=january.EndPositions with {QueueDeferred=new Dictionary<string,IReadOnlyList<DeferredTurn>>()}
            });
            string history=Path.Combine(w.Session.Root,"confirmed/2027-01.json");
            string configuration=Path.Combine(w.Session.Root,"configuration.json");
            var savedHistory=await File.ReadAllBytesAsync(history);
            var savedConfiguration=await File.ReadAllBytesAsync(configuration);

            var page=await Open(w,"2027-02");
            Assert.Equal("평일 당직 · 가상D부터",UiThread.Find<TextBlock>(w,"NextTurn_"+I("week")).Text);
            Assert.Equal("가상C(퇴사)를 건너뛰고 가상D부터",UiThread.Find<TextBlock>(w,"NextTurnSkip_"+I("week")).Text);
            string button=openFromCard?"ChangeNextPositions":"GenerateRoster";
            UiThread.Click(w,button);
            await WaitForDialog(w,page);
            Assert.Equal("계속 진행할까요?",UiThread.Find<TextBlock>(w,"ModalTitle").Text);
            var choice=UiThread.Find<ComboBox>(w,"RecoveryNext_"+I("week"));
            Assert.Equal(new[]{I("A"),I("B"),I("D"),I("E")},Values(choice));
            Assert.Equal(I("D"),choice.SelectedValue);
            Assert.Contains("가상B · 2월 14일까지",Labels(choice));
            Assert.Equal("가상C(퇴사)를 건너뛰고 가상D부터",UiThread.Find<TextBlock>(w,"RecoverySkip_"+I("week")).Text);
            choice.SelectedValue=I("E");
            Assert.Equal("직접 지정",UiThread.Find<TextBlock>(w,"RecoveryDirect_"+I("week")).Text);
            Assert.Equal(Visibility.Visible,UiThread.Find<TextBlock>(w,"RecoveryDirect_"+I("week")).Visibility);
            UiThread.Click(w,"ResetRecoveryNext_"+I("week"));
            Assert.Equal(I("D"),choice.SelectedValue);
            Assert.Equal(Visibility.Collapsed,UiThread.Find<TextBlock>(w,"RecoveryDirect_"+I("week")).Visibility);
            choice.SelectedValue=I("E");
            UiThread.Click(w,"ModalCancel");
            await page.LastOperation;
            Assert.Null(w.Roster.Draft);
            Assert.Equal(savedConfiguration,await File.ReadAllBytesAsync(configuration));

            UiThread.Click(w,button);
            await WaitForDialog(w,page);
            choice=UiThread.Find<ComboBox>(w,"RecoveryNext_"+I("week"));
            Assert.Equal(I("D"),choice.SelectedValue);
            if(openFromCard)choice.SelectedValue=I("E");
            UiThread.Click(w,"SaveRecoveryPositions");
            await page.LastOperation;
            string expected=openFromCard?I("E"):I("D");
            Assert.Equal(expected,Assert.Single(w.Roster.Draft!.Cells,cell=>cell.Date==new DateOnly(2027,2,1)).WorkerId);
            Assert.Equal(openFromCard?I("A"):I("E"),Assert.Single(w.Roster.Draft.Cells,cell=>cell.Date==new DateOnly(2027,2,2)).WorkerId);
            Assert.Equal(expected,w.Roster.Draft.Snapshot.OpeningPositions.QueueNext[I("week")]);
            Assert.True(await w.Roster.ConfirmAsync(),w.Roster.Message);
            Assert.Equal(expected,w.Roster.Confirmed!.Snapshot.OpeningPositions.QueueNext[I("week")]);
            Assert.Equal(savedHistory,await File.ReadAllBytesAsync(history));
            Assert.Equal(savedConfiguration,await File.ReadAllBytesAsync(configuration));

            Assert.True(await w.Roster.OpenMonthAsync("2027-03"),w.Roster.Message);
            Assert.Equal(openFromCard?I("B"):I("F"),w.Roster.Positions!.QueueNext[I("week")]);
            Assert.True(await w.Roster.GenerateAsync(),w.Roster.Message);
            Assert.Equal(openFromCard?I("D"):I("F"),Assert.Single(w.Roster.Draft!.Cells,
                cell=>cell.Date==new DateOnly(2027,3,2)).WorkerId);
        }
        finally { if(AppModal.IsOpen(w))UiThread.Click(w,"ModalCancel");w.Close(); }
    });

    private static Settings NamedWorkers()
    {
        var settings=Own();
        var workers=Enumerable.Range(0,7).Select(index=>Worker(((char)('A'+index)).ToString()) with
        {
            Name="가상"+(char)('A'+index),DisplayOrder=index
        }).ToArray();
        return settings with
        {
            Workers=workers,
            Tracks=settings.Tracks.Select(track=>track with {QueueWorkerIds=workers.Select(person=>person.Id).ToArray()}).ToArray()
        };
    }

    private static StartPositions Opening(string worker) => EmptyPositions with
    {
        QueueNext=new Dictionary<string,string>{[I("week")]=I(worker),[I("sat")]=I(worker)}
    };

    private static async Task<SimpleRosterPage> Open(MainWindow window,string month)
    {
        Assert.True(await window.Roster.OpenMonthAsync(month),window.Roster.Message);
        window.Navigate("Roster");
        var page=Assert.IsType<SimpleRosterPage>(((ContentControl)window.FindName("PageHost")).Content);
        await page.Ready;
        return page;
    }

    internal static async Task WaitForDialog(Window window,SimpleRosterPage page)
    {
        for(int i=0;i<200&&!AppModal.IsOpen(window)&&!page.LastOperation.IsCompleted;i++)
            await Task.Delay(10);
        Assert.True(AppModal.IsOpen(window));
    }

    private static IEnumerable<string> Values(ComboBox choice) => Items(choice,"Id");
    private static IEnumerable<string> Labels(ComboBox choice) => Items(choice,"Name");
    private static IEnumerable<string> Items(ComboBox choice,string property) =>
        choice.Items.Cast<object>().Select(item=>(string)item.GetType().GetProperty(property)!.GetValue(item)!);
}
