using System.Text.Json;
using DutySetter.Domain.Model;

namespace DutySetter.Storage;

public sealed class StoreConflictException(string message) : InvalidOperationException(message);

public sealed partial class JsonStore
{
    private const string BatchName = "maintenance/roster-batch.json";
    private sealed record BatchJournal(int SchemaVersion, IReadOnlyDictionary<string, byte[]?> Before);
    public bool HasPendingBatch => File.Exists(FilePath(BatchName));

    // Only storage metadata is added; DraftRoster/ConfirmedRoster remain schema version 1.
    // The durable before-images also cover .bak and interrupted process recovery.
    public Task SaveBatchAsync(IReadOnlyDictionary<string, object?> changes, CancellationToken ct = default) =>
        SaveBatchCoreAsync(changes, null, ct);

    // Compare all reviewed inputs under the writer lock, including dependencies that
    // will not be written. Null means the path must still be absent.
    public Task SaveReviewedBatchAsync(IReadOnlyDictionary<string,object?> changes,
        IReadOnlyDictionary<string,object?> expected, CancellationToken ct = default,
        IReadOnlyList<ConfirmedRoster>? reviewedHistory = null) =>
        SaveBatchCoreAsync(changes, expected, ct, reviewedHistory: reviewedHistory);

    // The archive is part of the same journal as the two original files. Its name
    // must still be unused when we take the lock, even for simultaneous deletions.
    public async Task DeleteMonthAsync(string month, IReadOnlyDictionary<string, object?> expected, CancellationToken ct = default,
        IReadOnlyList<ConfirmedRoster>? reviewedHistory = null)
    {
        var now = DateTimeOffset.UtcNow;
        var archive = $"maintenance/deleted/roster-{now:yyyyMMdd-HHmmss-fffffff}Z-{month}-{Guid.NewGuid():N}.json";
        var changes = new Dictionary<string, object?>
        {
            [archive] = new { SchemaVersion = 1, DeletedAt = now, YearMonth = month, Files = expected }
        };
        foreach (var file in expected.Keys) changes[file] = null;
        var checks = new Dictionary<string, object?>(expected) { [archive] = null };
        await SaveBatchCoreAsync(changes, checks, ct, archive, reviewedHistory);
    }

    public Task RestoreMissingMonthAsync(IReadOnlyDictionary<string, object?> files,
        IReadOnlyList<ConfirmedRoster>? reviewedHistory, CancellationToken ct = default) =>
        SaveBatchCoreAsync(files, files.ToDictionary(p => p.Key, _ => (object?)null), ct, reviewedHistory: reviewedHistory);

