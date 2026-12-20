using System.Text;
using DutySetter.Storage;

namespace DutySetter.Storage.Tests;
public class BatchRecoveryTests
{
    private static string Root() => Path.Combine(Path.GetTempPath(), "한글-배치-복구", Guid.NewGuid().ToString("N"));
    private static readonly byte[] Original = Encoding.UTF8.GetBytes("{ \"schemaVersion\": 1, \"seed\": 10 }");
    private static readonly byte[] Backup = Encoding.UTF8.GetBytes("{ \"schemaVersion\": 1, \"seed\": 9 }");
    [Fact] public async Task T31_DeleteFailureRestoresExactFilesAndBackups()
    {
        var root = Root(); Directory.CreateDirectory(Path.Combine(root, "drafts")); Directory.CreateDirectory(Path.Combine(root, "confirmed"));
        string[] files = ["drafts/2026-12.json", "confirmed/2026-12.json"];
        foreach (var name in files) { await File.WriteAllBytesAsync(Path.Combine(root, name), Original); await File.WriteAllBytesAsync(Path.Combine(root, name + ".bak"), Backup); }
        var store = new JsonStore(root);
        using (var locked = new FileStream(Path.Combine(root, files[1]), FileMode.Open, FileAccess.Read, FileShare.Read))
            await Assert.ThrowsAsync<IOException>(() => store.SaveBatchAsync(new Dictionary<string, object?> { [files[0]] = new { SchemaVersion = 1, Seed = 11 }, [files[1]] = null }));
        foreach (var name in files) { Assert.Equal(Original, await File.ReadAllBytesAsync(Path.Combine(root, name))); Assert.Equal(Backup, await File.ReadAllBytesAsync(Path.Combine(root, name + ".bak"))); }
        Assert.False(store.HasPendingBatch);
    }
    [Fact] public async Task T31_InterruptedBatchRestoresBytesOnNewStore()
    {
        var root = Root(); Directory.CreateDirectory(Path.Combine(root, "drafts")); var store = new JsonStore(root);
        await File.WriteAllTextAsync(Path.Combine(root, "drafts/2026-12.json"), "{\"schemaVersion\":1,\"seed\":99}");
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
        await File.WriteAllBytesAsync(Path.Combine(root, "confirmed/2026-12.json"), Original);
        using var locked = new FileStream(Path.Combine(root, "confirmed/2026-12.json.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        using var cts = new CancellationTokenSource(); var work = store.SaveBatchAsync(new Dictionary<string, object?> { ["drafts/2026-12.json"] = new { SchemaVersion = 1, Seed = 11 }, ["confirmed/2026-12.json"] = null }, cts.Token);
        await Task.Delay(120); cts.Cancel(); await Assert.ThrowsAnyAsync<OperationCanceledException>(() => work);
        Assert.False(File.Exists(Path.Combine(root, "drafts/2026-12.json"))); Assert.Equal(Original, await File.ReadAllBytesAsync(Path.Combine(root, "confirmed/2026-12.json"))); Assert.False(store.HasPendingBatch);
    }
}
