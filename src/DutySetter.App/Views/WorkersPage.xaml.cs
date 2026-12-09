using System.Windows;
using DutySetter.Domain.Model;
using DutySetter.App.ViewModels;
namespace DutySetter.App.Views;
public partial class WorkersPage : SettingsPage
{
    public WorkersPage(SettingsViewModel vm) { Vm = vm; InitializeComponent(); Refresh(); }
    protected override void Render()
    {
        Begin("명단", "등록 근무자는 최대 30명입니다. 같은 이름은 번호로 구분합니다. 입사·퇴사 당일은 근무 가능한 날입니다.");
        Worker? selected = null;
        var name = Text("WorkerName"); var start = Date("EmploymentStart"); var end = Date("EmploymentEnd"); var leave = Text("UnavailableDates");
        List("WorkerList", Vm.Current.Workers.Where(w => !w.Archived).OrderBy(w => w.DisplayOrder), w => $"{w.DisplayOrder + 1}. {w.Name}   {w.EmploymentStart} ~ {w.EmploymentEnd}", w => { selected = w; name.Text = w.Name; start.SelectedDate = w.EmploymentStart?.ToDateTime(TimeOnly.MinValue); end.SelectedDate = w.EmploymentEnd?.ToDateTime(TimeOnly.MinValue); leave.Text = string.Join(", ", w.UnavailableDates); });
        Row(Field("이름", name), Field("입사일 (선택)", start), Field("퇴사일 (선택)", end));
        Row(Field("근무 불가일 (예: 2026-12-02, 2026-12-09)", leave));
        Row(Button("NewWorker", "새 사람", () => { selected = null; name.Clear(); leave.Clear(); start.SelectedDate = end.SelectedDate = null; name.Focus(); }),
            Button("ApplyWorker", "명단에 반영", () => Apply(() => {
                var worker = new Worker(selected?.Id ?? Guid.NewGuid().ToString(), name.Text, selected?.DisplayOrder ?? Vm.Current.Workers.Count, false,
                    leave.Text.Split([',', ';', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(DateOnly.Parse).ToArray(), Value(start), Value(end));
                return Vm.Change(Vm.Current with { Workers = Vm.Current.Workers.Where(w => w.Id != worker.Id).Append(worker).ToArray() });
            })),
            Button("ArchiveWorker", "선택한 사람 보관", () => { if (selected is not null && MessageBox.Show("순번·가능자·관계·보류에서 이 사람의 참조를 제거합니다. 과거 확정 기록은 유지됩니다. 보관할까요?", "보관 영향 확인", MessageBoxButton.OKCancel) == MessageBoxResult.OK) Apply(() => Vm.ArchiveWorker(selected.Id)); }),
            Button("WorkerUp", "위로", () => Move(-1)), Button("WorkerDown", "아래로", () => Move(1)));
        if (Vm.Current.Workers.Where(w => !w.Archived).GroupBy(w => w.Name).Any(g => g.Count() > 1)) Note("같은 이름이 있습니다. 이름 옆 번호로 구분하세요.");
        void Move(int delta)
        {
            var all = Vm.Current.Workers.OrderBy(w => w.DisplayOrder).ToList(); int index = all.FindIndex(w => w.Id == selected?.Id);
            if (index < 0 || index + delta < 0 || index + delta >= all.Count) return;
            (all[index], all[index + delta]) = (all[index + delta], all[index]);
            Apply(() => Vm.Change(Vm.Current with { Workers = all.Select((w, i) => w with { DisplayOrder = i }).ToArray() }));
        }
    }
}
