using System.Windows.Controls;
using DutySetter.Domain.Model;
using DutySetter.Domain.Rules;
namespace DutySetter.App.Views;
public partial class ViolationPanel : UserControl
{
    public ViolationPanel(string heading, IReadOnlyList<Violation> violations, IReadOnlyList<EvaluationNote> notes, Action<CellRef> select)
    {
        InitializeComponent(); FlowUi.Id(this, heading == "보관 위반" ? "RetainedViolations" : "CurrentViolations");
        Body.Children.Add(FlowUi.Text($"{heading} · {violations.Count}건", 18));
        if (violations.Count == 0) Body.Children.Add(FlowUi.Text("확인할 규칙 위반 없음"));
        Button Item(Violation v)
        {
            var reference = v.Cells.FirstOrDefault() ?? new CellRef(v.Dates.FirstOrDefault(), v.WorkerIds.FirstOrDefault(), null, null);
            return FlowUi.Button("Violation_" + v.RuleId + "_" + reference.Date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                $"주의 · {RuleName(v.Kind)} · {v.RuleId} · {(v.Severity == Severity.Required ? "필수" : "권장")}\n{string.Join(", ", v.Dates)} · {string.Join(", ", v.WorkerIds)}\n{v.MessageKo}", () => select(reference));
        }
        foreach (var v in violations.Take(10)) Body.Children.Add(Item(v));
        if (violations.Count > 10)
        {
            var more = new Expander { Header = $"나머지 {violations.Count - 10}건 모두 보기" };
            more.Expanded += (_, _) => {
                if (more.Content is not null) return;
                var overflow = new StackPanel(); foreach (var v in violations.Skip(10)) overflow.Children.Add(Item(v)); more.Content = overflow;
            };
            Body.Children.Add(more);
        }
        foreach (var note in notes) Body.Children.Add(FlowUi.Text(note.MessageKo, 12));
    }
    private static string RuleName(RuleKind kind) => kind switch {
        RuleKind.DailyStaffing => "필요 인원", RuleKind.Fairness => "공평한 배정", RuleKind.Unavailable => "휴가·근무 불가일",
        RuleKind.MaxConsecutiveWork => "연속 근무 상한", RuleKind.PatternOrder => "패턴 순서", RuleKind.PatternRunLength => "패턴 구간 길이",
        RuleKind.ShiftSpecific => "유형별 규칙", RuleKind.MinRestHours => "최소 휴식", RuleKind.DayBalance => "누적 배정 균형", RuleKind.WorkRelation => "같이·분리 근무", _ => "근무 구조" };
}
