using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using DutySetter.App.Controls;
using DutySetter.App.ViewModels;
using DutySetter.App.Views;
using DutySetter.App.Simple;
using DutySetter.Engine.Ports;
using DutySetter.Storage;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;
public class QaStep5DefectTests
{
    [Theory] [InlineData(false)] [InlineData(true)]
    public Task T31_RegenerateDeleteFailureOrCancellationPreservesBothFiles(bool cancel) => UiThread.Run(async () => {
        var session = await Session(); var vm = new RosterViewModel(session) { Confirm = _ => true };
        await Create(vm, OwnPositions); var last = vm.Draft!.Cells.Single(c => c.Date == D(31)); Assert.True(await vm.EditAsync(last, last with { WorkerId = I("E") })); Assert.True(await vm.ConfirmAsync());
        var draftPath = Path.Combine(session.Root, "drafts/2026-12.json"); var confirmedPath = Path.Combine(session.Root, "confirmed/2026-12.json");
        var draft = await File.ReadAllBytesAsync(draftPath); var confirmed = await File.ReadAllBytesAsync(confirmedPath);
        using (var locked = new FileStream(confirmedPath + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            var work = vm.GenerateAsync(true);
            if (cancel) { await Task.Delay(120); Assert.True(vm.Generating); vm.Cancel(); }
            Assert.False(await work);
        }
        Assert.Equal(draft, await File.ReadAllBytesAsync(draftPath)); Assert.Equal(confirmed, await File.ReadAllBytesAsync(confirmedPath));
        Assert.NotNull(vm.Confirmed);
        if (cancel) Assert.Equal(GenerationStatus.CANCELLED, vm.Status);
    });
    [Fact] public Task T31_CancelDuringFollowingSaveRestoresCurrentAndFollowingFiles() => UiThread.Run(async () => {
        var session = await Session(Own() with { Carry = CarryMode.Equalize }); var vm = new RosterViewModel(session) { Confirm = _ => true };
        await Create(vm, OwnPositions); Assert.True(await vm.ConfirmAsync()); await Create(vm, month: "2027-01"); Assert.True(await vm.ConfirmAsync()); Assert.True(await vm.OpenMonthAsync("2026-12")); Assert.True(vm.AcceptPositions(OwnPositions));
        string[] names = ["drafts/2026-12.json", "confirmed/2026-12.json", "confirmed/2027-01.json"];
        var bytes = new Dictionary<string, byte[]>(); foreach (var name in names) bytes[name] = await File.ReadAllBytesAsync(Path.Combine(session.Root, name));
        using (var locked = new FileStream(Path.Combine(session.Root, "confirmed/2027-01.json.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            var changed = OwnPositions with { QueueNext = new Dictionary<string, string> { [I("week")] = I("B"), [I("sat")] = I("D") } };
            var work = vm.GenerateAsync(true, changed);
            await Task.Delay(120); vm.Cancel(); Assert.False(await work);
        }
        Assert.Equal(GenerationStatus.CANCELLED, vm.Status);
        foreach (var name in names) Assert.Equal(bytes[name], await File.ReadAllBytesAsync(Path.Combine(session.Root, name)));
    });
    [Theory] [InlineData(false)] [InlineData(true)]
    public Task T27_DeletedLastAssignmentAndDeferredFulfillmentRequireConfirmation(bool fulfilled) => UiThread.Run(async () => {
        var s = fulfilled ? SingleQueue() with { Tracks = [SingleQueue().Tracks[0] with { LeaveTurnPolicy = LeaveTurnPolicy.ReturnFirst }],
            Workers = SingleQueue().Workers.Select(w => w.Name == "B" ? w with { UnavailableDates = [D(2)] } : w).ToArray(), Rules = [Rule(RuleKind.Unavailable, severity: Severity.Required)] } : Own();
        var session = await Session(s, fulfilled ? EmptyPositions with { QueueNext = new Dictionary<string, string> { [I("week")] = I("A") } } : OwnPositions);
        var vm = new RosterViewModel(session) { Confirm = _ => true }; await Create(vm);
        var deleted = fulfilled ? vm.Draft!.Cells.Single(c => c.Date == D(3)) : vm.Draft!.Cells.Single(c => c.Date == D(31));
        if (fulfilled) { Assert.Equal(I("B"), deleted.WorkerId); Assert.True(deleted.FulfillsDeferredTurn); }
        Assert.True(await vm.EditAsync(deleted, null)); Assert.True(await vm.ConfirmAsync()); Assert.True(await vm.OpenMonthAsync("2027-01"));
        Assert.False(vm.PositionsConfirmed); Assert.Contains(vm.Recovery!.Issues, i => i.MessageKo.Contains("확인"));
        if (!fulfilled) Assert.Equal(I("B"), vm.Positions!.QueueNext[I("week")]); // Last actual Dec30 A => next B, not saved C.
        Assert.False(await vm.GenerateAsync());
    });
    [Theory] [InlineData(false)] [InlineData(true)]
    public Task T28_FailedFollowingRecalculationPersistsAndRecoversAfterRestart(bool retryButton) => UiThread.Run(async () => {
        var session = await Session(Own() with { Carry = CarryMode.Equalize }); var vm = new RosterViewModel(session) { Confirm = _ => true };
        await Create(vm, OwnPositions); Assert.True(await vm.ConfirmAsync()); await Create(vm, month: "2027-01"); Assert.True(await vm.ConfirmAsync());
        var cells = JsonSerializer.Serialize(vm.Confirmed!.Cells); var retained = JsonSerializer.Serialize(vm.RetainedViolations);
        Assert.True(await vm.OpenMonthAsync("2026-12")); Assert.True(await vm.UnconfirmAsync()); var first = vm.Draft!.Cells.Single(c => c.Date == D(1)); Assert.True(await vm.EditAsync(first, first with { WorkerId = I("B") }));
        RosterViewModel? blockedRestart = null;
        using (var locked = new FileStream(Path.Combine(session.Root, "confirmed/2027-01.json.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.False(await vm.ConfirmAsync()); Assert.NotNull(vm.Confirmed); Assert.Contains("재계산 필요", vm.Message);
            Assert.True(vm.RecalculationRequired);
            if (retryButton) { blockedRestart = new(session); Assert.False(await blockedRestart.OpenMonthAsync("2027-01")); Assert.Null(blockedRestart.Evaluation); }
        }
        var restarted = blockedRestart ?? new RosterViewModel(session);
        if (retryButton) { Assert.True(await restarted.RetryRecalculationAsync()); Assert.False(restarted.RecalculationRequired); }
        else Assert.True(await restarted.OpenMonthAsync("2027-01"), restarted.Message);
        var ledger = restarted.Confirmed!.Snapshot.OpeningBaselines.Single(l => l.MemberWorkerIds.Contains(I("A")));
        Assert.Equal(5, ledger.Baselines.Single(b => b.WorkerId == I("A")).TotalShifts); Assert.Equal(7, ledger.Baselines.Single(b => b.WorkerId == I("B")).TotalShifts);
        Assert.Equal(cells, JsonSerializer.Serialize(restarted.Confirmed.Cells)); Assert.Equal(retained, JsonSerializer.Serialize(restarted.RetainedViolations));
    });
    [Fact] public Task T21_DifferentResultButtonUsesTypedMonthAndItsSavedSeed() => UiThread.Run(async () => {
        var session = await Session(F6().Settings, EmptyPositions); var vm = new RosterViewModel(session) { Confirm = _ => true };
        await Create(vm, EmptyPositions); await Create(vm, EmptyPositions, "2027-01");
        var store = new JsonStore(session.Root); var january = vm.Draft! with { Snapshot = vm.Draft!.Snapshot with { Seed = 100 } }; await store.SaveAsync("drafts/2027-01.json", january);
        Assert.True(await vm.OpenMonthAsync("2026-12")); var december = await File.ReadAllBytesAsync(Path.Combine(session.Root, "drafts/2026-12.json"));
        vm.SelectInitialPositions=p=>Task.FromResult<StartPositions?>(p); var page = new SimpleRosterPage(vm, session); await page.Ready; UiThread.Click(page, "NextMonth"); await page.LastOperation;
        UiThread.Click(page, "GenerateRoster"); await page.LastOperation; Assert.Equal("2027-01", vm.YearMonth); Assert.Equal(101, vm.Draft!.Snapshot.Seed);
        Assert.Equal(december, await File.ReadAllBytesAsync(Path.Combine(session.Root, "drafts/2026-12.json")));
    });
    // T49 QA input: A/C permitted by separate A/B + B/C; period includes Dec2 and Dec3 only.
    [Theory] [InlineData(RelationKind.Together, 1, 0)] [InlineData(RelationKind.Together, 2, 1)] [InlineData(RelationKind.Together, 3, 1)] [InlineData(RelationKind.Together, 4, 0)]
    [InlineData(RelationKind.Separate, 1, 0)] [InlineData(RelationKind.Separate, 2, 1)] [InlineData(RelationKind.Separate, 3, 1)] [InlineData(RelationKind.Separate, 4, 0)]
    public Task T49_RelationKindsAndPeriodBoundariesThroughManualUi(RelationKind kind, int day, int count) => UiThread.Run(async () => {
        var s = SingleQueue() with { Tracks = [SingleQueue().Tracks[0] with { PeoplePerDay = kind == RelationKind.Together ? 3 : 2, QueueWorkerIds = kind == RelationKind.Together ? [I("A"), I("B"), I("C")] : [I("A"), I("C")] }],
            Rules = [Rule(RuleKind.WorkRelation, new WorkRelationParams(kind, I("A"), I("B"), D(2), D(3)), id: I("AB")), Rule(RuleKind.WorkRelation, new WorkRelationParams(kind, I("B"), I("C"), D(2), D(3)), id: I("BC"))] };
        // This is the legacy same-day/split contract. Preserve its matrix answers while the simple UI now uses shared seats.
        var w = new MainWindow(UiThread.Root(),false){ConfirmUnsavedChanges=_=>true};w.Session.SaveTransform=static value=>value;w.Roster.GenerateOperation=DutySetter.Engine.Generator.Generate;Assert.True(w.Session.Change(s,EmptyPositions with {QueueNext=new Dictionary<string,string>{{I("week"),I("A")}}}));Assert.True(await w.Session.SaveAsync());try {
            await Create(w.Roster); w.Navigate("Roster"); Assert.Empty(w.Roster.Evaluation!.Violations);
            var original = kind == RelationKind.Together ? "C" : "A";
            UiThread.Click(w, $"2026-12-{day:00}_{I(original)}_{I("weekday")}");
            if (kind == RelationKind.Together) UiThread.Click(w, "RemoveCell");
            else { UiThread.Find<ComboBox>(w, "EditWorker").SelectedValue = I("B"); UiThread.Click(w, "ApplyCell"); }
            await ((SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content).LastOperation; var violations = w.Roster.Evaluation!.Violations; Assert.Equal(count, violations.Count);
            if (count == 1) { var v = Assert.Single(violations); Assert.Equal(I("BC"), v.RuleId); Assert.Equal(new[] { D(day) }, v.Dates); Assert.Equal(new[] { I("B"), I("C") }.Order(), v.WorkerIds.Order());
                if (kind == RelationKind.Separate) Assert.Equal(new[] { I("B"), I("C") }.Order(), v.Cells.Select(c => c.WorkerId!).Order());
                Assert.NotNull(UiThread.Find<Button>(w, $"Violation_{I("BC")}_2026-12-{day:00}")); }
            UiThread.Click(w, "ConfirmRoster"); await ((SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content).LastOperation; var reload = new RosterViewModel(w.Session); Assert.True(await reload.OpenMonthAsync("2026-12")); Assert.Equal(count, reload.RetainedViolations.Count);
        } finally { w.Close(); }
    });
    [Fact] public Task T28_UnconfirmFailedFollowingSaveCanRetryWithoutChangingFollowingCells() => UiThread.Run(async () => {
        var session = await Session(Own() with { Carry = CarryMode.Equalize }); var vm = new RosterViewModel(session) { Confirm = _ => true };
        await Create(vm, OwnPositions); Assert.True(await vm.ConfirmAsync()); await Create(vm, month: "2027-01"); Assert.True(await vm.ConfirmAsync());
        var cells = JsonSerializer.Serialize(vm.Confirmed!.Cells); var retained = JsonSerializer.Serialize(vm.RetainedViolations); Assert.True(await vm.OpenMonthAsync("2026-12"));
        using (var locked = new FileStream(Path.Combine(session.Root, "confirmed/2027-01.json.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        { Assert.False(await vm.UnconfirmAsync()); Assert.Null(vm.Confirmed); Assert.True(vm.RecalculationRequired); Assert.Contains("재계산 필요", vm.Message); }
        Assert.True(await vm.RetryRecalculationAsync()); Assert.True(await vm.OpenMonthAsync("2027-01"));
        Assert.Empty(vm.Confirmed!.Snapshot.OpeningBaselines); Assert.Equal(cells, JsonSerializer.Serialize(vm.Confirmed.Cells)); Assert.Equal(retained, JsonSerializer.Serialize(vm.RetainedViolations));
    });
}
