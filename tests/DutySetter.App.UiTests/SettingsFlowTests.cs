using System.Windows.Controls;
using DutySetter.App.ViewModels;
using DutySetter.App.Views;
using DutySetter.Domain.Calendar;
using DutySetter.Domain.Holidays;

namespace DutySetter.App.UiTests;

public class SettingsFlowTests
{
    [Fact] public Task T01_T32_CountNameBoundsArchiveAndDuplicateNameIds()=>UiThread.Run(async()=>{
        var vm=new SettingsViewModel(UiThread.Root());var workers=Enumerable.Range(0,30).Select(i=>Worker("사람"+i) with{DisplayOrder=i}).ToArray();
        Assert.True(vm.Change(vm.Current with{Workers=workers}));Assert.False(vm.Change(vm.Current with{Workers=workers.Append(Worker("31번째")).ToArray()}));
        Assert.True(vm.ArchiveWorker(workers[0].Id));Assert.True(vm.Change(vm.Current with{Workers=vm.Current.Workers.Append(Worker("사람1") with {Id=Guid.NewGuid().ToString()}).ToArray()}));
        Assert.False(vm.Change(vm.Current with{Workers=vm.Current.Workers.Select((w,i)=>i==1?w with{Name=new string('한',51)}:w).ToArray()}));
        Assert.True(vm.Change(vm.Current with{Workers=vm.Current.Workers.Select((w,i)=>i==1?w with{Name=new string('한',50)}:w).ToArray()}));Assert.True(await vm.SaveAsync());
        var again=new SettingsViewModel(vm.Root);await again.LoadAsync();Assert.Equal(30,again.Current.Workers.Count(w=>!w.Archived));
    });
    [Fact] public Task T08_T24_QueueCountOrderPointerAndLoseTurnClearLiveDebt()=>UiThread.Run(async()=>{
        var vm=new SettingsViewModel(UiThread.Root());var s=Own();Assert.True(vm.Change(s));Assert.True(vm.PutTrack(s.Tracks[0],I("C")));Assert.True(vm.PutTrack(s.Tracks[1],I("D")));
        var t=s.Tracks[0] with{QueueWorkerIds=new[]{"C","A","B","D","E"}.Select(I).ToArray(),PeoplePerDay=2,LeaveTurnPolicy=LeaveTurnPolicy.ReturnFirst};Assert.True(vm.PutTrack(t,I("C")));
        Assert.True(vm.Change(vm.Current,vm.Positions with{QueueDeferred=new Dictionary<string,IReadOnlyList<DeferredTurn>>{{t.Id,[new(I("B"),D(2),1)]}}}));Assert.True(await vm.SaveAsync());
        var restarted=new SettingsViewModel(vm.Root);await restarted.LoadAsync();Assert.Equal(I("C"),restarted.Positions.QueueNext[t.Id]);Assert.Equal(2,restarted.Current.Tracks.Single(x=>x.Id==t.Id).PeoplePerDay);Assert.Single(restarted.Positions.QueueDeferred[t.Id]);
        Assert.True(restarted.PutTrack(t with{LeaveTurnPolicy=LeaveTurnPolicy.LoseTurn},I("C")));Assert.Single(restarted.Positions.QueueDeferred[t.Id]);Assert.True(await restarted.SaveAsync());Assert.Empty(restarted.Positions.QueueDeferred[t.Id]);var lost=new SettingsViewModel(vm.Root);await lost.LoadAsync();Assert.Empty(lost.Positions.QueueDeferred[t.Id]);
    });
    [Fact] public Task AC3_T14_PatternPhasesPersistAndAdjacentSameStepsRejected()=>UiThread.Run(async()=>{
        var vm=new SettingsViewModel(UiThread.Root());Assert.True(vm.Change(Pattern()));var t=vm.Current.Tracks[0];
        Assert.True(vm.PutTrack(t,null,new Dictionary<string,TrackPosition>{{I("A"),new(0,1)},{I("B"),new(1,1)},{I("C"),new(2,1)},{I("D"),new(3,1)}}));Assert.True(await vm.SaveAsync());
        var again=new SettingsViewModel(vm.Root);await again.LoadAsync();Assert.Equal(new TrackPosition(1,1),again.Positions.Map[I("B")][t.Id]);
        Assert.False(vm.PutTrack(t with{Steps=[new(I("morning"),1),new(I("morning"),1)]},null));
    });

}
