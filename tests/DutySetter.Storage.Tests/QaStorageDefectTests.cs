using System.Diagnostics;
using System.Text.Json;
using DutySetter.Storage;

namespace DutySetter.Storage.Tests;

public class QaStorageDefectTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static string Root()=>Path.Combine(Path.GetTempPath(),"근무표-저장경쟁",Guid.NewGuid().ToString("N"));
    [Fact] public async Task WaitingOldWriterRechecksVersionAfterFutureWriterCommits()
    {
        var root=Root();await new JsonStore(root).SaveAsync("s.json",Own());
        var observed=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);var release=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var future=new JsonStore(root){AfterVersionReadAsync=()=>{observed.TrySetResult();return release.Task;}};
        var futureSave=future.SaveAsync("s.json",Own() with{SchemaVersion=2,SettingsVersion=99});await observed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var olderSave=new JsonStore(root).SaveAsync("s.json",Own() with{SettingsVersion=2});try{await Task.WhenAny(olderSave,Task.Delay(150));}finally{release.TrySetResult();}
        await futureSave;await Assert.ThrowsAsync<InvalidOperationException>(()=>olderSave);
        using var json=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(root,"s.json")));Assert.Equal(2,json.RootElement.GetProperty("schemaVersion").GetInt32());
    }
    [Fact] public async Task HigherVersionWriterCannotBeOverwrittenBetweenVersionReadAndReplace()
    {
        // Plan Step4/T31: a higher schema file must never be overwritten by the older app.
        var root=Root();await new JsonStore(root).SaveAsync("s.json",Own());
        var observed=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var older=new JsonStore(root){AfterVersionReadAsync=()=>{observed.TrySetResult();return release.Task;}};
        var oldSave=older.SaveAsync("s.json",Own() with{SettingsVersion=2});await observed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var newSave=new JsonStore(root).SaveAsync("s.json",Own() with{SchemaVersion=2,SettingsVersion=99});
        try{await Task.WhenAny(newSave,Task.Delay(200));}finally{release.TrySetResult();}
        await Task.WhenAll(oldSave,newSave);
        using var doc=JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(root,"s.json")));
        Assert.Equal(2,doc.RootElement.GetProperty("schemaVersion").GetInt32());
        Assert.Equal(99,doc.RootElement.GetProperty("settingsVersion").GetInt32());
    }
    [Fact] public async Task TemporaryReadLockRetriesAndRecoversWithoutReadOnlyState()
    {
        var root=Root();var store=new JsonStore(root);await store.SaveAsync("s.json",Own());
        var locked=new FileStream(Path.Combine(root,"s.json"),FileMode.Open,FileAccess.Read,FileShare.None);
        var read=store.LoadAsync<Settings>("s.json");await Task.Delay(150);locked.Dispose();var result=await read;
        Assert.False(result.ReadOnly);Assert.NotNull(result.Value);Assert.InRange(store.LastReadRetryCount,1,5);output.WriteLine($"READ-RECOVER retries={store.LastReadRetryCount}");await store.SaveAsync("s.json",Own() with{SettingsVersion=2});
    }
    [Fact] public async Task ExhaustedReadLockWaitsFiveIntervalsThenSuccessfulReloadClearsReadOnly()
    {
        var root=Root();var store=new JsonStore(root);await store.SaveAsync("s.json",Own());
        var watch=Stopwatch.StartNew();
        using(var locked=new FileStream(Path.Combine(root,"s.json"),FileMode.Open,FileAccess.Read,FileShare.None))Assert.True((await store.LoadAsync<Settings>("s.json")).ReadOnly);
        Assert.Equal(5,store.LastReadRetryCount);output.WriteLine($"READ-EXHAUST retries={store.LastReadRetryCount} elapsedMs={watch.Elapsed.TotalMilliseconds:F3}");
        Assert.True(watch.ElapsedMilliseconds>=450,$"Only {watch.ElapsedMilliseconds}ms elapsed; expected 100ms × 5 retries.");
        Assert.False((await store.LoadAsync<Settings>("s.json")).ReadOnly);
        await store.SaveAsync("s.json",Own() with{SettingsVersion=3});
    }
    [Fact] public async Task NormalReloadClearsEarlierFailureReadOnlyCache()
    {
        var root=Root();var store=new JsonStore(root);await store.SaveAsync("s.json",Own());
        using(var locked=new FileStream(Path.Combine(root,"s.json"),FileMode.Open,FileAccess.Read,FileShare.None))Assert.True((await store.LoadAsync<Settings>("s.json")).ReadOnly);
        Assert.False((await store.LoadAsync<Settings>("s.json")).ReadOnly);
        await store.SaveAsync("s.json",Own());
    }
}
