using DutySetter.App.ViewModels;
using System.Windows;
using System.Windows.Controls;
using DutySetter.Domain.Model;

namespace DutySetter.App.Views;

public class TrackEditorPage : SettingsPage
{
    protected bool Pattern;
    protected override void Render()
    {
        Begin(Pattern ? "근무·휴무 패턴" : "명단·순번", Pattern ? "근무 종류와 연속 일수를 순서대로 추가하세요. 각 사람의 시작 단계와 일차를 고릅니다." : "트랙별 명단과 다음 사람은 독립입니다. 순서를 바꿔도 다음 사람은 유지됩니다. 차례 잃음으로 저장하면 보류를 삭제합니다.");
        PatternTrack? selected = null;
        var name = Text("TrackName", Pattern ? "교대 순번" : "평일 순번");
        var shift = Choice("QueueShift", Shifts); var people = Text("PeoplePerDay", "1");
        var policy = Choice("LeaveTurnPolicy", [("LoseTurn", "차례 잃음"), ("ReturnFirst", "복귀 우선")], "LoseTurn");
        var next = Choice("QueueNext", Workers);
        var days = Enum.GetValues<DayClass>().ToDictionary(d => d, d => Check("TrackDay_" + d, Day(d), d == DayClass.Weekday));
        var members = Id(new ListBox { MaxHeight = 240, MinHeight = 80, Margin = new(0, 8, 0, 12) }, "TrackMembers");
        var steps = new List<PatternStep>(); var phase = new Dictionary<string, (TextBox Step, TextBox Day)>();
        Func<IReadOnlyList<PatternStep>> readSteps = () => steps;
        void FillMembers(IReadOnlyList<string>? ids = null)
        {
            members.Items.Clear(); phase.Clear();
            foreach (var id in (ids ?? []).Concat(Workers.Select(w => w.Id)).Distinct())
            {
                var option = Workers.FirstOrDefault(w => w.Id == id); if (option.Id is null) continue;
                var row = new StackPanel { Orientation = Orientation.Horizontal }; var check = Check("Member_" + id, option.Name, ids?.Contains(id) ?? true); row.Children.Add(check);
                if (Pattern)
                {
                    var position = Vm.Positions.Map.GetValueOrDefault(id)?.GetValueOrDefault(selected?.Id ?? "") ?? new(0, 1);
                    var a = Text("PhaseStep_" + id, (position.StepIndex + 1).ToString()); a.MinWidth = 45; a.Width = 60;
                    var b = Text("PhaseDay_" + id, position.DayInStep.ToString()); b.MinWidth = 45; b.Width = 60;
                    row.Children.Add(new TextBlock { Text = "시작 단계", VerticalAlignment = VerticalAlignment.Center }); row.Children.Add(a);
                    row.Children.Add(new TextBlock { Text = "일차", VerticalAlignment = VerticalAlignment.Center }); row.Children.Add(b); phase[id] = (a, b);
                }
                members.Items.Add(new ListBoxItem { Content = row, Tag = (id, check) });
            }
        }
        var stepList = Id(new ListBox { MinHeight = 70, MaxHeight = 180, Margin = new(0, 8, 0, 12) }, "PatternSteps");
        void ShowSteps() { stepList.Items.Clear(); foreach (var s in steps) stepList.Items.Add($"{stepList.Items.Count + 1}. {(s.ShiftTypeId is null ? "휴무" : Vm.Current.ShiftTypes.FirstOrDefault(t => t.Id == s.ShiftTypeId)?.Name)} · {s.Days}일"); }
        List("TrackList", Vm.Current.Tracks.Where(t => (t.Form == TrackForm.Pattern) == Pattern), t => $"{t.Name} · {string.Join('/', t.DayClasses.Select(Day))} · {(Pattern ? t.PatternWorkerIds.Count : t.QueueWorkerIds.Count)}명", t => {
            selected = t; name.Text = t.Name; shift.SelectedValue = t.QueueShiftTypeId; people.Text = t.PeoplePerDay.ToString(); policy.SelectedValue = t.LeaveTurnPolicy.ToString();
            next.SelectedValue = Vm.Positions.QueueNext.GetValueOrDefault(t.Id); foreach (var p in days) p.Value.IsChecked = t.DayClasses.Contains(p.Key);
            FillMembers(Pattern ? t.PatternWorkerIds : t.QueueWorkerIds); steps = t.Steps.ToList(); ShowSteps();
        });
        Row(Field("순번 이름", name)); Row(days.Values.ToArray());
        Note("참여자를 체크하세요. 대기열은 위에서 아래로 진행합니다. 위/아래 버튼은 선택한 행의 순서를 바꿉니다.");
        FillMembers(); Body.Children.Add(members);
        void Move(int delta) { int i = members.SelectedIndex; if (i < 0 || i + delta < 0 || i + delta >= members.Items.Count) return; var item = members.Items[i]; members.Items.RemoveAt(i); members.Items.Insert(i + delta, item); members.SelectedIndex = i + delta; }
        if (!Pattern) Row(Button("QueueUp", "위로", () => Move(-1)), Button("QueueDown", "아래로", () => Move(1)), Field("다음 차례", next));
        if (Pattern)
        {
            Body.Children.Add(stepList);
            var type = Choice("StepShift", Shifts.Prepend(("off", "휴무"))); var count = Text("StepDays", "2");
            bool stepChanged = false;
            count.TextChanged += (_, _) => { if (!LoadingInputs) stepChanged = true; };
            type.SelectionChanged += (_, _) => { if (!LoadingInputs) stepChanged = true; };
            readSteps = () => { var result=steps.ToList(); if(stepChanged){var step=new PatternStep(Value(type)=="off"?null:Value(type),Int(count));if(stepList.SelectedIndex>=0)result[stepList.SelectedIndex]=step;else result.Add(step);}return result; };
            stepList.SelectionChanged += (_, _) => LoadSelection(() => { int i=stepList.SelectedIndex; if(i>=0&&i<steps.Count){type.SelectedValue=steps[i].ShiftTypeId??"off";count.Text=steps[i].Days.ToString();stepChanged=false;} });
            Row(Field("단계 근무 종류", type), Field("연속 일수", count), Button("AddStep", "단계 추가", () => { steps.Add(new(Value(type) == "off" ? null : Value(type), Int(count))); ShowSteps(); stepChanged=false; }),
                Button("UpdateStep", "선택 단계 반영", () => { int i=stepList.SelectedIndex; if(i>=0){steps[i]=new(Value(type)=="off"?null:Value(type),Int(count));ShowSteps();stepList.SelectedIndex=i;} }),
                Button("RemoveStep", "선택 단계 제거", () => { int i = stepList.SelectedIndex; if (i >= 0) { steps.RemoveAt(i); ShowSteps(); stepChanged=false; } }),
                Button("StepUp", "단계 위로", () => { int i = stepList.SelectedIndex; if (i > 0) { (steps[i], steps[i - 1]) = (steps[i - 1], steps[i]); ShowSteps(); stepList.SelectedIndex = i - 1; } }));
        }
        else Row(Field("근무 종류", shift), Field("하루 인원", people), Field("필수 휴가 차례", policy));
        Row(Button("NewTrack", "새 순번", Refresh), Button("ApplyTrack", "순번에 반영", () => Apply(() => {
            var ids = members.Items.Cast<ListBoxItem>().Select(x => ((string Id, CheckBox Check))x.Tag).Where(x => x.Check.IsChecked == true).Select(x => x.Id).ToArray();
            var proposedSteps=Pattern?readSteps():[];
            var track = new PatternTrack(selected?.Id ?? Guid.NewGuid().ToString(), name.Text, days.Where(p => p.Value.IsChecked == true).Select(p => p.Key).ToArray(), Pattern ? TrackForm.Pattern : TrackForm.Queue,
                proposedSteps, Pattern ? ids : [], Pattern ? [] : ids, Pattern ? null : Value(shift), Pattern ? 1 : Int(people), Value(policy) == "ReturnFirst" ? LeaveTurnPolicy.ReturnFirst : LeaveTurnPolicy.LoseTurn);
            if (string.IsNullOrWhiteSpace(track.Name)) { Vm.Inform("순번 이름을 입력해 주세요."); return false; }
            if (!Pattern && selected is null && !ids.Contains(Value(next))) { Vm.Inform("참여자 목록 안의 다음 차례를 골라 주세요."); return false; }
            var positions = Pattern ? ids.ToDictionary(id => id, id => new TrackPosition(Int(phase[id].Step) - 1, Int(phase[id].Day))) : null;
            if (Pattern && positions!.Values.Any(p => p.StepIndex < 0 || p.StepIndex >= proposedSteps.Count || p.DayInStep < 1 || p.DayInStep > proposedSteps[p.StepIndex].Days)) { Vm.Inform("시작 단계와 일차가 단계 길이 안에 있는지 확인해 주세요."); return false; }
            return Vm.PutTrack(track, Value(next), positions);
        })), Button("DeleteTrack", "선택 순번 삭제", () => {
            if (selected is null) return;
            if (Vm.Current.DateExceptions.Any(e => e.TrackIds.Contains(selected.Id)) || Vm.Current.Rules.Any(r => r.Params is DailyStaffingParams d && d.Demands.Any(x => x.TrackId == selected.Id))) { Vm.Inform("날짜 예외 또는 필요 인원에서 순번 참조를 먼저 제거하세요."); return; }
            Apply(() => { var remaining = Vm.Current.Tracks.Where(t => t.Id != selected.Id).ToArray(); return Vm.Change(Vm.Current with { Tracks = remaining }, SettingsViewModel.CleanPositions(remaining, Vm.Positions)); });
        }));
    }
}
