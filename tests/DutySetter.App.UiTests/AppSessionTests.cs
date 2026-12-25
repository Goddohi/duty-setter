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
    [Fact] public Task SaveFailureRetainsPendingEditsAndPreviousFile()=>UiThread.Run(async()=>{
        var vm=new SettingsViewModel(UiThread.Root());Assert.True(await vm.SaveAsync());var path=Path.Combine(vm.Root,"configuration.json");var before=await File.ReadAllBytesAsync(path);
        Assert.True(vm.Change(vm.Current with{WeekStart=DayOfWeek.Monday}));
        using(var locked=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){Assert.False(await vm.SaveAsync());Assert.True(vm.Dirty);Assert.Contains("직전",vm.Message,StringComparison.Ordinal);}
        Assert.Equal(before,await File.ReadAllBytesAsync(path));Assert.True(await vm.SaveAsync());
    });
}
