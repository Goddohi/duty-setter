using DutySetter.Domain.Model;
using DutySetter.Domain.Validation;
using DutySetter.App.ViewModels;
namespace DutySetter.App.Views;
public partial class ShiftTypesPage : SettingsPage
{
    public ShiftTypesPage(SettingsViewModel vm) { Vm = vm; InitializeComponent(); Refresh(); }
    protected override void Render()
    {
        Begin("근무 종류", "시간은 0.5–24시간, 0.5시간 단위입니다. 시각은 둘 다 비우거나 HH:mm으로 입력하세요. 야간 근무도 시작 날짜에 속합니다.");
        ShiftType? selected = null;
        var name = Text("ShiftName"); var label = Text("ShortLabel"); var hours = Text("Hours", "8"); var start = Text("ShiftStart", "09:00"); var end = Text("ShiftEnd", "17:00"); var color = Text("ShiftColor", "#245CA8");
        List("ShiftList", Vm.Current.ShiftTypes.Where(s => !s.Archived), s => $"{s.Name} · {s.ShortLabel} · {s.Hours}시간 · {s.Start:HH:mm}–{s.End:HH:mm}", s => { selected = s; name.Text = s.Name; label.Text = s.ShortLabel; hours.Text = s.Hours.ToString(); start.Text = s.Start?.ToString("HH:mm") ?? ""; end.Text = s.End?.ToString("HH:mm") ?? ""; color.Text = s.Color; });
        Row(Field("이름", name), Field("짧은 표시 (최대 3자)", label), Field("공평 계산 시간", hours));
        Row(Field("시작 시각", start), Field("종료 시각", end), Field("색상 (#RRGGBB)", color));
        ShiftType Read() => new(selected?.Id ?? Guid.NewGuid().ToString(), name.Text, label.Text, Decimal(hours), string.IsNullOrWhiteSpace(start.Text) ? null : TimeOnly.ParseExact(start.Text, "HH:mm"), string.IsNullOrWhiteSpace(end.Text) ? null : TimeOnly.ParseExact(end.Text, "HH:mm"), color.Text, false);
        Row(Button("NewShift", "새 종류", () => { selected = null; name.Clear(); label.Clear(); name.Focus(); }), Button("PrefillHours", "시각으로 시간 미리 채우기", () => { var s = new ShiftType("", "", "", 8, TimeOnly.ParseExact(start.Text,"HH:mm"), TimeOnly.ParseExact(end.Text,"HH:mm"), "#245CA8", false); hours.Text = ShiftTimes.PrefillHours(s)!.Value.ToString(); }),
            Button("ApplyShift", "종류에 반영", () => Apply(() => { var s = Read(); return Vm.Change(Vm.Current with { ShiftTypes = Vm.Current.ShiftTypes.Where(x => x.Id != s.Id).Append(s).ToArray() }); })),
            Button("ArchiveShift", "선택한 종류 보관", () => { if (selected is null) return; var refs = SettingsValidator.References(Vm.Current, selected.Id); if (refs.Count > 0) Vm.Inform("사용 중인 근무 종류입니다. 먼저 참조를 변경해 주세요.\n" + string.Join("\n", refs)); else Apply(() => Vm.Change(Vm.Current with { ShiftTypes = Vm.Current.ShiftTypes.Select(s => s.Id == selected.Id ? s with { Archived = true } : s).ToArray() })); }));
        if (Vm.Current.ShiftTypes.Where(s => !s.Archived).GroupBy(SettingsNormalizer.ShortLabel).Any(g => g.Count() > 1)) Note("짧은 표시가 겹칩니다. 이름과 전체 범례로 구분되지만 표시를 바꾸는 것이 좋습니다.");
    }
}
