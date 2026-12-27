using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using DutySetter.App;
using DutySetter.App.Simple;
using DutySetter.App.ViewModels;
using DutySetter.Engine;
using DutySetter.Storage;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class December20QaTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public Task SavingEarlierDraftLeavesLaterFilesAndBackupsUntouched(bool locked, bool regenerate) => UiThread.Run(async () =>
    {
        var session = await Session(Own() with { Carry = CarryMode.Equalize });
        var vm = new RosterViewModel(session) { Confirm = _ => true };
        if (regenerate) await Create(vm, OwnPositions, "2026-11");
        // A current confirmation now rebases January. Seed the legacy snapshot explicitly
        // so this test still detects any attempt to repair it while saving November.
        await Create(vm, OwnPositions, "2027-01");
        var january = vm.Draft!;
        await Create(vm, OwnPositions, "2026-12");
        Assert.True(await vm.ConfirmAsync());
        var december = vm.Confirmed!;
        var store = new JsonStore(session.Root);
        await store.SaveAsync("confirmed/2027-01.json", new ConfirmedRoster(january.YearMonth, january.Cells,
            january.Snapshot, january.EndPositions, january.Baselines, january.TurnEvents, [], january.Output));
        Assert.True(await vm.OpenMonthAsync("2027-01"));
        Assert.Empty(vm.Confirmed!.Snapshot.OpeningBaselines);

        await store.SaveAsync("confirmed/2026-12.json", december with { Snapshot = december.Snapshot with { Seed = 42 } });
        Assert.True(await vm.OpenMonthAsync("2026-11"));
        if (!vm.PositionsConfirmed) Assert.True(vm.AcceptPositions(OwnPositions));

        var decPath = Path.Combine(session.Root, "confirmed/2026-12.json");
        var janPath = Path.Combine(session.Root, "confirmed/2027-01.json");
        string[] files = [decPath, decPath + ".bak", janPath];
        var stamp = new DateTime(2034, 4, 2, 1, 0, 0, DateTimeKind.Utc);
        var before = new List<byte[]>();
        foreach (var path in files)
        {
            File.SetLastWriteTimeUtc(path, stamp);
            before.Add(await File.ReadAllBytesAsync(path));
        }
        Assert.False(File.Exists(janPath + ".bak"));

        using (var handle = locked ? new FileStream(janPath, FileMode.Open, FileAccess.Read, FileShare.None) : null)
            Assert.True(await vm.GenerateAsync(regenerate), vm.Message);

        Assert.True(File.Exists(Path.Combine(session.Root, "drafts/2026-11.json")));
        Assert.False(File.Exists(Path.Combine(session.Root, "confirmed/2026-11.json")));
        for (int i = 0; i < files.Length; i++)
        {
            Assert.Equal(before[i], await File.ReadAllBytesAsync(files[i]));
            Assert.Equal(stamp, File.GetLastWriteTimeUtc(files[i]));
        }
        Assert.False(File.Exists(janPath + ".bak"));
        var preserved = (await store.LoadAsync<ConfirmedRoster>("confirmed/2027-01.json")).Value!;
        Assert.Empty(preserved.Snapshot.OpeningBaselines);
    });

    [Fact]
    public Task EarlierDraftCannotRestoreALaterConfirmationRemovedDuringGeneration() => UiThread.Run(async () =>
    {
        var session = await Session();
        var draftWindow = new RosterViewModel(session) { Confirm = _ => true };
        var otherWindow = new RosterViewModel(session) { Confirm = _ => true };
        await Create(otherWindow, OwnPositions);
        Assert.True(await otherWindow.ConfirmAsync());
        Assert.True(await draftWindow.OpenMonthAsync("2026-11"));
        Assert.True(draftWindow.AcceptPositions(OwnPositions));

        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var proceed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        draftWindow.GenerateOperation = (input, solver, ct) =>
        {
            entered.TrySetResult();
            proceed.Task.WaitAsync(TimeSpan.FromSeconds(10), ct).GetAwaiter().GetResult();
            return Generator.Generate(input, solver, ct);
        };
        var generation = draftWindow.GenerateAsync();
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.True(await otherWindow.UnconfirmAsync());
        }
        finally { proceed.TrySetResult(); }
        Assert.True(await generation, draftWindow.Message);
        Assert.False(File.Exists(Path.Combine(session.Root, "confirmed/2026-12.json")));
    });

    [Fact]
    public Task GenerateButtonCanSaveAnEarlierDraftWhileALaterFileIsLocked() => UiThread.Run(async () =>
    {
        var w = await Window();
        try
        {
            await Create(w.Roster, OwnPositions);
            Assert.True(await w.Roster.ConfirmAsync());
            Assert.True(await w.Roster.OpenMonthAsync("2026-11"));
            var page = await OpenRoster(w);
            var later = Path.Combine(w.Session.Root, "confirmed/2026-12.json");
            var before = await File.ReadAllBytesAsync(later);
            using (var locked = new FileStream(later, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                UiThread.Click(w, "GenerateRoster");
                await page.LastOperation;
                Assert.NotNull(w.Roster.Draft);
                Assert.Contains("다음 달 확정본이 잠겨", w.Roster.Message);
                Assert.False(await w.Roster.ConfirmAsync());
                Assert.False(File.Exists(Path.Combine(w.Session.Root, "confirmed/2026-11.json")));
                Assert.Equal(I("A"), Assert.Single(w.Roster.Draft.Cells, c => c.Date == new DateOnly(2026, 11, 2)).WorkerId);
            }
            Assert.Equal(before, await File.ReadAllBytesAsync(later));
            Assert.False(File.Exists(later + ".bak"));
        }
        finally { w.Close(); }
    });

    [Fact]
    public Task ReplacingAConfirmedMonthRebasesLaterLedgersAndKeepsTheirCells() => UiThread.Run(async () =>
    {
        var session = await Session(Own() with { Carry = CarryMode.Equalize });
        var vm = new RosterViewModel(session) { Confirm = _ => true };
        await Create(vm, OwnPositions);
        Assert.True(await vm.ConfirmAsync());
        await Create(vm, month: "2027-01");
        Assert.True(await vm.ConfirmAsync());
        var january = vm.Confirmed!;
        Assert.NotEmpty(january.Snapshot.OpeningBaselines);

        Assert.True(await vm.OpenMonthAsync("2026-12"));
        Assert.True(vm.AcceptPositions(OwnPositions));
        var changed = OwnPositions with { QueueNext = new Dictionary<string, string> { [I("week")] = I("B"), [I("sat")] = I("D") } };
        Assert.True(await vm.GenerateAsync(true, changed), vm.Message);
        Assert.False(File.Exists(Path.Combine(session.Root, "confirmed/2026-12.json")));
        Assert.True(File.Exists(Path.Combine(session.Root, "drafts/2026-12.json")));
        var later = (await new JsonStore(session.Root).LoadAsync<ConfirmedRoster>("confirmed/2027-01.json")).Value!;
        Assert.Empty(later.Snapshot.OpeningBaselines);
        Assert.Equal(january.Cells, later.Cells);
    });

    [Fact]
    public Task ChangingSaturdayStartTimeRetainsThePartialQueueAndStrictRotation() => UiThread.Run(async () =>
    {
        var settings = Own();
        settings = settings with { Tracks = [settings.Tracks[0], settings.Tracks[1] with { QueueWorkerIds = [I("B"), I("D"), I("C")] }] };
        var legacy = await Session(settings, OwnPositions);
        var w = new MainWindow(legacy.Root, false) { ConfirmUnsavedChanges = _ => true };
        try
        {
            await w.Session.LoadAsync();
            w.Navigate("Shifts");
            await w.LastNavigation;
            UiThread.Find<TextBox>(w, "Start_Saturday_0").Text = "10:00";
            Assert.True(await w.Session.SaveAsync(), w.Session.Message);
            var reload = new SettingsViewModel(legacy.Root);
            await reload.LoadAsync();
            var saturday = Assert.Single(reload.Current.Tracks, t => t.DayClasses.Contains(DayClass.Saturday));
            Assert.Equal(I("sat"), saturday.Id);
            Assert.Equal([I("B"), I("C"), I("D")], saturday.QueueWorkerIds);
            Assert.Equal(I("D"), reload.Positions.QueueNext[saturday.Id]);
            Assert.Equal(new TimeOnly(10, 0), Assert.Single(reload.Current.ShiftTypes, t => t.Id == I("saturday")).Start);

            var vm = new RosterViewModel(reload) { GenerateOperation = SimpleGenerationPolicy.Generate };
            await Create(vm, reload.Positions);
            var cells = vm.Draft!.Cells.Where(c => c.TrackId == I("sat")).OrderBy(c => c.Date).ToArray();
            Assert.Equal([D(5), D(12), D(19), D(26)], cells.Select(c => c.Date));
            Assert.Equal([I("D"), I("B"), I("C"), I("D")], cells.Select(c => c.WorkerId));
        }
        finally { w.Close(); }
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task AddingWorkerShowsOrderNoticeOnlyWhenInsertedIntoExistingOrder(bool insert) => UiThread.Run(async () =>
    {
        var full = Own();
        var original = full with
        {
            Workers = full.Workers.Where(p => p.Id != I("C")).ToArray(),
            Tracks = full.Tracks.Select(t => t with { QueueWorkerIds = [I("A"), I("B"), I("D"), I("E")] }).ToArray()
        };
        var w = await Window(original);
        try
        {
            await Create(w.Roster, OwnPositions);
            Assert.Equal(I("D"), Assert.Single(w.Roster.Draft!.Cells, c => c.Date == D(3)).WorkerId);
            var cells = JsonSerializer.Serialize(w.Roster.Draft.Cells);
            w.Navigate("Workers");
            await w.LastNavigation;
            UiThread.Click(w, "AddWorker");
            var rows = Assert.IsType<StackPanel>(UiThread.Find<ScrollViewer>(w, "WorkersScroll").Content);
            var name = Assert.IsType<Grid>(rows.Children[^1]).Children.OfType<TextBox>().Single();
            var newId = AutomationProperties.GetAutomationId(name)["WorkerName_".Length..];
            name.Text = "가상C";
            UiThread.Find<TextBox>(UiThread.Find<DateInput>(w, "EmploymentStart_" + newId), "DateText").Text = "20261201";
            if (insert) WorkerPage(w).MoveWorker(newId, I("D"), false);
            Assert.True(await w.Session.SaveAsync(), w.Session.Message);
            Assert.Equal(insert ? [I("A"), I("B"), newId, I("D"), I("E")] : [I("A"), I("B"), I("D"), I("E"), newId],
                w.Session.Current.Tracks[0].QueueWorkerIds);

            var page = await OpenRoster(w);
            var button = UiThread.Find<Button>(w, "RegenerateWithCurrentSettings");
            Assert.Equal(Visibility.Visible, UiThread.Find<Border>(w, "RosterSettingsBanner").Visibility);
            Assert.Equal(insert ? "명단 순서가 바뀌었습니다" : "근무 설정이 변경됐습니다", UiThread.Find<TextBlock>(w, "RosterSettingsNotice").Text);
            Assert.Equal(insert ? "새 순서로 다시 만들기" : "새 설정으로 다시 만들기", button.Content);
            string? approval = null;
            w.Roster.Confirm = text => { approval = text; return false; };
            UiThread.Click(w, "RegenerateWithCurrentSettings");
            await page.LastOperation;
            Assert.Contains("모든 칸", approval);
            Assert.Equal(cells, JsonSerializer.Serialize(w.Roster.Draft!.Cells));
        }
        finally { w.Close(); }
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task EarlierMonthNoticesMatchTheRequiredStartSelection(bool changed) => UiThread.Run(async () =>
    {
        var s = SingleQueue();
        var starts = EmptyPositions with { QueueNext = new Dictionary<string, string> { [I("week")] = I("C") } };
        var w = await Window(s, starts);
        try
        {
            await Create(w.Roster, starts, "2026-09");
            Assert.True(await w.Roster.ConfirmAsync());
            await Create(w.Roster, starts, "2026-12");
            Assert.True(await w.Roster.ConfirmAsync());
            if (changed)
            {
                var shifts = s.ShiftTypes.Select(t => t.Id == I("weekday") ? t with { Start = new(10, 0), End = new(18, 0) } : t).ToArray();
                Assert.True(w.Session.Change(s with { ShiftTypes = shifts }, starts));
                Assert.True(await w.Session.SaveAsync());
            }
            Assert.True(await w.Roster.OpenMonthAsync("2026-11"));
            w.Roster.SelectInitialPositions = null;
            var page = await OpenRoster(w);
            var earlier = UiThread.Find<TextBlock>(w, "EarlierMonthNotice").Text;
            var gap = UiThread.Find<TextBlock>(w, "PreviousMonthWarning").Text;

            UiThread.Click(w, "GenerateRoster");
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (!page.LastOperation.IsCompleted && !AppModal.IsOpen(w) && DateTime.UtcNow < deadline) await Task.Delay(10);
            Assert.Equal(changed, AppModal.IsOpen(w));
            if (changed)
            {
                Assert.Equal("근무 조건이 바뀌었습니다. 교대별 시작 사람을 정해 주세요", UiThread.Find<TextBlock>(w, "ModalTitle").Text);
                var choice = UiThread.Find<ComboBox>(w, "InitialNext_" + I("week"));
                Assert.Equal(I("A"), choice.SelectedValue);
                choice.SelectedValue = I("B");
                UiThread.Click(w, "SaveInitialPositions");
            }
            await page.LastOperation;
            var expected = changed ? I("B") : I("C");
            var reload = new SettingsViewModel(w.Session.Root);
            await reload.LoadAsync();
            Assert.Equal(expected, reload.Positions.QueueNext[I("week")]);
            Assert.Equal(expected, Assert.Single(w.Roster.Draft!.Cells, c => c.Date == new DateOnly(2026, 11, 2)).WorkerId);
            Assert.Equal(expected, w.Roster.Draft.Snapshot.OpeningPositions.QueueNext[I("week")]);
            Assert.Contains(changed ? "근무 조건이 바뀐 교대의 시작 차례를 만들기 전에 확인합니다." : "저장된 시작 차례로 만들어요.", earlier);
            Assert.Contains(changed ? "근무 조건이 바뀐 교대의 시작 차례를 만들기 전에 확인합니다." : "순번은 저장된 시작 차례 기준으로 정합니다.", gap);
            if (changed) Assert.DoesNotContain("저장된 시작 차례", earlier + gap);
        }
        finally { if (AppModal.IsOpen(w)) UiThread.Click(w, "ModalCancel"); w.Close(); }
    });

    private static SimpleWorkersPage WorkerPage(MainWindow window) => Assert.IsType<SimpleWorkersPage>(((ContentControl)window.FindName("PageHost")).Content);

    private static async Task<SimpleRosterPage> OpenRoster(MainWindow window)
    {
        window.Navigate("Roster");
        await window.LastNavigation;
        var page = Assert.IsType<SimpleRosterPage>(((ContentControl)window.FindName("PageHost")).Content);
        await page.Ready;
        return page;
    }
}
