using System.Globalization;
using System.Windows.Controls;
using DutySetter.App.ViewModels;
using DutySetter.Domain.Model;

namespace DutySetter.App.Views;

public partial class StartPositionForm : UserControl
{
    public StartPositionForm(RosterViewModel vm, Settings settings)
    {
        InitializeComponent(); Body.Children.Add(FlowUi.Text("다음 차례·보류 목록 확인", 18));
        foreach (var issue in (vm.Recovery?.Issues ?? []).Concat(vm.Recovery?.Notes ?? [])) Body.Children.Add(FlowUi.Text(issue.MessageKo));
        var pointers = new Dictionary<string, ComboBox>();
        var patterns = new Dictionary<(string Worker, string Track), (ComboBox Step, TextBox Day)>();
        var deferred = new Dictionary<string, List<(DeferredTurn Turn, CheckBox Keep)>>();
        var positions = vm.Positions;
        if (positions is null) return;
        foreach (var track in settings.Tracks.Where(t => t.Form == TrackForm.Queue && settings.Mode == ScheduleMode.Sequential))
        {
            Body.Children.Add(FlowUi.Text(track.Name + " · 일반 다음 차례"));
            var pointer = FlowUi.Choice("QueueNext_" + track.Id, track.QueueWorkerIds.Select(id => (id, settings.Workers.First(w => w.Id == id).Name)), positions.QueueNext.GetValueOrDefault(track.Id));
            pointers[track.Id] = pointer; Body.Children.Add(pointer);
            var list = new List<(DeferredTurn, CheckBox)>(); deferred[track.Id] = list;
            foreach (var turn in positions.QueueDeferred.GetValueOrDefault(track.Id) ?? [])
            {
                var check = FlowUi.Id(new CheckBox { Content = $"보류 유지: {settings.Workers.FirstOrDefault(w => w.Id == turn.WorkerId)?.Name ?? turn.WorkerId} · {turn.FirstSkippedDate:yyyy-MM-dd}", IsChecked = true, Margin = new(0, 0, 0, 8) }, "Deferred_" + track.Id + "_" + turn.WorkerId);
                Body.Children.Add(check); list.Add((turn, check));
            }
            if (list.Count == 0) Body.Children.Add(FlowUi.Text("보류 없음"));
        }
        foreach (var person in positions.Map)
            foreach (var entry in person.Value)
            {
                var track = settings.Tracks.First(t => t.Id == entry.Key);
                Body.Children.Add(FlowUi.Text($"{settings.Workers.First(w => w.Id == person.Key).Name} · {track.Name}"));
                var step = FlowUi.Choice("PositionStep_" + person.Key + "_" + track.Id, track.Steps.Select((s, i) => (i.ToString(CultureInfo.InvariantCulture), $"{i + 1}: {settings.ShiftTypes.FirstOrDefault(t => t.Id == s.ShiftTypeId)?.Name ?? "휴무"} {s.Days}일")), entry.Value.StepIndex.ToString(CultureInfo.InvariantCulture));
                var day = FlowUi.Id(new TextBox { Text = entry.Value.DayInStep.ToString(CultureInfo.InvariantCulture), MinWidth = 75, Margin = new(0, 0, 8, 8) }, "PositionDay_" + person.Key + "_" + track.Id);
                var row = new WrapPanel(); row.Children.Add(step); row.Children.Add(day); Body.Children.Add(row); patterns[(person.Key, track.Id)] = (step, day);
            }
        if (pointers.Count + patterns.Count == 0) Body.Children.Add(FlowUi.Text("이 방식에는 시작 위치 입력이 없습니다."));
        Body.Children.Add(FlowUi.Button("ConfirmPositions", "이 시작 상태 사용", () => {
            var map = positions.Map.ToDictionary(p => p.Key, p => (IReadOnlyDictionary<string, TrackPosition>)p.Value.ToDictionary(x => x.Key, x => x.Value));
            foreach (var (key, value) in patterns)
            {
                if (!int.TryParse(value.Day.Text, out var day)) { vm.Inform("시작 일차를 정수로 입력해 주세요."); return; }
                ((Dictionary<string, TrackPosition>)map[key.Worker])[key.Track] = new(int.Parse(FlowUi.Value(value.Step)!, CultureInfo.InvariantCulture), day);
            }
            vm.AcceptPositions(new(map, pointers.ToDictionary(p => p.Key, p => FlowUi.Value(p.Value)!),
                deferred.ToDictionary(p => p.Key, p => (IReadOnlyList<DeferredTurn>)p.Value.Where(t => t.Keep.IsChecked == true).Select(t => t.Turn).ToArray())));
        }));
    }
}
