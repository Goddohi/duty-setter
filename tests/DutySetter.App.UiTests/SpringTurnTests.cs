using System.Windows.Controls;
using DutySetter.App.Simple;
using DutySetter.Engine;
using DutySetter.Engine.Carry;
using DutySetter.Storage;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class SpringTurnTests
{
    private static readonly string Week = I("week");
    private static StartPositions Opening(string name) => EmptyPositions with
    {
        QueueNext = new Dictionary<string, string> { [Week] = I(name) }
    };

    private static Settings March(string inactive)
    {
        var s = SingleQueue(5);
        return s with
        {
            Workers = s.Workers.Select(w => w with
            {
                Name = "가상" + w.Name,
                EmploymentStart = inactive.Contains(w.Name) ? new DateOnly(2026, 11, 1) : null,
                EmploymentEnd = inactive.Contains(w.Name) ? new DateOnly(2026, 11, 30) :
                    inactive == "all" ? new DateOnly(2027, 3, 31) : null
            }).ToArray(),
            DateExceptions = Enumerable.Range(1, 30).Select(day =>
                new DateException(new(2027, 3, day), DateExceptionKind.Off, [], [])).ToArray()
        };
    }

    [Theory]
    [InlineData("E", "D", "A")]
    [InlineData("CD", "B", "E")]
    [InlineData("all", "B", null)]
    public Task MarchPreviewCarryAprilCardAndFirstAssignmentAgree(string inactive, string last, string? expected) =>
        UiThread.Run(async () =>
    {
        var w = await Window(March(inactive), Opening(last));
        try
        {
            var vm = w.Roster;
            await Create(vm, Opening(last), "2027-03");
            var cell = Assert.Single(vm.Draft!.Cells);
            Assert.Equal(I(last), cell.WorkerId);
            Assert.True(await vm.EditAsync(cell, cell with { WorkerId = I("A") }));
            string? message = null;
            vm.Confirm = text => { message = text; return true; };
            Assert.True(await vm.GenerateAsync(true, Opening(last)), vm.Message);
            var label = expected is null ? "없음" : "가상" + expected;
            Assert.Contains("정규 순번", message);
            Assert.Contains($" → {label}", message);
            var id = expected is null ? null : I(expected);
            Assert.Equal(id, vm.Draft!.EndPositions.QueueNext.GetValueOrDefault(Week));
            Assert.True(await vm.ConfirmAsync(), vm.Message);
            Assert.Equal(id, vm.Confirmed!.EndPositions.QueueNext.GetValueOrDefault(Week));
            Assert.True(await vm.OpenMonthAsync("2027-04"), vm.Message);
            Assert.Equal(id, vm.Positions!.QueueNext.GetValueOrDefault(Week));
            w.Navigate("Roster");
            await w.LastNavigation;
            var page = Assert.IsType<SimpleRosterPage>(((ContentControl)w.FindName("PageHost")).Content);
            await page.Ready;
            var card = UiThread.Find<TextBlock>(w, "NextTurn_" + Week).Text;
            Assert.Contains(expected is null ? "근무할 사람 없음" : label + "부터", card);
            Assert.True(await vm.GenerateAsync(), vm.Message);
            if (expected is null)
            {
                Assert.NotEmpty(vm.Draft!.Cells);
                Assert.All(vm.Draft.Cells, c => Assert.Equal(CellState.Unfilled, c.State));
            }
            else Assert.Equal(id, vm.Draft!.Cells.First().WorkerId);
        }
        finally { w.Close(); }
    });

    [Theory]
    [InlineData("retired")]
    [InlineData("future")]
    [InlineData("archived")]
    public void OldCursorIsCheckedAgainstCurrentEmployment(string reason)
    {
        var original = March("");
        var draft = Assert.IsType<DraftRoster>(Generator.Generate(new("2027-03", original, Opening("B"))).Draft);
        Assert.Equal(I("C"), draft.EndPositions.QueueNext[Week]);
        var saved = new ConfirmedRoster(draft.YearMonth, draft.Cells, draft.Snapshot, draft.EndPositions,
            draft.Baselines, draft.TurnEvents, [], draft.Output);
        var updated = original with
        {
            Workers = original.Workers.Select(w => w.Id != I("C") ? w : reason switch
            {
                "retired" => w with { EmploymentEnd = new(2027, 3, 31) },
                "future" => w with { EmploymentStart = new(2027, 5, 1) },
                _ => w with { Archived = true }
            }).ToArray()
        };
        var recovered = QueueStateRecovery.Recover("2027-04", updated, [saved]);
        Assert.Equal(I("D"), recovered.Suggested.QueueNext[Week]);
        Assert.Empty(recovered.QueueTurnDifferences);
        // Archiving in the editor also removes the worker from the current queue.
        // The historical ledger still contains the old ID.
        if (reason == "archived")
            updated = updated with { Tracks = [updated.Tracks[0] with
                { QueueWorkerIds = updated.Tracks[0].QueueWorkerIds.Where(id => id != I("C")).ToArray() }] };
        var april = Assert.IsType<DraftRoster>(Generator.Generate(new("2027-04", updated, History: [saved])).Draft);
        Assert.Equal(I("D"), april.Cells.First().WorkerId);
        Assert.DoesNotContain(april.Cells, c => c.WorkerId == I("C"));
    }

    [Fact]
    public Task LegacyDraftDoesNotExposeAnExpiredCursorOnEitherSide() => UiThread.Run(async () =>
    {
        var s = March("CD");
        var w = await Window(s, Opening("B"));
        try
        {
            await Create(w.Roster, Opening("B"), "2027-03");
            var draft = w.Roster.Draft!;
            var legacy = draft with { EndPositions = draft.EndPositions with { QueueNext = Opening("C").QueueNext } };
            await new JsonStore(w.Session.Root).SaveAsync("drafts/2027-03.json", legacy);
            Assert.True(await w.Roster.OpenMonthAsync("2027-03"));
            string? preview = null;
            w.Roster.Confirm = text => { preview = text; return false; };
            Assert.False(await w.Roster.GenerateAsync(true, Opening("A")));
            Assert.Contains("가상E → 가상B", preview);
            Assert.DoesNotContain("가상C", preview);
        }
        finally { w.Close(); }
    });

    [Fact]
    public Task RemovedCursorUsesOldOrderBeforeWrappingInPreview() => UiThread.Run(async () =>
    {
        var w = await Window(March(""), Opening("B"));
        try
        {
            await Create(w.Roster, Opening("B"), "2027-03");
            Assert.True(w.Session.ArchiveWorker(I("C")));
            Assert.True(await w.Session.SaveAsync());
            string? preview = null;
            w.Roster.Confirm = text => { preview = text; return false; };
            Assert.False(await w.Roster.GenerateAsync(true, Opening("A")));
            Assert.Contains("가상D → 가상B", preview);
        }
        finally { w.Close(); }
    });

}
