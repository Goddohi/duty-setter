using DutySetter.App.Simple;
using DutySetter.App.ViewModels;
using DutySetter.Storage;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class December27QaTests
{
    private const string DraftPath = "drafts/2026-12.json";
    private const string ConfirmedPath = "confirmed/2026-12.json";
    private const string ConfigPath = "configuration.json";
    private const string Journal = "maintenance/roster-batch.json";

    private static async Task<SettingsViewModel> Reload(string root)
    {
        var session = new SettingsViewModel(root);
        await session.LoadAsync();
        return session;
    }

    [Fact]
    public Task RecoverBeforeReadingSettingsAndKeepTheNextNameSave() => UiThread.Run(async () =>
    {
        var initial = await Session();
        var root = initial.Root;
        var roster = new RosterViewModel(initial) { Confirm = _ => true };
        await Create(roster, OwnPositions);
        var version = initial.Current.SettingsVersion;
        var before = new[] { DraftPath, DraftPath + ".bak", ConfigPath, ConfigPath + ".bak" }
            .ToDictionary(name => name, name => File.Exists(Path.Combine(root, name)) ? File.ReadAllBytes(Path.Combine(root, name)) : null);
        var changed = OwnPositions with { QueueNext = new Dictionary<string, string>(OwnPositions.QueueNext) { [I("week")] = I("C") } };
        Assert.True(await roster.GenerateAsync(true, changed, changed), roster.Message);
        Assert.Equal(I("C"), initial.Positions.QueueNext[I("week")]);
        // Crash after both replacements, before the commit point.
        var store = new JsonStore(root);
        await store.SaveAsync(Journal, new { SchemaVersion = 1, Before = before });

        var restarted = await Reload(root);
        Assert.False(store.HasPendingBatch);
        Assert.Equal(version, restarted.Current.SettingsVersion);
        Assert.Equal(I("A"), restarted.Positions.QueueNext[I("week")]);
        foreach (var (name, bytes) in before)
        {
            var path = Path.Combine(root, name);
            if (bytes is null) Assert.False(File.Exists(path));
            else Assert.Equal(bytes, File.ReadAllBytes(path));
        }
        Assert.True(restarted.Change(restarted.Current with
        {
            Workers = restarted.Current.Workers.Select(w => w.Id == I("A") ? w with { Name = "가상수정" } : w).ToArray()
        }));
        Assert.True(await restarted.SaveAsync());
        var reopened = new RosterViewModel(restarted);
        Assert.True(await reopened.OpenMonthAsync("2026-12"));
        Assert.Equal(I("A"), reopened.Draft!.Snapshot.OpeningPositions.QueueNext[I("week")]);
        var again = await Reload(root);
        Assert.Equal("가상수정", again.Current.Workers.Single(w => w.Id == I("A")).Name);
        Assert.Equal(version + 1, again.Current.SettingsVersion);
        Assert.Equal(I("A"), again.Positions.QueueNext[I("week")]);
    });

    [Fact]
    public Task FailedRecoveryBlocksEditingAndSavingUntilReload() => UiThread.Run(async () =>
    {
        var original = await Session();
        var root = original.Root;
        var store = new JsonStore(root);
        var bytes = File.ReadAllBytes(Path.Combine(root, ConfigPath));
        await store.SaveAsync(Journal, new { SchemaVersion = 1, Before = new Dictionary<string, byte[]?> { [ConfigPath] = null } });
        var session = new SettingsViewModel(root);
        using (var held = File.Open(Path.Combine(root, ConfigPath + ".lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            var loading = session.LoadAsync();
            Assert.True(session.Busy);
            Assert.False(session.Change(Own()));
            Assert.False(await session.SaveAsync());
            await loading;
            Assert.True(session.ReadOnly);
            Assert.Contains("복구", session.Message);
            Assert.Empty(session.Current.Workers);
        }
        Assert.False(session.Change(Own()));
        Assert.False(await session.SaveAsync());
        Assert.True(store.HasPendingBatch);
        Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(root, ConfigPath)));
        await session.LoadAsync();
        Assert.False(session.ReadOnly);
        Assert.False(store.HasPendingBatch);
        Assert.True(session.IsFirstRun);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task DeferredOnlyChangeRequiresConsentAndCarriesIntoJanuary(bool confirmed) => UiThread.Run(async () =>
    {
        var queue = I("week");
        var settings = SingleQueue(5);
        var opening = EmptyPositions with { QueueNext = new Dictionary<string, string> { [queue] = I("A") } };
        var session = await Session(settings with
        {
            Workers = settings.Workers.Select(w => w with { Name = "가상" + w.Name,
                UnavailableDates = w.Id == I("A") ? [D(31)] : [] }).ToArray(),
            Rules = [Rule(RuleKind.Unavailable, severity: Severity.Required)],
            DateExceptions = Enumerable.Range(1, 30).Select(day => new DateException(D(day), DateExceptionKind.Off, [], [])).ToArray()
        }, opening);
        var roster = new RosterViewModel(session) { Confirm = _ => true, GenerateOperation = SimpleGenerationPolicy.Generate };
        await Create(roster, opening);
        if (confirmed) Assert.True(await roster.ConfirmAsync());
        var original = roster.Draft!;
        Assert.Equal(I("C"), original.EndPositions.QueueNext[queue]);
        Assert.Empty(original.EndPositions.QueueDeferred[queue]);
        var path = Path.Combine(session.Root, confirmed ? ConfirmedPath : DraftPath);
        var bytes = File.ReadAllBytes(path);
        Assert.True(session.Change(session.Current with
        {
            Tracks = [session.Current.Tracks.Single() with { LeaveTurnPolicy = LeaveTurnPolicy.ReturnFirst }]
        }));
        Assert.True(await session.SaveAsync());
        string? prompt = null;
        roster.Confirm = message => { prompt = message; return false; };
        Assert.False(await roster.GenerateAsync(true, opening));
        Assert.Contains("0칸", prompt);
        Assert.Contains("정규 순번", prompt);
        Assert.Contains("가상C → 가상C", prompt);
        Assert.Contains("우선 배정 · 없음 → 가상A", prompt);
        Assert.Same(original, roster.Draft);
        Assert.Equal(bytes, File.ReadAllBytes(path));
        roster.Confirm = _ => true;
        Assert.True(await roster.GenerateAsync(true, opening));
        Assert.Null(roster.Confirmed);
        var approved = roster.Draft!;
        Assert.Equal(I("A"), Assert.Single(approved.EndPositions.QueueDeferred[queue]).WorkerId);
        // Reverse the same policy change. Declining must keep an existing priority turn.
        var savedDraft = File.ReadAllBytes(Path.Combine(session.Root, DraftPath));
        var generate = roster.GenerateOperation;
        roster.GenerateOperation = (input, solver, ct) => generate(input with { Settings = original.Snapshot.Settings }, solver, ct);
        roster.Confirm = message => { prompt = message; return false; };
        Assert.False(await roster.GenerateAsync(true, opening));
        Assert.Contains("우선 배정 · 가상A → 없음", prompt);
        Assert.Same(approved, roster.Draft);
        Assert.Equal(savedDraft, File.ReadAllBytes(Path.Combine(session.Root, DraftPath)));
        roster.GenerateOperation = generate;
        roster.Confirm = _ => true;
        Assert.True(await roster.ConfirmAsync());
        await Create(roster, month: "2027-01");
        var first = roster.Draft!.Cells.Single(c => c.Date == new DateOnly(2027, 1, 4));
        Assert.True(first.FulfillsDeferredTurn);
        Assert.Equal(I("A"), first.WorkerId);
        Assert.Equal(I("C"), roster.Draft.Cells.Single(c => c.Date == new DateOnly(2027, 1, 5)).WorkerId);
    });

    [Fact]
    public Task DeleteChecksTheHiddenDraftBehindAConfirmation() => UiThread.Run(async () =>
    {
        var session = await Session();
        var first = new RosterViewModel(session) { Confirm = _ => true };
        await Create(first, OwnPositions);
        var second = new RosterViewModel(await Reload(session.Root));
        Assert.True(await second.OpenMonthAsync("2026-12"));
        Assert.True(await first.ConfirmAsync());
        var confirmed = File.ReadAllBytes(Path.Combine(session.Root, ConfirmedPath));
        var cell = second.Draft!.Cells.First();
        var original = File.ReadAllBytes(Path.Combine(session.Root, DraftPath));
        Assert.False(await second.EditAsync(cell, cell with { WorkerId = I("C") }));
        Assert.Equal(original, File.ReadAllBytes(Path.Combine(session.Root, DraftPath)));
        // Simulate an older client that could still write the hidden draft after confirmation.
        var changed = second.Draft with { Cells = second.Draft.Cells.Select(c =>
            c == cell ? c with { WorkerId = I("C") } : c).ToArray() };
        await new JsonStore(session.Root).SaveAsync(DraftPath, changed);
        var edited = File.ReadAllBytes(Path.Combine(session.Root, DraftPath));
        Assert.NotEqual(original, edited);
        Assert.False(await first.DeleteMonthAsync(_ => Task.FromResult(true)));
        Assert.Contains("다시 불러", first.Message);
        Assert.Equal(confirmed, File.ReadAllBytes(Path.Combine(session.Root, ConfirmedPath)));
        Assert.Equal(edited, File.ReadAllBytes(Path.Combine(session.Root, DraftPath)));
        Assert.True(await first.OpenMonthAsync("2026-12"));
        Assert.True(await first.DeleteMonthAsync(_ => Task.FromResult(true)), first.Message);
        Assert.Equal(edited, File.ReadAllBytes(Path.Combine(session.Root, DraftPath + ".bak")));
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task DeleteRejectsConcurrentEditOrConfirmation(bool confirmMonth) => UiThread.Run(async () =>
    {
        var session = await Session();
        var first = new RosterViewModel(session);
        await Create(first, OwnPositions);
        var second = new RosterViewModel(await Reload(session.Root)) { Confirm = _ => true };
        Assert.True(await second.OpenMonthAsync("2026-12"));
        var saved = new Dictionary<string, byte[]>();
        var deleted = await first.DeleteMonthAsync(async _ =>
        {
            if (confirmMonth) Assert.True(await second.ConfirmAsync());
            else
            {
                var cell = second.Draft!.Cells.First();
                Assert.True(await second.EditAsync(cell, cell with { WorkerId = I("C") }));
            }
            foreach (var name in new[] { DraftPath, ConfirmedPath, DraftPath + ".bak", ConfirmedPath + ".bak" })
            {
                var path = Path.Combine(session.Root, name);
                if (File.Exists(path)) saved[path] = File.ReadAllBytes(path);
            }
            return true;
        });
        Assert.False(deleted);
        Assert.Contains("다시 불러", first.Message);
        foreach (var (path, bytes) in saved) Assert.Equal(bytes, File.ReadAllBytes(path));
        Assert.True(await first.OpenMonthAsync("2026-12"));
        Assert.Equal(confirmMonth, first.Confirmed is not null);
        Assert.Equal(second.Draft!.Cells, first.Draft!.Cells);
    });
}
