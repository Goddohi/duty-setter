using System.Windows;
using System.Windows.Controls;
using DutySetter.App.Controls;
using DutySetter.App.ViewModels;
using DutySetter.Domain.Model;
namespace DutySetter.App.Views;
public partial class RosterPage : UserControl
{
    private readonly RosterViewModel vm;
    private readonly ContentControl grid = new();
    private readonly StackPanel inspector = new();
    private readonly StackPanel warnings = new();
    private readonly TextBlock title;
    private readonly TextBlock status;
    private readonly Button confirm;
    private readonly Button unconfirm;
    private readonly Button applySettings;
    private readonly Button retry;
    private readonly ComboBox layout;
    private DraftRoster? displayed;
    private ConfirmedRoster? displayedConfirmation;
    private DateOnly? selectedDate;
    private RosterCell? selectedCell;
    public RosterPage(RosterViewModel vm, Action<string> navigate)
    {
        InitializeComponent(); this.vm = vm; title = FlowUi.Text(vm.YearMonth + " 근무표", 24); Body.Children.Add(title);
        var actions = new WrapPanel(); layout = FlowUi.Choice("RosterLayout", [("Calendar", "달력형"), ("PersonDay", "사람×날짜")]);
        layout.SelectionChanged += (_, _) => RenderGrid(); actions.Children.Add(layout);
        confirm = FlowUi.Button("ConfirmRoster", "확정하기", async () => await vm.ConfirmAsync(), true);
        unconfirm = FlowUi.Button("UnconfirmRoster", "확정 해제", async () => await vm.UnconfirmAsync());
        applySettings = FlowUi.Button("ApplyCurrentSettings", "현재 설정 적용", async () => await vm.ApplyCurrentSettingsAsync());
        actions.Children.Add(confirm); actions.Children.Add(unconfirm); actions.Children.Add(applySettings);
        retry = FlowUi.Button("RetryRecalculation", "복구·후속 재계산 재시도", async () => await vm.RetryRecalculationAsync()); actions.Children.Add(retry);
        actions.Children.Add(FlowUi.Button("RegenerateRoster", "전체 다시 생성", async () => await vm.GenerateAsync()));
        actions.Children.Add(FlowUi.Button("DifferentRoster", "다른 결과로 다시 생성", async () => await vm.GenerateAsync(true)));
        actions.Children.Add(FlowUi.Button("GoGenerate", "다른 달 선택·만들기", () => navigate("Generate"))); Body.Children.Add(actions);
        actions.Children.Add(FlowUi.Button("GoOutput", "확정·출력으로", () => navigate("Output")));
        status = FlowUi.Id(FlowUi.Text(""), "RosterMessage"); Body.Children.Add(status);
        var split = new Grid(); split.ColumnDefinitions.Add(new()); split.ColumnDefinitions.Add(new() { Width = new(276) });
        split.Children.Add(grid); Grid.SetColumn(inspector, 1); inspector.Margin = new(24, 0, 0, 0); split.Children.Add(inspector); Body.Children.Add(split); Body.Children.Add(warnings);
        vm.Changed += Update; Unloaded += (_, _) => vm.Changed -= Update; Update();
    }
    private void RenderGrid()
    {
        if (vm.Draft is not { } d) { grid.Content = FlowUi.Text("이 달의 근무표가 없습니다. 만들기 화면에서 시작해 주세요."); return; }
        if (FlowUi.Value(layout) == "Calendar" && grid.Content is CalendarGrid existing && ReferenceEquals(existing.Settings, d.Snapshot.Settings))
            existing.UpdateRoster(d, vm.Evaluation?.Violations ?? []);
        else grid.Content = FlowUi.Value(layout) == "PersonDay" ? new PersonDayGrid(d, vm.Evaluation?.Violations ?? [], Select) : new CalendarGrid(d, vm.Evaluation?.Violations ?? [], Select);
    }
    private void Select(DateOnly date, RosterCell? cell)
    {
        (grid.Content as CalendarGrid)?.Highlight(date);
        selectedDate = date; selectedCell = cell; inspector.Children.Clear(); inspector.Children.Add(new CellEditorPopup(vm, date, cell));
        var list = vm.Evaluation?.Violations.Where(v => v.Dates.Contains(date)).OrderByDescending(v => cell?.WorkerId is { } person && v.WorkerIds.Contains(person)).ToArray() ?? [];
        inspector.Children.Add(new ViolationPanel("이 날짜 규칙 확인", list, [], reference => Select(reference.Date, vm.Draft?.Cells.FirstOrDefault(c => c.Date == reference.Date && c.WorkerId == reference.WorkerId && c.ShiftTypeId == reference.ShiftTypeId))));
    }
    private void Update()
    {
        title.Text = vm.YearMonth + " 근무표"; status.Text = (vm.Confirmed is null ? "초안 · 미확정" : "확정됨") + " · " + vm.Message;
        retry.Visibility = vm.RecalculationRequired ? Visibility.Visible : Visibility.Collapsed; retry.IsEnabled = !vm.Busy;
        confirm.IsEnabled = !vm.Busy && !vm.ReadOnly && !vm.RecalculationRequired && vm.Draft is not null && vm.Confirmed is null;
        unconfirm.IsEnabled = !vm.Busy && !vm.ReadOnly && !vm.RecalculationRequired && vm.Confirmed is not null;
        applySettings.IsEnabled = !vm.Busy && !vm.ReadOnly && !vm.RecalculationRequired && vm.Draft is not null && vm.Confirmed is null;
        grid.IsHitTestVisible = !vm.Busy; inspector.IsEnabled = !vm.Busy && !vm.ReadOnly && !vm.RecalculationRequired;
        if (ReferenceEquals(displayed, vm.Draft) && ReferenceEquals(displayedConfirmation, vm.Confirmed)) return;
        displayed = vm.Draft; displayedConfirmation = vm.Confirmed; RenderGrid(); warnings.Children.Clear();
        void Jump(CellRef reference) => Select(reference.Date, vm.Draft?.Cells.FirstOrDefault(c => c.Date == reference.Date && (reference.WorkerId is null || c.WorkerId == reference.WorkerId) && (reference.ShiftTypeId is null || c.ShiftTypeId == reference.ShiftTypeId)));
        if (vm.Confirmed is not null) warnings.Children.Add(new ViolationPanel("보관 위반", vm.RetainedViolations, [], Jump));
        warnings.Children.Add(new ViolationPanel(vm.Confirmed is null ? "규칙 확인" : "현재 경계·장부 기준 경고", vm.Evaluation?.Violations ?? [], vm.Evaluation?.Notes ?? [], Jump));
        if (selectedDate is { } date)
        {
            var focus = vm.LastEditedCell?.Date == date ? vm.LastEditedCell : selectedCell;
            Select(date, vm.Draft?.Cells.FirstOrDefault(c => c.Date == date && c.WorkerId == focus?.WorkerId && c.ShiftTypeId == focus?.ShiftTypeId));
        }
        else { inspector.Children.Clear(); inspector.Children.Add(FlowUi.Text("바꿀 날짜나 칸을 누른 뒤 담당자와 근무 종류를 수정하세요.")); }
    }
}
