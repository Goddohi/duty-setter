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
public class EditConfirmTests(ITestOutputHelper output)
{
    [Theory] [InlineData("Calendar")] [InlineData("PersonDay")]
    public Task AC11_T27_ManualCellUiPersistsInBothLayouts(string layout) => UiThread.Run(async () => {
        var w = await Window(); try {
            await Create(w.Roster, OwnPositions); w.Navigate("Roster");
            UiThread.Find<ComboBox>(w, "RosterLayout").SelectedValue = layout;
            var control = UiThread.Find<RosterGridBase>(w, layout == "Calendar" ? "CalendarGrid" : "PersonDayGrid");
            Assert.Equal(AutomationControlType.Table, UIElementAutomationPeer.CreatePeerForElement(control)!.GetAutomationControlType());
            var key = $"2026-12-31_{I("B")}_{I("weekday")}";
            Assert.Equal(key, UIElementAutomationPeer.CreatePeerForElement(UiThread.Find<Button>(w, key))!.GetAutomationId());
            UiThread.Click(w, key); UiThread.Find<ComboBox>(w, "EditWorker").SelectedValue = I("E"); UiThread.Click(w, "ApplyCell"); await Wait(w.Roster);
            Assert.Contains(w.Roster.Draft!.Cells, c => c.Date == D(31) && c.WorkerId == I("E") && c.Origin == CellOrigin.Manual);
            UiThread.Click(w, $"2026-12-01_{I("A")}_{I("weekday")}"); UiThread.Find<ComboBox>(w, "EditShift").SelectedValue = I("saturday"); UiThread.Click(w, "ApplyCell"); await Wait(w.Roster);
            var reload = new RosterViewModel(w.Session); Assert.True(await reload.OpenMonthAsync("2026-12")); Assert.Contains(reload.Draft!.Cells, c => c.Date == D(31) && c.WorkerId == I("E") && c.Origin == CellOrigin.Manual);
            Assert.Contains(reload.Draft.Cells, c => c.Date == D(1) && c.WorkerId == I("A") && c.ShiftTypeId == I("saturday") && c.Origin == CellOrigin.Manual);
            Assert.True(await w.Roster.ConfirmAsync()); Assert.True(await w.Roster.OpenMonthAsync("2027-01"));
            Assert.False(w.Roster.PositionsConfirmed); Assert.Equal(I("A"), w.Roster.Positions!.QueueNext[I("week")]);
            Assert.False(await w.Roster.GenerateAsync()); Assert.True(w.Roster.AcceptPositions(w.Roster.Positions)); Assert.True(await w.Roster.GenerateAsync());
            Assert.Contains(w.Roster.Draft!.Cells, c => c.Date == new DateOnly(2027, 1, 4) && c.WorkerId == I("A"));
        } finally { w.Close(); }
    });
    [Fact] public Task AC12_T49_WarningsShowActualCellsBothPeopleAndResolve() => UiThread.Run(async () => {
        var s = SingleQueue() with { Tracks = [SingleQueue().Tracks[0] with { PeoplePerDay = 3 }], Rules = [Rule(RuleKind.WorkRelation, new WorkRelationParams(RelationKind.Together, I("A"), I("B"), D(2), D(3)), id: I("AB")), Rule(RuleKind.WorkRelation, new WorkRelationParams(RelationKind.Together, I("B"), I("C"), D(2), D(3)), id: I("BC"))] };
        var w = await Window(s, EmptyPositions with { QueueNext = new Dictionary<string, string> { [I("week")] = I("A") } }); try {
            await Create(w.Roster); w.Navigate("Roster");
            var watch = Stopwatch.StartNew(); UiThread.Click(w, $"2026-12-02_{I("C")}_{I("weekday")}"); UiThread.Click(w, "RemoveCell"); await Wait(w.Roster); watch.Stop();
            var violation = Assert.Single(w.Roster.Evaluation!.Violations); Assert.Equal(I("BC"), violation.RuleId); Assert.Equal(new[] { D(2) }, violation.Dates); Assert.Equal(new[] { I("B"), I("C") }.Order(), violation.WorkerIds.Order());
            Assert.Equal(new CellRef(D(2), I("B"), I("weekday"), null), Assert.Single(violation.Cells)); // C has no actual assigned cell; both people are in WorkerIds.
            Assert.NotNull(UiThread.Find<Button>(w, "Violation_" + I("BC") + "_2026-12-02"));
            UiThread.Click(w, "2026-12-02_날짜"); UiThread.Find<ComboBox>(w, "EditWorker").SelectedValue = I("C"); UiThread.Find<ComboBox>(w, "EditTrack").SelectedValue = I("week"); UiThread.Click(w, "ApplyCell"); await Wait(w.Roster); Assert.Empty(w.Roster.Evaluation!.Violations);
            output.WriteLine($"T49 manual edit UI and warning={watch.Elapsed.TotalMilliseconds:F3}ms");
        } finally { w.Close(); }
    });
    [Fact] public Task T17_T20_T35_ManualOverlapDailyLimitEmploymentAndDuplicateGuard() => UiThread.Run(async () => {
        var s = SingleQueue() with { ShiftTypes = [Shift("weekday", 8, "09:00", "17:00"), Shift("saturday", 8, "09:00", "17:00")], Workers = SingleQueue().Workers.Select(w => w.Name == "B" ? w with { EmploymentEnd = D(1) } : w).ToArray() };
        var session = await Session(s, EmptyPositions with { QueueNext = new Dictionary<string, string> { [I("week")] = I("A") } }); var vm = new RosterViewModel(session) { Confirm = _ => true }; await Create(vm);
        var original = vm.Draft!.Cells.Single(c => c.Date == D(1)); Assert.False(await vm.EditAsync(null, original)); Assert.Contains("중복", vm.Message);
        Assert.True(await vm.EditAsync(null, new(D(1), I("A"), I("saturday"), null, CellState.Shift, CellOrigin.Manual)));
        Assert.Contains(vm.Evaluation!.Violations, v => v.RuleId == "TIME_OVERLAP"); Assert.Contains(vm.Evaluation.Violations, v => v.RuleId == "MAX_SHIFTS_PER_DAY");
        Assert.True(await vm.EditAsync(null, new(D(2), I("B"), I("saturday"), null, CellState.Shift, CellOrigin.Manual))); Assert.Contains(vm.Evaluation!.Violations, v => v.RuleId == "EMPLOYMENT_PERIOD");
        Assert.True(await vm.ConfirmAsync()); Assert.NotEmpty(vm.Confirmed!.RetainedViolations);
        var page = new RosterPage(vm, _ => { }); Assert.Throws<KeyNotFoundException>(() => UiThread.Find<Button>(page, "PartialRegenerate")); Assert.Throws<KeyNotFoundException>(() => UiThread.Find<Button>(page, "KeepFixed"));
    });
    [Fact] public Task AC13_T28_ThreeWarningsOneConfirmationAndRestartPreservesSnapshot() => UiThread.Run(async () => {
        var s = Own() with { Workers = Own().Workers.Select(w => w.Name == "A" ? w with { UnavailableDates = [D(1), D(8), D(15)] } : w).ToArray(), Rules = [Rule(RuleKind.Unavailable)] };
        var w = await Window(s); try {
            await Create(w.Roster, OwnPositions); Assert.Equal(3, w.Roster.Evaluation!.Violations.Count);
            int prompts = 0; w.ConfirmUnsavedChanges = _ => { prompts++; return true; }; w.Navigate("Roster"); UiThread.Click(w, "ConfirmRoster"); await Wait(w.Roster);
            Assert.Equal(1, prompts); Assert.Equal(3, w.Roster.Confirmed!.RetainedViolations.Count);
            var before = JsonSerializer.Serialize(w.Roster.Confirmed, JsonStore.Options);
            Assert.True(w.Session.Change(w.Session.Current with { Workers = w.Session.Current.Workers.Select(x => x with { Name = "변경" + x.Name }).ToArray(), ShiftTypes = w.Session.Current.ShiftTypes.Select(t => t with { Color = "#FF0000", Start = new TimeOnly(20, 0), End = new TimeOnly(4, 0) }).ToArray(), Rules = [] })); Assert.True(await w.Session.SaveAsync());
            var reload = new RosterViewModel(w.Session); Assert.True(await reload.OpenMonthAsync("2026-12")); Assert.Equal(before, JsonSerializer.Serialize(reload.Confirmed, JsonStore.Options));
            Assert.Equal(3, reload.RetainedViolations.Count); Assert.Equal("A", reload.Draft!.Snapshot.Settings.Workers[0].Name);
        } finally { w.Close(); }
    });
    [Fact] public Task T29_CurrentSettingsApplyKeepsCellsAndRequiresExplicitAction() => UiThread.Run(async () => {
        var session = await Session(); var vm = new RosterViewModel(session) { Confirm = _ => true }; await Create(vm, OwnPositions); var cells = JsonSerializer.Serialize(vm.Draft!.Cells);
        Assert.True(session.Change(session.Current with { Workers = session.Current.Workers.Select(w => w.Name == "A" ? w with { UnavailableDates = [D(1)], Name = "새 이름" } : w).ToArray(), Rules = [Rule(RuleKind.Unavailable)] })); Assert.True(await session.SaveAsync());
        Assert.Equal("A", vm.Draft.Snapshot.Settings.Workers[0].Name); Assert.Empty(vm.Evaluation!.Violations);
        var page = new RosterPage(vm, _ => { }); UiThread.Click(page, "ApplyCurrentSettings"); await Wait(vm);
        Assert.Equal(cells, JsonSerializer.Serialize(vm.Draft!.Cells)); Assert.Equal("새 이름", vm.Draft.Snapshot.Settings.Workers[0].Name); Assert.Single(vm.Evaluation!.Violations);
    });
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
    [Fact] public Task T28_T52_ReconfirmRebasesFollowingLedgerWithoutChangingCellsOrRetainedWarnings() => UiThread.Run(async () => {
        var session = await Session(Own() with { Carry = CarryMode.Equalize }); var vm = new RosterViewModel(session) { Confirm = _ => true };
        await Create(vm, OwnPositions); Assert.True(await vm.ConfirmAsync()); await Create(vm, month: "2027-01"); Assert.True(await vm.ConfirmAsync());
        var januaryCells = JsonSerializer.Serialize(vm.Confirmed!.Cells); var januaryRetained = JsonSerializer.Serialize(vm.RetainedViolations); var oldLedger = JsonSerializer.Serialize(vm.Confirmed.Baselines);
        Assert.True(await vm.OpenMonthAsync("2026-12")); string prompt = ""; vm.Confirm = m => { prompt = m; return false; }; Assert.False(await vm.UnconfirmAsync()); Assert.NotNull(vm.Confirmed);
        vm.Confirm = m => { prompt = m; return true; }; Assert.True(await vm.UnconfirmAsync()); Assert.Contains("2027-01", prompt);
        var first = vm.Draft!.Cells.Single(c => c.Date == D(1)); Assert.True(await vm.EditAsync(first, first with { WorkerId = I("B") })); Assert.True(await vm.ConfirmAsync());
        Assert.True(await vm.OpenMonthAsync("2027-01")); Assert.Equal(januaryCells, JsonSerializer.Serialize(vm.Confirmed!.Cells)); Assert.Equal(januaryRetained, JsonSerializer.Serialize(vm.RetainedViolations)); Assert.NotEqual(oldLedger, JsonSerializer.Serialize(vm.Confirmed.Baselines));
        var ledger = vm.Confirmed.Baselines.Single(l => l.MemberWorkerIds.Contains(I("A"))); Assert.Equal(10, ledger.Baselines.Single(b => b.WorkerId == I("A")).TotalShifts); Assert.Equal(12, ledger.Baselines.Single(b => b.WorkerId == I("B")).TotalShifts);
        Assert.NotNull(UiThread.Find<ViolationPanel>(new RosterPage(vm, _ => { }), "RetainedViolations"));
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
    [Fact] public Task T44_T45_DeferredStateSurvivesConfirmationRestartAndForm() => UiThread.Run(async () => {
        var s = SingleQueue() with { Tracks = [SingleQueue().Tracks[0] with { LeaveTurnPolicy = LeaveTurnPolicy.ReturnFirst }], Rules = [Rule(RuleKind.Unavailable, severity: Severity.Required)],
            Workers = SingleQueue().Workers.Select(w => w.Name == "B" ? w with { UnavailableDates = [D(31)] } : w).ToArray(), DateExceptions = Enumerable.Range(1, 30).Select(d => new DateException(D(d), DateExceptionKind.Off, [], [])).ToArray() };
        var p = EmptyPositions with { QueueNext = new Dictionary<string, string> { [I("week")] = I("B") } }; var session = await Session(s, p); var vm = new RosterViewModel(session) { Confirm = _ => true };
        await Create(vm, p); Assert.True(await vm.ConfirmAsync()); Assert.Equal(I("A"), vm.Confirmed!.EndPositions.QueueNext[I("week")]); Assert.Equal(I("B"), Assert.Single(vm.Confirmed.EndPositions.QueueDeferred[I("week")]).WorkerId);
        Assert.True(session.Change(session.Current with { DateExceptions = [] })); Assert.True(await session.SaveAsync()); vm = new(session); Assert.True(await vm.OpenMonthAsync("2027-01"));
        // T44: missing saved deferred state must replay the original input AND request confirmation.
        var store = new JsonStore(session.Root); var december = (await store.LoadAsync<ConfirmedRoster>("confirmed/2026-12.json")).Value!;
        await store.SaveAsync("confirmed/2026-12.json", december with { EndPositions = december.EndPositions with { QueueDeferred = new Dictionary<string, IReadOnlyList<DeferredTurn>>() } });
        Assert.True(await vm.OpenMonthAsync("2027-01")); Assert.False(vm.PositionsConfirmed); Assert.Equal(I("B"), Assert.Single(vm.Positions!.QueueDeferred[I("week")]).WorkerId);
        Assert.False(await vm.GenerateAsync());
        var form = new StartPositionForm(vm, session.Current); Assert.Equal(I("A"), UiThread.Find<ComboBox>(form, "QueueNext_" + I("week")).SelectedValue); Assert.True(UiThread.Find<CheckBox>(form, "Deferred_" + I("week") + "_" + I("B")).IsChecked);
        UiThread.Click(form, "ConfirmPositions"); Assert.True(await vm.GenerateAsync()); Assert.Contains(vm.Draft!.Cells, c => c.Date == new DateOnly(2027, 1, 4) && c.WorkerId == I("B") && c.FulfillsDeferredTurn);
        Assert.Equal(I("A"), vm.Draft.Cells.Single(c => c.Date == new DateOnly(2027, 1, 5)).WorkerId);
    });

    [Fact] public Task AC12_F30ManualWarningsAppearWithin200msAndUndo() => UiThread.Run(async () => {
        var s = Large(); var w = await Window(s, EmptyPositions); try {
            await Create(w.Roster, EmptyPositions); w.Navigate("Roster"); w.Show(); await w.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
            // QA AC12: use a known assigned cell, then change the input rule/leave fact explicitly.
            var cells = w.Roster.Draft!.Cells.Where(c => c.State == CellState.Shift).ToArray();
            var pair = cells.Where(c => c.Date.Day > 1).SelectMany(c => cells.Where(p => p.Date == c.Date.AddDays(-1) && !cells.Any(x => x.Date == c.Date && x.WorkerId == p.WorkerId)).Select(p => (Before: c, Target: p.WorkerId!))).First();
            var first = pair.Before; var target = pair.Target;
            var changed = w.Session.Current with { Workers = w.Session.Current.Workers.Select(worker => worker.Id == target ? worker with { UnavailableDates = worker.UnavailableDates.Append(first.Date).Distinct().ToArray() } : worker).ToArray(),
                Rules = w.Session.Current.Rules.Where(r => r.Kind != RuleKind.MaxConsecutiveWork).Append(Rule(RuleKind.MaxConsecutiveWork, new MaxConsecutiveParams(1))).ToArray() };
            Assert.True(w.Session.Change(changed)); Assert.True(await w.Session.SaveAsync()); Assert.True(await w.Roster.ApplyCurrentSettingsAsync());
            Assert.DoesNotContain(w.Roster.Evaluation!.Violations, v => v.RuleId == "UNAVAILABLE" && v.Dates.Contains(first.Date) && v.WorkerIds.Contains(target));
            UiThread.Click(w, RosterGridBase.CellId(first));
            UiThread.Find<ComboBox>(w, "EditWorker").SelectedValue = target;
            var clock = Stopwatch.StartNew(); UiThread.Click(w, "ApplyCell");
            while (!w.Roster.Evaluation!.Violations.Any(v => v.RuleId == "UNAVAILABLE" && v.Dates.Contains(first.Date) && v.WorkerIds.Contains(target)) && clock.ElapsedMilliseconds < 1000) await Task.Delay(1);
            await w.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render); clock.Stop();
            Assert.Contains(w.Roster.Evaluation!.Violations, v => v.RuleId == "UNAVAILABLE" && v.Dates.Contains(first.Date) && v.WorkerIds.Contains(target)); Assert.Contains(w.Roster.Evaluation.Violations, v => v.RuleId == "MAX_CONSECUTIVE_WORK" && v.Dates.Contains(first.Date) && v.WorkerIds.Contains(target));
            Assert.NotNull(UiThread.Find<Button>(w, "Violation_UNAVAILABLE_" + first.Date.ToString("yyyy-MM-dd")));
            output.WriteLine($"F-30 manual edit through rendered WPF warning={clock.Elapsed.TotalMilliseconds:F3}ms"); Assert.True(clock.Elapsed.TotalMilliseconds < 200);
            await Wait(w.Roster);
            var manual = w.Roster.Draft!.Cells.Single(c => c.Date == first.Date && c.WorkerId == target && c.ShiftTypeId == first.ShiftTypeId);
            clock.Restart(); UiThread.Click(w, RosterGridBase.CellId(manual)); UiThread.Click(w, "RemoveCell");
            while (!w.Roster.Evaluation!.Violations.Any(v => v.RuleId == "DAILY_STAFFING" && v.Dates.Contains(first.Date)) && clock.ElapsedMilliseconds < 1000) await Task.Delay(1);
            await w.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render); clock.Stop();
            Assert.Contains(w.Roster.Evaluation!.Violations, v => v.RuleId == "DAILY_STAFFING" && v.Dates.Contains(first.Date));
            output.WriteLine($"F-30 staffing shortage rendered WPF warning={clock.Elapsed.TotalMilliseconds:F3}ms"); Assert.True(clock.Elapsed.TotalMilliseconds < 200);
            await Wait(w.Roster);
            Assert.True(await w.Roster.EditAsync(null, first)); Assert.True(w.Session.Change(s)); Assert.True(await w.Session.SaveAsync()); Assert.True(await w.Roster.ApplyCurrentSettingsAsync());
            Assert.DoesNotContain(w.Roster.Evaluation!.Violations, v => v.RuleId == "UNAVAILABLE" && v.Dates.Contains(first.Date) && v.WorkerIds.Contains(target));
        } finally { w.Close(); }
    });
    [Fact] public Task T25_ModeReturnFormUsesLastSequentialPointerRatherThanFairness() => UiThread.Run(async () => {
        var session = await Session(); var vm = new RosterViewModel(session) { Confirm = _ => true }; await Create(vm, OwnPositions); Assert.True(await vm.ConfirmAsync());
        Assert.True(session.SetMode(ScheduleMode.Fairness)); Assert.True(await session.SaveAsync()); await Create(vm, EmptyPositions, "2027-01"); Assert.True(await vm.ConfirmAsync());
        Assert.True(session.SetMode(ScheduleMode.Sequential)); Assert.True(await session.SaveAsync()); Assert.True(await vm.OpenMonthAsync("2027-02"));
        Assert.False(vm.PositionsConfirmed); Assert.Equal(I("C"), vm.Positions!.QueueNext[I("week")]);
        var form = new StartPositionForm(vm, session.Current); Assert.Equal(I("C"), UiThread.Find<ComboBox>(form, "QueueNext_" + I("week")).SelectedValue); Assert.False(await vm.GenerateAsync());
        UiThread.Click(form, "ConfirmPositions"); Assert.True(await vm.GenerateAsync()); Assert.Contains(vm.Draft!.Cells, c => c.Date == new DateOnly(2027, 2, 1) && c.WorkerId == I("C"));
    });
    [Fact] public Task T31_FailedManualSavePreservesPriorDraftAndCanRetry() => UiThread.Run(async () => {
        var session = await Session(); var vm = new RosterViewModel(session); await Create(vm, OwnPositions); var before = vm.Draft;
        var path = Path.Combine(session.Root, "drafts", "2026-12.json"); var bytes = await File.ReadAllBytesAsync(path);
        using (var locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            Assert.False(await vm.EditAsync(vm.Draft!.Cells[0], vm.Draft.Cells[0] with { WorkerId = I("B") }));
        Assert.Same(before, vm.Draft); Assert.Equal(bytes, await File.ReadAllBytesAsync(path)); Assert.True(await vm.EditAsync(vm.Draft!.Cells[0], vm.Draft.Cells[0] with { WorkerId = I("B") }));
    });
    [Fact] public Task CalendarReviewRenderedScreenshotAndBlankPersonCellAutomation() => UiThread.Run(async () => {
        var w = await Window(); try {
            await Create(w.Roster, OwnPositions); w.Navigate("Roster"); w.Show(); UiThread.Click(w, $"2026-12-02_{I("B")}_{I("weekday")}");
            await w.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle); w.UpdateLayout();
            var image = new RenderTargetBitmap((int)w.ActualWidth, (int)w.ActualHeight, 96, 96, PixelFormats.Pbgra32); image.Render(w);
            var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(image));
            var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../artifacts/step5")); Directory.CreateDirectory(root);
            using (var file = File.Create(Path.Combine(root, "calendar-review.png"))) encoder.Save(file);
            UiThread.Find<ComboBox>(w, "RosterLayout").SelectedValue = "PersonDay";
            UiThread.Click(w, $"2026-12-02_{I("A")}_휴무"); Assert.Equal(I("A"), UiThread.Find<ComboBox>(w, "EditWorker").SelectedValue);
        } finally { w.Close(); }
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
