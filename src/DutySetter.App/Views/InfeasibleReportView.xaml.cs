using System.Windows.Controls;
using DutySetter.Engine.Ports;
namespace DutySetter.App.Views;
public partial class InfeasibleReportView : UserControl
{
    public InfeasibleReportView(InfeasibilityReport report, Action settings, Action review)
    {
        InitializeComponent(); FlowUi.Id(this, "InfeasibleReport");
        Body.Children.Add(FlowUi.Text(report.Confidence switch { Confidence.PROVEN => "이 설정으로는 불가능합니다.", Confidence.EXHAUSTED => "가능한 배치가 없습니다.", Confidence.BUDGET => "탐색 한도 안에서 찾지 못했습니다. 불가능이 증명된 것은 아닙니다.", _ => "순번·패턴의 필수 규칙 충돌 · 미완성 초안을 검토해 주세요." }, 18));
        Body.Children.Add(FlowUi.Text(report.MessageKo));
        Body.Children.Add(FlowUi.Text($"{report.Confidence} · 규칙: {string.Join(", ", report.RuleIds)}\n날짜: {string.Join(", ", report.Dates)}\n사람: {string.Join(", ", report.WorkerIds)}\n{report.Evidence.Detail}"));
        if (report.StalledDate is { } date) Body.Children.Add(FlowUi.Text($"탐색 정체일: {date:yyyy-MM-dd} (원인으로 단정하지 않습니다.)"));
        Body.Children.Add(FlowUi.Button("ReportSettings", "설정 확인", settings));
        Body.Children.Add(FlowUi.Button("ReportReview", "초안에서 수정", review));
    }
}
