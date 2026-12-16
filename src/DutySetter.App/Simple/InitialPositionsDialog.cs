using System.Windows;
using System.Windows.Controls;
using DutySetter.App.Views;
using DutySetter.Domain.Model;
namespace DutySetter.App.Simple;

public static class InitialPositionsDialog
{
    public static async Task<StartPositions?> OpenAsync(Window owner,Settings settings,StartPositions opening,IReadOnlySet<string>? changed=null)
    {
        var body=new StackPanel();body.Children.Add(FlowUi.Id(SimpleUi.Text("교대·묶음별로 처음 근무할 사람을 선택하세요.",13),"InitialDescription"));
        var choices=new Dictionary<string,ComboBox>();
        foreach(var track in settings.Tracks.Where(t=>t.Form==TrackForm.Queue))
        {
            var people=track.QueueWorkerIds.Select(id=>settings.Workers.FirstOrDefault(w=>w.Id==id)).OfType<Worker>();
            var choice=FlowUi.Choice("InitialNext_"+track.Id,people.Select(w=>(w.Id,w.Name)),opening.QueueNext.GetValueOrDefault(track.Id));choice.MinWidth=220;choice.IsEnabled=changed is null||changed.Contains(track.Id);choices[track.Id]=choice;body.Children.Add(SimpleUi.Label(track.Name,choice));
        }
        StartPositions? selected=null;
        var saved=await AppModal.EditorAsync(owner,changed is null?"첫 근무표 시작 기준":"근무 조건이 바뀌었습니다. 교대별 시작 사람을 정해 주세요",body,"SaveInitialPositions","기준 저장하고 만들기",()=>{var next=opening.QueueNext.ToDictionary(p=>p.Key,p=>p.Value);foreach(var pair in choices)next[pair.Key]=FlowUi.Value(pair.Value)??throw new ArgumentException("각 교대의 첫 순서 사람을 골라 주세요.");selected=opening with {QueueNext=next};return true;});
        return saved?selected:null;
    }
}
