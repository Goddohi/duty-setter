using System.Windows.Controls;
using DutySetter.App.Simple;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class UiV2FifthReviewTests
{
    [Theory]
    [InlineData("none",false,true)]
    [InlineData("all",false,true)]
    [InlineData("partial",false,true)]
    [InlineData("excludes-returner",false,false)]
    [InlineData("none",true,true)]
    [InlineData("all",true,true)]
    [InlineData("partial",true,true)]
    public Task OpeningLeaveTurnSurvivesEligibilityListAndMonthBoundary(string restriction,bool monthEnd,bool owesTurn) => UiThread.Run(async () =>
    {
        var settings=Named(SingleQueue(5));
        var leave=monthEnd?D(31):D(1);
        var rules=new List<RuleConfig>{Rule(RuleKind.Unavailable,severity:Severity.Required)};
        string[] allowed=restriction switch
        {
            "all"=>["A","B","C","D","E"],
            "partial"=>["A","B","C","D"],
            "excludes-returner"=>["B","C","D","E"],
            _=>[]
        };
        if(allowed.Length>0)
            rules.Add(Rule(RuleKind.ShiftSpecific,new AllowedWorkersParams(I("weekday"),allowed.Select(I).ToArray()),Severity.Required));
        settings=settings with
        {
            Tracks=[settings.Tracks[0] with {LeaveTurnPolicy=LeaveTurnPolicy.ReturnFirst}],
            Workers=settings.Workers.Select(worker=>worker.Id==I("A")?worker with {UnavailableDates=[leave]}:worker).ToArray(),
            Rules=rules,
            DateExceptions=monthEnd?Enumerable.Range(1,30).Select(day=>new DateException(D(day),DateExceptionKind.Off,[],[])).ToArray():[]
        };
        var opening=EmptyPositions with {QueueNext=new Dictionary<string,string>{[I("week")]=I("A")}};
        var window=await Window(settings,opening);
        window.Roster.SelectInitialPositions=null;
        try
        {
            var page=await Open(window,"2026-12");
            UiThread.Click(window,"GenerateRoster");
            await MonthlyQueueUiTests.WaitForDialog(window,page);
            Assert.Equal(I("B"),UiThread.Find<ComboBox>(window,"InitialNext_"+I("week")).SelectedValue);
            UiThread.Click(window,"SaveInitialPositions");
            await page.LastOperation;
            var draft=Assert.IsType<DraftRoster>(window.Roster.Draft);
            Assert.Equal(I("B"),Assigned(draft,leave).WorkerId);
            var turns=draft.TurnEvents.Where(turn=>turn.WorkerId==I("A")).ToArray();
            if(owesTurn)
            {
                Assert.Equal(I("A"),draft.Snapshot.OpeningPositions.QueueNext[I("week")]);
                Assert.Equal(leave,Assert.Single(turns,turn=>turn.Kind==TurnEventKind.Deferred).Date);
            }
            else
            {
                Assert.Empty(turns);
                Assert.DoesNotContain(draft.Cells,cell=>cell.WorkerId==I("A")||cell.State==CellState.Unfilled);
            }

            if(!monthEnd)
            {
                var resumed=Assigned(draft,D(2));
                Assert.Equal(I(owesTurn?"A":"C"),resumed.WorkerId);
                Assert.Equal(owesTurn,resumed.FulfillsDeferredTurn);
                if(owesTurn)
                {
                    Assert.Equal(D(2),Assert.Single(turns,turn=>turn.Kind==TurnEventKind.Fulfilled).Date);
                    Assert.Equal(I("C"),Assigned(draft,D(3)).WorkerId);
                }
                return;
            }

            Assert.Equal(I("C"),draft.EndPositions.QueueNext[I("week")]);
            Assert.Equal(new DeferredTurn(I("A"),D(31),0),Assert.Single(draft.EndPositions.QueueDeferred[I("week")]));
            Assert.True(await window.Roster.ConfirmAsync(),window.Roster.Message);
            var january=await Open(window,"2027-01");
            Assert.Equal(I("C"),window.Roster.Positions!.QueueNext[I("week")]);
            Assert.Equal(new DeferredTurn(I("A"),D(31),0),Assert.Single(window.Roster.Positions.QueueDeferred[I("week")]));
            UiThread.Click(window,"GenerateRoster");
            await january.LastOperation;
            var resumedJanuary=Assigned(window.Roster.Draft!,new(2027,1,4));
            Assert.Equal(I("A"),resumedJanuary.WorkerId);
            Assert.True(resumedJanuary.FulfillsDeferredTurn);
            Assert.Equal(I("C"),Assigned(window.Roster.Draft!,new(2027,1,5)).WorkerId);
        }
        finally { if(AppModal.IsOpen(window))UiThread.Click(window,"ModalCancel");window.Close(); }
    });

    [Theory]
    [InlineData("retired",null)]
    [InlineData("no-duty",null)]
    [InlineData("first-day-unavailable","A")]
    [InlineData("count-edited","A")]
    public Task CardAndBothEditorsShareAnEligibleRegenerationDefault(string change,string? expected) => UiThread.Run(async () =>
    {
        var original=Named(SingleQueue());
        var opening=EmptyPositions with {QueueNext=new Dictionary<string,string>{[I("week")]=I("C")}};
        var window=await Window(original,opening);
        try
        {
            await Create(window.Roster,opening,"2026-10");
            Assert.True(await window.Roster.ConfirmAsync(),window.Roster.Message);
            await Create(window.Roster,opening);
            Assert.Equal(I("C"),Assigned(window.Roster.Draft!,D(1)).WorkerId);
            var updated=window.Session.Current;
            updated=updated with {Tracks=[updated.Tracks[0] with {PeoplePerDay=2}]};
            updated=change switch
            {
                "retired"=>updated with {Workers=updated.Workers.Select(worker=>worker with {EmploymentEnd=new(2026,11,30)}).ToArray()},
                "no-duty"=>updated with {DateExceptions=Enumerable.Range(1,31).Select(day=>new DateException(D(day),DateExceptionKind.Off,[],[])).ToArray()},
                "first-day-unavailable"=>updated with
                {
                    Workers=updated.Workers.Select(worker=>worker with {UnavailableDates=[D(1)]}).ToArray(),
                    Rules=[Rule(RuleKind.Unavailable,severity:Severity.Required)]
                },
                _=>updated
            };
            Assert.True(window.Session.Change(updated));
            Assert.True(await window.Session.SaveAsync(),window.Session.Message);
            window.Roster.SelectInitialPositions=null;
            var config=Path.Combine(window.Session.Root,"configuration.json");
            var draftPath=Path.Combine(window.Session.Root,"drafts/2026-12.json");
            var saved=await File.ReadAllBytesAsync(config);
            var originalDraft=await File.ReadAllBytesAsync(draftPath);
            var page=await Open(window,"2026-12");
            Assert.True(window.Roster.NeedsStartBasisReview);
            Assert.Equal("이번 초안은 가상C부터",UiThread.Find<TextBlock>(window,"DraftNextTurn_"+I("week")).Text);
            Assert.Equal(expected is null?"저장한 차례 미정\n이번 권장 시작 없음":"저장한 차례 가상C\n이번 권장 시작 가상A",
                UiThread.Find<TextBlock>(window,"ReviewStartBasis_"+I("week")).Text);
            Assert.Equal(expected is null?"다시 만들기 기본값 없음":"다시 만들기 기본값은 가상A",
                UiThread.Find<TextBlock>(window,"RegenerateNextTurn_"+I("week")).Text);

            foreach(var (button,prefix) in new[]{("ChangeNextPositions","Recovery"),("RegenerateWithCurrentSettings","Initial")})
            {
                UiThread.Click(window,button);
                await MonthlyQueueUiTests.WaitForDialog(window,page);
                if(expected is null)
                {
                    Assert.Equal("이 달에 근무할 사람이 없습니다.",UiThread.Find<TextBlock>(window,prefix+"NoCandidate_"+I("week")).Text);
                    Assert.Throws<KeyNotFoundException>(()=>UiThread.Find<ComboBox>(window,prefix+"Next_"+I("week")));
                }
                else Assert.Equal(I(expected),UiThread.Find<ComboBox>(window,prefix+"Next_"+I("week")).SelectedValue);
                UiThread.Click(window,"ModalCancel");
                await page.LastOperation;
            }
            Assert.Equal(I("C"),window.Session.Positions.QueueNext[I("week")]);
            Assert.Equal(saved,await File.ReadAllBytesAsync(config));
            Assert.Equal(originalDraft,await File.ReadAllBytesAsync(draftPath));
        }
        finally { if(AppModal.IsOpen(window))UiThread.Click(window,"ModalCancel");window.Close(); }
    });

    private static RosterCell Assigned(DraftRoster draft,DateOnly date)=>
        Assert.Single(draft.Cells,cell=>cell.Date==date&&cell.State==CellState.Shift);

    private static Settings Named(Settings settings)=>settings with
    {
        Workers=settings.Workers.Select(worker=>worker with {Name="가상"+worker.Name}).ToArray()
    };

    private static async Task<SimpleRosterPage> Open(MainWindow window,string month)
    {
        Assert.True(await window.Roster.OpenMonthAsync(month),window.Roster.Message);
        window.Navigate("Roster");
        var page=Assert.IsType<SimpleRosterPage>(((ContentControl)window.FindName("PageHost")).Content);
        await page.Ready;
        return page;
    }
}
