using System.Text.Json;

namespace DutySetter.Storage;

public sealed record StoreRead<T>(T? Value, bool ReadOnly, string Message, bool BackupAvailable = false)
{
    public bool InvalidDocument { get; init; }
    public bool SharingViolation { get; init; }
}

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
                    if (Decode(name, document.RootElement, typeof(T)) is not T value) throw new JsonException();
                    readOnly.Remove(path);
                    return new(value, false, "저장본을 불러왔습니다.");
                }
                catch (IOException ex) when ((ex.HResult & 0xffff) is 32 or 33)
                {
                    if (LastReadRetryCount < 5)
                    {
                        LastReadRetryCount++;
                        await Task.Delay(100, ct);
                        continue;
                    }
                    // A sharing violation invalidates this read only. Do not mark the
                    // path read-only or clear protection from a prior validation failure.
                    return new(default, true, "파일이 잠겨 있습니다. 잠금이 풀린 뒤 다시 시도해 주세요.", File.Exists(path + ".bak"))
                    { SharingViolation = true };
                }
                catch (Exception ex) when (ex is JsonException or InvalidOperationException)
                {
                    readOnly.Add(path);
                    string message = ex is InvalidOperationException ? ex.Message : InvalidFile;
                    return new(default, true, message, File.Exists(path + ".bak")) { InvalidDocument = true };
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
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
                        var existing = Decode(name, await File.ReadAllBytesAsync(path, ct), typeof(T));
                        if (existing is UiPreferences preferences && preferences.Equals(value)) return;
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
                    Decode(name, await File.ReadAllBytesAsync(path, ct));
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
