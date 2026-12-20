using System.Windows.Controls;
using DutySetter.App.ViewModels;
using DutySetter.App.Views;
using DutySetter.Domain.Model;
namespace DutySetter.App.Controls;
public partial class CellEditorPopup : UserControl
{
    public CellEditorPopup(RosterViewModel vm, DateOnly date, RosterCell? cell)
    {
        InitializeComponent(); FlowUi.Id(this, "CellEditor");
        Body.Children.Add(FlowUi.Text($"{date:yyyy년 M월 d일} 수정", 18));
        if (vm.Draft is null) return;
        var s = vm.Draft.Snapshot.Settings;
        var before = cell is not null && vm.Draft.Cells.Contains(cell) ? cell : null;
        var worker = FlowUi.Choice("EditWorker", s.Workers.Where(w => !w.Archived || w.Id == cell?.WorkerId).Select(w => (w.Id, $"{w.Name} ({w.DisplayOrder + 1})")), cell?.WorkerId);
        var shift = FlowUi.Choice("EditShift", s.ShiftTypes.Where(t => !t.Archived || t.Id == cell?.ShiftTypeId).Select(t => (t.Id, t.Name)), cell?.ShiftTypeId);
        var track = FlowUi.Choice("EditTrack", new[] { ("none", "트랙 없음") }.Concat(s.Tracks.Select(t => (t.Id, t.Name))), cell?.TrackId ?? "none");
        Body.Children.Add(FlowUi.Text("담당자")); Body.Children.Add(worker); Body.Children.Add(FlowUi.Text("근무 종류")); Body.Children.Add(shift); Body.Children.Add(FlowUi.Text("연결 순번")); Body.Children.Add(track);
        var apply = FlowUi.Button("ApplyCell", before is null ? "근무 추가" : "수정 적용", async () => {
            if (FlowUi.Value(worker) is not { } person || FlowUi.Value(shift) is not { } type) { vm.Inform("담당자와 근무 유형을 골라 주세요."); return; }
            await vm.EditAsync(before, new(date, person, type, FlowUi.Value(track) == "none" ? null : FlowUi.Value(track), CellState.Shift, CellOrigin.Manual));
        }, true);
        Body.Children.Add(apply);
        Body.Children.Add(FlowUi.Button("RemoveCell", "이 칸 삭제", async () => { if (before is not null) await vm.EditAsync(before, null); }));
        Body.Children.Add(FlowUi.Text("변경한 칸은 ‘수정’으로 표시됩니다. 경고를 읽고도 확정할 수 있습니다. 이후 차례는 자동으로 밀지 않습니다.", 12));
        if (vm.Confirmed is not null) { Body.IsEnabled = false; Body.Children.Add(FlowUi.Text("확정 해제 후 수정할 수 있습니다.")); }
    }
}
