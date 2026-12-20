using System.Text.Json;
using DutySetter.Storage.Migrations;

namespace DutySetter.Storage;

public sealed partial class JsonStore
{
    private const string BatchName = "maintenance/roster-batch.json";
    private sealed record BatchJournal(int SchemaVersion, IReadOnlyDictionary<string, byte[]?> Before);
    public bool HasPendingBatch => File.Exists(FilePath(BatchName));

    // Only storage metadata is added; DraftRoster/ConfirmedRoster remain schema version 1.
    // The durable before-images also cover .bak and interrupted process recovery.
    public async Task SaveBatchAsync(IReadOnlyDictionary<string, object?> changes, CancellationToken ct = default)
    {
        using var transactionLock = await LockBatchAsync(ct);
        await RecoverBatchCoreAsync();
        var before = new Dictionary<string, byte[]?>(StringComparer.Ordinal);
        foreach (var name in changes.Keys)
        {
            if (name.StartsWith("maintenance/roster-batch", StringComparison.Ordinal)) throw new ArgumentException("예약된 저장 경로입니다.");
            foreach (var file in new[] { name, name + ".bak" })
                before[file] = File.Exists(FilePath(file)) ? await File.ReadAllBytesAsync(FilePath(file), ct) : null;
        }
        ct.ThrowIfCancellationRequested();
        await SaveAsync(BatchName, new BatchJournal(1, before), ct);
        try
        {
            foreach (var (name, value) in changes)
            {
                ct.ThrowIfCancellationRequested();
                if (value is null) await DeleteAsync(name, ct);
                else await SaveAsync(name, value, ct);
            }
            ct.ThrowIfCancellationRequested();
            DeleteBatchJournal(); // Commit point: cancellation after this point belongs to the next operation.
        }
        catch (Exception original)
        {
            try { await RecoverBatchCoreAsync(); }
            catch (Exception recovery) when (recovery is IOException or UnauthorizedAccessException or InvalidOperationException or JsonException)
            { throw new IOException("저장 복원이 완료되지 않았습니다. 재시작 또는 복구 재시도가 필요합니다. 원본 복구 기록은 유지됩니다.", new AggregateException(original, recovery)); }
            throw;
        }
    }

    public async Task RecoverBatchAsync(CancellationToken ct = default)
    {
        using var transactionLock = await LockBatchAsync(ct);
        await RecoverBatchCoreAsync();
    }
    private async Task<FileStream> LockBatchAsync(CancellationToken ct)
    {
        var path = FilePath("maintenance/roster-batch.lock"); Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        for (int attempt = 0; ; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            try { return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException ex) when ((ex.HResult & 0xffff) is 32 or 33 && attempt < 5) { await Task.Delay(100, ct); }
        }
    }
    private async Task RecoverBatchCoreAsync()
    {
        if (!HasPendingBatch) return;
        var read = await LoadAsync<BatchJournal>(BatchName);
        if (read.ReadOnly || read.Value is null) throw new InvalidOperationException("저장 복구 기록을 읽을 수 없습니다. " + read.Message);
        foreach (var (name, bytes) in read.Value.Before) await RestoreBytesAsync(name, bytes);
        DeleteBatchJournal();
    }
    private void DeleteBatchJournal()
    {
        File.Delete(FilePath(BatchName));
        // An old completed journal backup is not a pending transaction.
        try { File.Delete(FilePath(BatchName + ".bak")); } catch (IOException) { }
    }
    private async Task RestoreBytesAsync(string name, byte[]? bytes)
    {
        var path = FilePath(name);
        if (!File.Exists(path) && bytes is null) return;
        if (File.Exists(path) && bytes is not null && (await File.ReadAllBytesAsync(path)).AsSpan().SequenceEqual(bytes)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        for (int attempt = 0; ; attempt++)
        {
            string? temporary = null;
            try
            {
                using var fileLock = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                if (File.Exists(path))
                {
                    using var document = JsonDocument.Parse(await File.ReadAllBytesAsync(path));
                    if (SchemaMigrator.Version(document.RootElement) > SchemaMigrator.CurrentVersion)
                        throw new InvalidOperationException("상위 버전 파일을 저장 복구로 덮어쓸 수 없습니다.");
                }
                if (bytes is null) { File.Delete(path); return; }
                temporary = path + "." + Guid.NewGuid().ToString("N") + ".restore";
                await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous | FileOptions.WriteThrough))
                { await stream.WriteAsync(bytes); await stream.FlushAsync(); stream.Flush(true); }
                if (File.Exists(path)) File.Replace(temporary, path, null); else File.Move(temporary, path);
                temporary = null; return;
            }
            catch (IOException ex) when ((ex.HResult & 0xffff) is 32 or 33 && attempt < 5) { await Task.Delay(100); }
            finally { if (temporary is not null && File.Exists(temporary)) File.Delete(temporary); }
        }
    }
}
