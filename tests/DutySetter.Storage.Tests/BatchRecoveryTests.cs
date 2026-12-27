using System.Text.Json;
using DutySetter.Storage;

namespace DutySetter.Storage.Tests;
public class BatchRecoveryTests
{
    private static string Root() => Path.Combine(Path.GetTempPath(), "한글-배치-복구", Guid.NewGuid().ToString("N"));
    private static object Roster(string name, int seed)
    {
        var month = Confirm(Own(), new RosterView([Cell(1, "A")]));
        month = month with { Snapshot = month.Snapshot with { Seed = seed } };
        return name.StartsWith("confirmed/", StringComparison.Ordinal) ? month :
            new DraftRoster(month.YearMonth, month.Cells, month.Snapshot, month.EndPositions, month.Baselines, month.TurnEvents, month.Output);
    }
    private static byte[] Data(string name, int seed) => JsonSerializer.SerializeToUtf8Bytes(Roster(name, seed), JsonStore.Options);
    private static byte[] Original => Data("drafts/2026-12.json", 10);
    private static byte[] Backup => Data("drafts/2026-12.json", 9);
    [Fact] public async Task T31_DeleteFailureRestoresExactFilesAndBackups()
    {
        var root = Root(); Directory.CreateDirectory(Path.Combine(root, "drafts")); Directory.CreateDirectory(Path.Combine(root, "confirmed"));
        string[] files = ["drafts/2026-12.json", "confirmed/2026-12.json"];
        foreach (var name in files) { await File.WriteAllBytesAsync(Path.Combine(root, name), Data(name, 10)); await File.WriteAllBytesAsync(Path.Combine(root, name + ".bak"), Data(name, 9)); }
        var store = new JsonStore(root);
        using (var locked = new FileStream(Path.Combine(root, files[1]), FileMode.Open, FileAccess.Read, FileShare.Read))
            await Assert.ThrowsAsync<IOException>(() => store.SaveBatchAsync(new Dictionary<string, object?> { [files[0]] = Roster("drafts/2026-12.json", 11), [files[1]] = null }));
        foreach (var name in files) { Assert.Equal(Data(name, 10), await File.ReadAllBytesAsync(Path.Combine(root, name))); Assert.Equal(Data(name, 9), await File.ReadAllBytesAsync(Path.Combine(root, name + ".bak"))); }
        Assert.False(store.HasPendingBatch);
    }
    [Fact] public async Task T31_InterruptedBatchRestoresBytesOnNewStore()
    {
        var root = Root(); Directory.CreateDirectory(Path.Combine(root, "drafts")); var store = new JsonStore(root);
        await File.WriteAllBytesAsync(Path.Combine(root, "drafts/2026-12.json"), Data("drafts/2026-12.json", 99));
        await store.SaveAsync("maintenance/roster-batch.json", new { SchemaVersion = 1, Before = new Dictionary<string, byte[]?> { ["drafts/2026-12.json"] = Original, ["drafts/2026-12.json.bak"] = Backup } });
        var restarted = new JsonStore(root); await restarted.RecoverBatchAsync();
        Assert.Equal(Original, await File.ReadAllBytesAsync(Path.Combine(root, "drafts/2026-12.json"))); Assert.Equal(Backup, await File.ReadAllBytesAsync(Path.Combine(root, "drafts/2026-12.json.bak"))); Assert.False(restarted.HasPendingBatch);
    }
    [Fact] public async Task T31_RecoverDoesNotOverwriteHigherSchema()
    {
        var root = Root(); Directory.CreateDirectory(Path.Combine(root, "drafts")); var store = new JsonStore(root);
        const string higher = "{\"schemaVersion\":5,\"future\":true}"; await File.WriteAllTextAsync(Path.Combine(root, "drafts/2026-12.json"), higher);
        await store.SaveAsync("maintenance/roster-batch.json", new { SchemaVersion = 1, Before = new Dictionary<string, byte[]?> { ["drafts/2026-12.json"] = Original } });
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RecoverBatchAsync());
        Assert.Equal(higher, await File.ReadAllTextAsync(Path.Combine(root, "drafts/2026-12.json"))); Assert.True(store.HasPendingBatch);
    }
    [Fact] public async Task T31_CancelDuringDeleteRollsBackCreatedDraft()
    {
        var root = Root(); Directory.CreateDirectory(Path.Combine(root, "confirmed")); var store = new JsonStore(root);
        await File.WriteAllBytesAsync(Path.Combine(root, "confirmed/2026-12.json"), Data("confirmed/2026-12.json", 10));
        using var locked = new FileStream(Path.Combine(root, "confirmed/2026-12.json.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        using var cts = new CancellationTokenSource(); var work = store.SaveBatchAsync(new Dictionary<string, object?> { ["drafts/2026-12.json"] = Roster("drafts/2026-12.json", 11), ["confirmed/2026-12.json"] = null }, cts.Token);
        await Task.Delay(120); cts.Cancel(); await Assert.ThrowsAnyAsync<OperationCanceledException>(() => work);
        Assert.False(File.Exists(Path.Combine(root, "drafts/2026-12.json"))); Assert.Equal(Data("confirmed/2026-12.json", 10), await File.ReadAllBytesAsync(Path.Combine(root, "confirmed/2026-12.json"))); Assert.False(store.HasPendingBatch);
    }
}
