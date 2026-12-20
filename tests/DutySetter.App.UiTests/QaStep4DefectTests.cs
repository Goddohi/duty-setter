using System.Windows.Controls;
using DutySetter.App.ViewModels;
using DutySetter.App.Views;

namespace DutySetter.App.UiTests;

public class QaStep4DefectTests
{
    private static SettingsViewModel Configured(string root)
    {var vm=new SettingsViewModel(root);Assert.True(vm.Change(Own()));foreach(var t in vm.Current.Tracks.ToArray())Assert.True(vm.PutTrack(t,t.QueueWorkerIds[0]));return vm;}
    [Fact] public Task LoseTurnThenReturnFirstBeforeSavePreservesDeferredTurn()=>UiThread.Run(async()=>{
        var vm=Configured(UiThread.Root());var track=vm.Current.Tracks.Single(t=>t.Id==I("week")) with{LeaveTurnPolicy=LeaveTurnPolicy.ReturnFirst};Assert.True(vm.PutTrack(track,I("C")));
        Assert.True(vm.Change(vm.Current,vm.Positions with{QueueDeferred=new Dictionary<string,IReadOnlyList<DeferredTurn>>{{track.Id,[new(I("B"),D(2),1)]}}}));Assert.True(await vm.SaveAsync());
        Assert.True(vm.PutTrack(track with{LeaveTurnPolicy=LeaveTurnPolicy.LoseTurn},I("C")));Assert.True(vm.PutTrack(track,I("C")));Assert.True(await vm.SaveAsync());
        var reload=new SettingsViewModel(vm.Root);await reload.LoadAsync();Assert.Equal(new DeferredTurn(I("B"),D(2),1),Assert.Single(reload.Positions.QueueDeferred[track.Id]));
    });
    [Fact] public Task T24_ArchiveNextCChoosesOldSuccessorDNotFirstA()=>UiThread.Run(async()=>{
        var vm=Configured(UiThread.Root());var track=vm.Current.Tracks.Single(t=>t.Id==I("week"));Assert.True(vm.PutTrack(track,I("C")));Assert.True(await vm.SaveAsync());
        Assert.True(vm.ArchiveWorker(I("C")));Assert.Equal(I("D"),vm.Positions.QueueNext[track.Id]);Assert.True(await vm.SaveAsync());
        var reload=new SettingsViewModel(vm.Root);await reload.LoadAsync();Assert.Equal(I("D"),reload.Positions.QueueNext[track.Id]);
    });

}
