using System.Diagnostics;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DutySetter.App.Controls;
using DutySetter.App.ViewModels;
using DutySetter.App.Views;
using DutySetter.Domain.Calendar;
using DutySetter.Storage;
using Xunit.Abstractions;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;
public class EditConfirmTests
{
    [Fact] public Task T27_T36_OverwriteCancelAndApprovalAreExplicit() => UiThread.Run(async () => {
        var session = await Session(); var vm = new RosterViewModel(session); await Create(vm, OwnPositions);
        var cell = vm.Draft!.Cells.Single(c => c.Date == D(31)); Assert.True(await vm.EditAsync(cell, cell with { WorkerId = I("E") }));
        var prior = await File.ReadAllBytesAsync(Path.Combine(session.Root, "drafts", "2026-12.json")); string prompt = ""; vm.Confirm = m => { prompt = m; return false; };
        Assert.False(await vm.GenerateAsync()); Assert.Contains("수동 수정 칸을 포함한 모든 칸", prompt); Assert.Equal(prior, await File.ReadAllBytesAsync(Path.Combine(session.Root, "drafts", "2026-12.json")));
        vm.Confirm = _ => true; Assert.True(await vm.ConfirmAsync()); var confirmedBytes = await File.ReadAllBytesAsync(Path.Combine(session.Root, "confirmed", "2026-12.json"));
        vm.Confirm = m => { prompt = m; return false; }; Assert.False(await vm.GenerateAsync()); Assert.Contains("확정본을 해제", prompt); Assert.Equal(confirmedBytes, await File.ReadAllBytesAsync(Path.Combine(session.Root, "confirmed", "2026-12.json")));
        vm.Confirm = _ => true; Assert.True(await vm.GenerateAsync()); Assert.Null(vm.Confirmed); Assert.DoesNotContain(vm.Draft!.Cells, c => c.Origin == CellOrigin.Manual);
        Assert.False(File.Exists(Path.Combine(session.Root, "confirmed", "2026-12.json")));
    });
    [Fact] public Task T30_SnapshotTimesAndLongRestHistoryThroughEmptyMonth() => UiThread.Run(async () => {
        var root = UiThread.Root(); var store = new JsonStore(root);
        var s = Basic(1) with { Rules = [Rule(RuleKind.MinRestHours, new MinRestParams(660))] };
        await store.SaveAsync("confirmed/2026-12.json", Confirm(s, new RosterView([Cell(31, "A", "night")])));
        var session = new SettingsViewModel(root); Assert.True(session.Change(s, EmptyPositions));
        var vm = new RosterViewModel(session); Assert.True(await vm.OpenMonthAsync("2027-01"));
        var d = new DraftRoster("2027-01", [Cell(1) with { Date = new(2027, 1, 1) }], new(s with { ShiftTypes = s.ShiftTypes.Select(t => t.Name == "night" ? t with { Start = new TimeOnly(20, 0), End = new TimeOnly(4, 0) } : t).ToArray() }, EmptyPositions, [], 42, new([], [])), EmptyPositions, [], [], new(OutputLayout.Calendar, PaperKind.A4, PageOrientation.Landscape, null, new Dictionary<string, string>()));
        await store.SaveAsync("drafts/2027-01.json", d); Assert.True(await vm.OpenMonthAsync("2027-01")); var v = Assert.Single(vm.Evaluation!.Violations); Assert.Equal("MIN_REST_HOURS", v.RuleId); Assert.Contains("간격 0분", v.MessageKo);
        var longRest = s with { Rules = [Rule(RuleKind.ShiftSpecific, new RestAfterShiftParams(I("night"), 40), id: I("rest40"))] };
        await store.DeleteAsync("confirmed/2026-12.json"); await store.SaveAsync("confirmed/2026-11.json", Confirm(longRest, new RosterView([Cell(30, "A", "night") with { Date = new(2026, 11, 30) }]), "2026-11"));
        await store.SaveAsync("confirmed/2026-12.json", Confirm(longRest, new RosterView([])));
        await store.SaveAsync("drafts/2027-01.json", d with { Snapshot = d.Snapshot with { Settings = longRest } }); Assert.True(await vm.OpenMonthAsync("2027-01")); Assert.Single(vm.Evaluation!.Violations); Assert.Equal(I("rest40"), vm.Evaluation.Violations[0].RuleId);
        await store.DeleteAsync("confirmed/2026-11.json"); Assert.True(await vm.OpenMonthAsync("2027-01")); Assert.Contains(vm.Evaluation!.Notes, n => n.Code == "HISTORY_GAP");
    });
    [Fact] public Task T31_FailedManualSavePreservesPriorDraftAndCanRetry() => UiThread.Run(async () => {
        var session = await Session(); var vm = new RosterViewModel(session); await Create(vm, OwnPositions); var before = vm.Draft;
        var path = Path.Combine(session.Root, "drafts", "2026-12.json"); var bytes = await File.ReadAllBytesAsync(path);
        using (var locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            Assert.False(await vm.EditAsync(vm.Draft!.Cells[0], vm.Draft.Cells[0] with { WorkerId = I("B") }));
        Assert.Same(before, vm.Draft); Assert.Equal(bytes, await File.ReadAllBytesAsync(path)); Assert.True(await vm.EditAsync(vm.Draft!.Cells[0], vm.Draft.Cells[0] with { WorkerId = I("B") }));
    });
    [Theory] [InlineData("employment")] [InlineData("membership")] [InlineData("loseTurn")]
    public Task T45_RemovalReasonsAndFirstJanuaryAssignment(string change) => UiThread.Run(async () => {
        var s = SingleQueue() with { Tracks = [SingleQueue().Tracks[0] with { LeaveTurnPolicy = LeaveTurnPolicy.ReturnFirst }], Rules = [Rule(RuleKind.Unavailable, severity: Severity.Required)],
            Workers = SingleQueue().Workers.Select(w => w.Name == "B" ? w with { UnavailableDates = [D(31)] } : w).ToArray(), DateExceptions = Enumerable.Range(1, 30).Select(d => new DateException(D(d), DateExceptionKind.Off, [], [])).ToArray() };
        var p = EmptyPositions with { QueueNext = new Dictionary<string, string> { [I("week")] = I("B") } }; var session = await Session(s, p); var vm = new RosterViewModel(session) { Confirm = _ => true };
        await Create(vm, p); Assert.True(await vm.ConfirmAsync());
        var next = session.Current with { DateExceptions = [] };
        if (change == "employment") next = next with { Workers = next.Workers.Select(w => w.Name == "B" ? w with { EmploymentEnd = new DateOnly(2027, 1, 3) } : w).ToArray() };
        if (change == "membership") next = next with { Tracks = [next.Tracks[0] with { QueueWorkerIds = [I("A"), I("C")] }] };
        if (change == "loseTurn") next = next with { Tracks = [next.Tracks[0] with { LeaveTurnPolicy = LeaveTurnPolicy.LoseTurn }] };
        Assert.True(session.Change(next, SettingsViewModel.CleanPositions(next.Tracks, session.Positions, previousTracks: s.Tracks))); Assert.True(await session.SaveAsync());
        await Create(vm, month: "2027-01"); Assert.Equal(I("A"), vm.Draft!.Cells.Single(c => c.Date == new DateOnly(2027, 1, 4)).WorkerId);
        Assert.DoesNotContain(vm.Draft.EndPositions.QueueDeferred[I("week")], t => t.WorkerId == I("B"));
        Assert.Contains(vm.Draft.TurnEvents, e => e.WorkerId == I("B") && e.Kind == TurnEventKind.Removed && e.ReasonKo!.Contains("보류 제거"));
    });
}
