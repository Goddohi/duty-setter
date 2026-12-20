using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using DutySetter.Storage;
using DutySetter.Storage.Migrations;

namespace DutySetter.Storage.Tests;

public class JsonStoreTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static string Root() => Path.Combine(Path.GetTempPath(), "근무표-저장시험", Guid.NewGuid().ToString("N"));
    [Fact] public async Task KoreanPathRoundTripAndBackupPreserveAllSnapshotState()
    {
        var store=new JsonStore(Root());var s=Own();
        var p=EmptyPositions with{QueueNext=new Dictionary<string,string>{{I("week"),I("C")}},QueueDeferred=new Dictionary<string,IReadOnlyList<DeferredTurn>>{{I("week"),[new(I("B"),D(2),1)]}}};
        var snapshot=new RosterSnapshot(s,p,[new("g",[I("A")],"2026-12",[new(I("A"),7,7,2,new Dictionary<string,int>{{I("weekday"),7}},56,1)])],123,new(["2026-11"],[new("rest",new(2026,11,1),new(2026,11,30),"이력 부족")]));
        await store.SaveAsync("configuration.json",snapshot);
        await store.SaveAsync("configuration.json",snapshot with {Seed=124});
        var loaded=await new JsonStore(store.Root).LoadAsync<RosterSnapshot>("configuration.json"); Assert.False(loaded.ReadOnly);Assert.Equal(124,loaded.Value!.Seed);
        Assert.Equivalent(snapshot with{Seed=124},loaded.Value,strict:true);
        var backup=JsonSerializer.Deserialize<RosterSnapshot>(await File.ReadAllTextAsync(Path.Combine(store.Root,"configuration.json.bak")),JsonStore.Options)!;
        Assert.Equal(123,backup.Seed);Assert.Equal(I("B"),Assert.Single(backup.OpeningPositions.QueueDeferred[I("week")]).WorkerId);
        using var json=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(store.Root,"configuration.json")));Assert.Equal(1,json.RootElement.GetProperty("settings").GetProperty("schemaVersion").GetInt32());
    }
    [Theory] [InlineData(FileShare.Read)] [InlineData(FileShare.None)]
    public async Task LockRetriesFiveTimesAt100msAndPreservesPreviousBytes(FileShare share)
    {
        var store=new JsonStore(Root());await store.SaveAsync("settings.json",Own());var path=Path.Combine(store.Root,"settings.json");var original=await File.ReadAllBytesAsync(path);
        using(var locked=new FileStream(path,FileMode.Open,FileAccess.Read,share))
        {
            var watch=Stopwatch.StartNew();await Assert.ThrowsAsync<IOException>(()=>store.SaveAsync("settings.json",Own() with{SettingsVersion=2}));
            Assert.Equal(5,store.LastRetryCount);Assert.True(watch.ElapsedMilliseconds>=450);Assert.True(watch.ElapsedMilliseconds<5000);
            output.WriteLine($"LOCK share={share} retries={store.LastRetryCount} elapsedMs={watch.Elapsed.TotalMilliseconds:F3}");
        }
        Assert.Equal(original,await File.ReadAllBytesAsync(path));Assert.Empty(Directory.GetFiles(store.Root,"*.tmp"));
    }
    [Fact] public async Task ReleasedLockAllowsRetryCommitAndBackup()
    {
        var store=new JsonStore(Root());await store.SaveAsync("s.json",Own());var path=Path.Combine(store.Root,"s.json");
        var locked=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        var save=store.SaveAsync("s.json",Own() with{SettingsVersion=3});await Task.Delay(160);locked.Dispose();await save;
        Assert.InRange(store.LastRetryCount,1,5);Assert.Equal(3,(await store.LoadAsync<Settings>("s.json")).Value!.SettingsVersion);Assert.True(File.Exists(path+".bak"));
    }
    [Fact] public async Task CancelDuringLockPreservesTargetAndBackup()
    {
        var store=new JsonStore(Root());await store.SaveAsync("s.json",Own());await store.SaveAsync("s.json",Own() with{SettingsVersion=2});var path=Path.Combine(store.Root,"s.json");
        var before=await File.ReadAllBytesAsync(path);var backup=await File.ReadAllBytesAsync(path+".bak");
        using(var locked=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
        using(var ct=new CancellationTokenSource(150)) await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>store.SaveAsync("s.json",Own() with{SettingsVersion=3},ct.Token));
        Assert.Equal(before,await File.ReadAllBytesAsync(path));Assert.Equal(backup,await File.ReadAllBytesAsync(path+".bak"));Assert.Empty(Directory.GetFiles(store.Root,"*.tmp"));
    }
    [Fact] public async Task SerializationFailureCannotReplacePreviousDocument()
    {
        var store=new JsonStore(Root());await store.SaveAsync("s.json",Own());var path=Path.Combine(store.Root,"s.json");var before=await File.ReadAllBytesAsync(path);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>store.SaveAsync("s.json",new ThrowingValue()));
        Assert.Equal(before,await File.ReadAllBytesAsync(path));Assert.Empty(Directory.GetFiles(store.Root,"*.tmp"));
    }
    private sealed class ThrowingValue { public int Broken=>throw new InvalidOperationException("injected serialization failure"); }
    [Fact] public async Task ReplaceFailureAfterFlushPreservesTarget()
    {
        var store=new JsonStore(Root());await store.SaveAsync("s.json",Own());var path=Path.Combine(store.Root,"s.json");var original=await File.ReadAllBytesAsync(path);
        Directory.CreateDirectory(path+".bak");
        await Assert.ThrowsAnyAsync<Exception>(()=>store.SaveAsync("s.json",Own() with{SettingsVersion=2}));
        Assert.Equal(original,await File.ReadAllBytesAsync(path));Assert.Empty(Directory.GetFiles(store.Root,"*.tmp"));
    }
    [Theory] [InlineData(2)] [InlineData(999)]
    public async Task HigherSchemaReadOnlyAlsoProtectsSaveFromAnotherInstance(int version)
    {
        var store=new JsonStore(Root());Directory.CreateDirectory(store.Root);var path=Path.Combine(store.Root,"s.json");await File.WriteAllTextAsync(path,$"{{\"schemaVersion\":{version},\"futureField\":\"preserve\"}}");var bytes=await File.ReadAllBytesAsync(path);
        var result=await store.LoadAsync<Settings>("s.json");Assert.True(result.ReadOnly);Assert.Contains("읽기 전용",result.Message,StringComparison.Ordinal);
        await Assert.ThrowsAsync<InvalidOperationException>(()=>store.SaveAsync("s.json",Own()));
        await Assert.ThrowsAsync<InvalidOperationException>(()=>new JsonStore(store.Root).SaveAsync("s.json",Own()));Assert.Equal(bytes,await File.ReadAllBytesAsync(path));
    }
    [Fact] public async Task CorruptDocumentIsPreservedWithBackupNotice()
    {
        var store=new JsonStore(Root());await store.SaveAsync("s.json",Own());await store.SaveAsync("s.json",Own());var path=Path.Combine(store.Root,"s.json");await File.WriteAllTextAsync(path,"broken");
        var read=await store.LoadAsync<Settings>("s.json");Assert.True(read.ReadOnly);Assert.True(read.BackupAvailable);Assert.Equal("broken",await File.ReadAllTextAsync(path));
    }
    [Fact] public async Task MigrationEntryRejectsUnknownOldFormatAndPathTraversal()
    {
        using var doc=JsonDocument.Parse("{\"schemaVersion\":0}");Assert.Throws<JsonException>(()=>SchemaMigrator.Migrate(doc.RootElement));
        await Assert.ThrowsAsync<ArgumentException>(()=>new JsonStore(Root()).SaveAsync("../outside.json",Own()));
    }
}
