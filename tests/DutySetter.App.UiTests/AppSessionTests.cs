using DutySetter.App.ViewModels;
using DutySetter.Storage;
using System.Windows.Controls;

namespace DutySetter.App.UiTests;

public class AppSessionTests
{
    [Fact] public Task IncompleteVersionOneFileDoesNotCrashOrOverwrite()=>UiThread.Run(async()=>{
        var root=UiThread.Root();Directory.CreateDirectory(root);var path=Path.Combine(root,"configuration.json");const string partial="{\"settings\":{\"schemaVersion\":1}}";await File.WriteAllTextAsync(path,partial);
        var vm=new SettingsViewModel(root);await vm.LoadAsync();Assert.True(vm.ReadOnly);Assert.False(await vm.SaveAsync());Assert.Equal(partial,await File.ReadAllTextAsync(path));
    });
    [Fact] public Task AC1_ActualWorkerControlsRenameArchiveAndKoreanPathRestart()=>UiThread.Run(async()=>{
        var root=UiThread.Root();var window=new MainWindow(root,false);window.Navigate("Workers");
        foreach(var name in new[]{"김하늘","박지훈","이서연"}){UiThread.Find<TextBox>(window,"WorkerName").Text=name;UiThread.Click(window,"ApplyWorker");}
        Assert.Equal(3,window.Session.Current.Workers.Count);
        var list=UiThread.Find<ListBox>(window,"WorkerList");list.SelectedIndex=1;
        UiThread.Find<TextBox>(window,"WorkerName").Text="박지훈수정";UiThread.Click(window,"ApplyWorker");
        var original=window.Session.Current;
        // Archive command is below the confirmation boundary; confirmed snapshots are independent files.
        var store=new JsonStore(root);await store.SaveAsync("confirmed/2026-12.json",Confirm(original,new RosterView([Cell(1) with {WorkerId=original.Workers[0].Id}])));
        Assert.True(window.Session.ArchiveWorker(original.Workers[0].Id));Assert.True(await window.Session.SaveAsync());
        var restarted=new SettingsViewModel(root);await restarted.LoadAsync();Assert.Equal(new[]{"박지훈수정","이서연"},restarted.Current.Workers.Where(w=>!w.Archived).OrderBy(w=>w.DisplayOrder).Select(w=>w.Name));
        var confirmed=(await store.LoadAsync<ConfirmedRoster>("confirmed/2026-12.json")).Value!;Assert.Equal("김하늘",confirmed.Snapshot.Settings.Workers[0].Name);
        window.Navigate("Policy");Assert.NotNull(UiThread.Find<ComboBox>(window,"ScheduleMode"));window.Close();
    });
    [Fact] public Task HigherSchemaDisablesSettingsAndPreservesOriginal()=>UiThread.Run(async()=>{
        var root=UiThread.Root();Directory.CreateDirectory(root);var path=Path.Combine(root,"configuration.json");await File.WriteAllTextAsync(path,"{\"settings\":{\"schemaVersion\":5},\"future\":true}");var before=await File.ReadAllBytesAsync(path);
        var window=new MainWindow(root,false);await window.Session.LoadAsync();window.Navigate("Workers");Assert.True(window.Session.ReadOnly);Assert.False(UiThread.Find<Button>(window,"SaveSettings").IsEnabled);Assert.False(await window.Session.SaveAsync());Assert.Equal(before,await File.ReadAllBytesAsync(path));window.Close();
    });
    [Fact] public Task SaveFailureRetainsPendingEditsAndPreviousFile()=>UiThread.Run(async()=>{
        var vm=new SettingsViewModel(UiThread.Root());Assert.True(await vm.SaveAsync());var path=Path.Combine(vm.Root,"configuration.json");var before=await File.ReadAllBytesAsync(path);
        Assert.True(vm.Change(vm.Current with{WeekStart=DayOfWeek.Monday}));
        using(var locked=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){Assert.False(await vm.SaveAsync());Assert.True(vm.Dirty);Assert.Contains("직전",vm.Message,StringComparison.Ordinal);}
        Assert.Equal(before,await File.ReadAllBytesAsync(path));Assert.True(await vm.SaveAsync());
    });
}
