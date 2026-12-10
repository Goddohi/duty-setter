using System.Text.Json;
using DutySetter.Storage.Migrations;

namespace DutySetter.Storage;

public sealed record StoreRead<T>(T? Value, bool ReadOnly, string Message, bool BackupAvailable = false);

public sealed partial class JsonStore
{
    public static readonly JsonSerializerOptions Options = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, PropertyNameCaseInsensitive = true };
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly HashSet<string> readOnly = new(StringComparer.OrdinalIgnoreCase);
    public string Root { get; }
    public int LastRetryCount { get; private set; }
    internal Func<Task>? AfterVersionReadAsync { get; set; }
    public JsonStore(string root) => Root = Path.GetFullPath(root);
    private string FilePath(string name)
    {
        var path = Path.GetFullPath(Path.Combine(Root, name));
        if (!path.StartsWith(Root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("저장 폴더 밖 경로입니다.", nameof(name));
        return path;
    }
    public int LastReadRetryCount { get; private set; }
    public async Task<StoreRead<T>> LoadAsync<T>(string name, CancellationToken ct = default)
    {
        var path = FilePath(name);
        await gate.WaitAsync(ct);
        try
        {
            LastReadRetryCount = 0;
            while (true)
            {
                try
                {
                    if (!File.Exists(path)) { readOnly.Remove(path); return new(default, false, "처음 사용합니다."); }
                    using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, true);
                    using var document = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
                    if (SchemaMigrator.Version(document.RootElement) > SchemaMigrator.CurrentVersion)
                    {
                        readOnly.Add(path);
                        return new(default, true, "더 높은 버전에서 저장한 파일입니다. 읽기 전용으로 열었습니다. 최신 앱에서 확인해 주세요.");
                    }
                    var migrated = SchemaMigrator.Migrate(document.RootElement);
                    var value = migrated.Deserialize<T>(Options) ?? throw new JsonException("빈 저장 데이터입니다.");
                    readOnly.Remove(path);
                    return new(value, false, "저장본을 불러왔습니다.");
                }
                catch (IOException ex) when ((ex.HResult & 0xffff) is 32 or 33 && LastReadRetryCount < 5)
                { LastReadRetryCount++; await Task.Delay(100, ct); }
                catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
                {
                    readOnly.Add(path);
                    return new(default, true, $"저장본을 읽지 못했습니다. 파일은 그대로 보존합니다. 다시 불러올 수 있습니다. {ex.Message}", File.Exists(path + ".bak"));
                }
            }
        }
        finally { gate.Release(); }
    }
    public async Task SaveAsync<T>(string name, T value, CancellationToken ct = default)
    {
        var path = FilePath(name);
        await gate.WaitAsync(ct);
        string? temporary = null;
        try
        {
            if (readOnly.Contains(path)) throw new InvalidOperationException("읽기 전용 저장본은 덮어쓸 수 없습니다.");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await JsonSerializer.SerializeAsync(stream, value, Options, ct);
                await stream.FlushAsync(ct);
                stream.Flush(true);
            }
            LastRetryCount = 0;
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    // Stable sidecar name: every instance/process holds this OS file lock from
                    // the version check through Replace/Move. Never unlink the lock file.
                    using var transactionLock = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                    if (File.Exists(path))
                    {
                        using var doc = JsonDocument.Parse(await File.ReadAllBytesAsync(path, ct));
                        if (SchemaMigrator.Version(doc.RootElement) > SchemaMigrator.CurrentVersion) throw new InvalidOperationException("더 높은 버전의 파일은 덮어쓸 수 없습니다.");
                        SchemaMigrator.Migrate(doc.RootElement);
                        if (AfterVersionReadAsync is { } observed) await observed();
                        File.Replace(temporary!, path, path + ".bak");
                    }
                    else File.Move(temporary!, path);
                    temporary = null;
                    break;
                }
                catch (IOException ex) when ((ex.HResult & 0xffff) is 32 or 33 && LastRetryCount < 5)
                { LastRetryCount++; await Task.Delay(100, ct); }
            }
        }
        finally
        {
            if (temporary is not null && File.Exists(temporary)) File.Delete(temporary);
            gate.Release();
        }
    }

    public async Task DeleteAsync(string name, CancellationToken ct = default)
    {
        var path = FilePath(name);
        await gate.WaitAsync(ct);
        try
        {
            if (readOnly.Contains(path)) throw new InvalidOperationException("읽기 전용 저장본은 삭제할 수 없습니다.");
            if (!File.Exists(path)) return;
            for (var attempt = 0; ; attempt++)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    using var transactionLock = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                    using var document = JsonDocument.Parse(await File.ReadAllBytesAsync(path, ct));
                    if (SchemaMigrator.Version(document.RootElement) > SchemaMigrator.CurrentVersion)
                        throw new InvalidOperationException("더 높은 버전의 파일은 삭제할 수 없습니다.");
                    File.Copy(path, path + ".bak", true);
                    File.Delete(path);
                    return;
                }
                catch (IOException ex) when ((ex.HResult & 0xffff) is 32 or 33 && attempt < 5)
                { await Task.Delay(100, ct); }
            }
        }
        finally { gate.Release(); }
    }
}