    private void TrimDeletedMonths(string archive)
    {
        // Only prune our own committed backups. A locked older file can wait for the next delete.
        try
        {
            var directory = Path.GetDirectoryName(FilePath(archive))!;
            var files = Directory.EnumerateFiles(directory, "roster-*.json")
                .Where(path => System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(path),
                    @"^roster-\d{8}-\d{6}-\d{7}Z-\d{4}-\d{2}-[a-f0-9]{32}\.json$"))
                .Where(path => !StringComparer.OrdinalIgnoreCase.Equals(path, FilePath(archive)))
                .OrderDescending(StringComparer.Ordinal).Skip(19).ToArray();
            foreach (var path in files) File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private async Task SaveBatchCoreAsync(IReadOnlyDictionary<string, object?> changes,
        IReadOnlyDictionary<string, object?>? expected, CancellationToken ct, string? archive = null,
        IReadOnlyList<ConfirmedRoster>? reviewedHistory = null)
    {
        using var transactionLock = await LockBatchAsync(ct);
        await RecoverBatchCoreAsync();
        if (reviewedHistory is not null)
        {
            // Another window may have added, removed or edited a confirmed month while the dialog was open.
            const string changed = "다른 창에서 확정본이 변경되었습니다. 이 달을 다시 열고 이후 달의 경고를 확인해 주세요.";
            var directory = FilePath("confirmed");
            var files = Directory.Exists(directory) ? Directory.GetFiles(directory, "*.json") : [];
            var reviewed = reviewedHistory.ToDictionary(h => h.YearMonth, StringComparer.Ordinal);
            foreach (var file in files)
            {
                var name = "confirmed/" + Path.GetFileName(file);
                var month = Path.GetFileNameWithoutExtension(file);
                var bytes = await File.ReadAllBytesAsync(file, ct);
                if (reviewed.Remove(month, out var value))
                {
                    if (!MatchesStoredValue(name, bytes, value)) throw new StoreConflictException(changed);
                    continue;
                }
                // Only malformed months excluded at load can be absent from the review.
                // A repaired or added confirmation must trigger a new review.
                try { Decode(name, bytes); }
                catch (Exception ex) when (ex is JsonException or InvalidOperationException) { continue; }
                throw new StoreConflictException(changed);
            }
            if (reviewed.Count != 0) throw new StoreConflictException(changed);
        }
        var before = new Dictionary<string, byte[]?>(StringComparer.Ordinal);
        foreach (var (name, outgoing) in changes)
        {
            RequireBatchTarget(name);
            if (outgoing is not null) Decode(name, JsonSerializer.SerializeToElement(outgoing, Options), null);
            foreach (var file in new[] { name, name + ".bak" })
            {
                var bytes = File.Exists(FilePath(file)) ? await File.ReadAllBytesAsync(FilePath(file), ct) : null;
                // Reviewed originals are decoded by MatchesStoredValue below.
                if (bytes is not null && expected?.ContainsKey(file) != true) Decode(file, bytes);
                before[file] = bytes;
            }
        }
        // Confirmation depends on the reviewed draft even though it only writes the confirmation.
        // Check read-only dependencies under the same lock without adding them to the rollback journal.
        if (expected is not null)
        {
            foreach (var (name, value) in expected)
            {
                if (!before.TryGetValue(name, out var bytes))
                    bytes = File.Exists(FilePath(name)) ? await File.ReadAllBytesAsync(FilePath(name), ct) : null;
                if (!MatchesStoredValue(name, bytes, value))
                    throw new StoreConflictException(name == "configuration.json"
                        ? "다른 창에서 명단 또는 근무 설정을 변경했습니다. 최신 설정을 다시 불러와 주세요."
                        : "다른 창에서 근무표가 변경되었습니다. 이 달을 다시 불러온 뒤 확인해 주세요.");
            }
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
        if (archive is not null) TrimDeletedMonths(archive);
    }

    private static bool MatchesStoredValue(string name, byte[]? bytes, object? expected)
    {
        if (bytes is null || expected is null) return bytes is null && expected is null;
        // Read older files with the same defaults used when the month was opened.
        var actual = Decode(name, bytes, expected.GetType());
        return JsonElement.DeepEquals(JsonSerializer.SerializeToElement(actual, Options),
            JsonSerializer.SerializeToElement(expected, Options));
    }

    // Keep the lock until the first read completes. A second window must not start
    // replacing files between recovery and reading the opening positions.
    public async Task<StoreRead<T>> LoadAfterRecoveryAsync<T>(string name, CancellationToken ct = default)
    {
        using var transactionLock = await LockBatchAsync(ct);
        await RecoverBatchCoreAsync();
        return await LoadAsync<T>(name, ct);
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
    private static void RequireBatchTarget(string name)
    {
        if (DocumentType(name, null) is not { } type || type == typeof(BatchJournal))
            throw new JsonException("알 수 없는 저장 또는 복구 대상입니다. 원본을 보존합니다.");
    }

    private async Task RecoverBatchCoreAsync()
    {
        if (!HasPendingBatch) return;
        var read = await LoadAsync<BatchJournal>(BatchName);
        if (read.ReadOnly || read.Value?.Before is null) throw new InvalidOperationException("저장 복구 기록을 읽을 수 없습니다. " + read.Message);
        // Validate the entire transaction before the first replacement. A null image
        // means a formerly absent file. Empty or undecodable bytes are never a deletion.
        foreach (var (name, bytes) in read.Value.Before)
        {
            RequireBatchTarget(name);
            if (bytes is not null) Decode(name, bytes);
            var path = FilePath(name);
            if (File.Exists(path)) Decode(name, await File.ReadAllBytesAsync(path));
        }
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
                if (File.Exists(path)) Decode(name, await File.ReadAllBytesAsync(path));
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
