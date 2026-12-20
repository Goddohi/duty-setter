using System.Windows;
using System.Windows.Controls;
using DutySetter.App.ViewModels;
using DutySetter.Domain.Calendar;
using DutySetter.Domain.Holidays;
using DutySetter.Domain.Validation;

namespace DutySetter.App.Views;
public partial class GeneratePage : UserControl
{
    public Task Ready { get; }
    private readonly RosterViewModel vm;
    private readonly SettingsViewModel settings;
    private readonly Action<string> navigate;
    private readonly TextBlock message;
    private readonly TextBlock summary;
    private readonly StackPanel positions = new();
    private readonly StackPanel report = new();
    private readonly ProgressBar progress = new() { IsIndeterminate = true, Height = 5, Margin = new(0, 8, 0, 12) };
    private readonly Button generate;
    private readonly Button different;
    private readonly Button retry;
    private readonly Button cancel;
    private readonly TextBox month;
    public GeneratePage(RosterViewModel vm, SettingsViewModel settings, Action<string> navigate)
    {
        InitializeComponent(); this.vm = vm; this.settings = settings; this.navigate = navigate;
        Body.Children.Add(FlowUi.Text("근무표 만들기", 24));
        Body.Children.Add(FlowUi.Text("만들 달을 고르고 시작 차례를 확인하세요. 새 결과는 초안으로 이 PC에 저장됩니다."));
        var row = new WrapPanel(); month = FlowUi.Id(new TextBox { Text = vm.YearMonth, Width = 120, Margin = new(0, 0, 8, 8) }, "GenerateMonth");
        row.Children.Add(month); row.Children.Add(FlowUi.Button("OpenMonth", "이 달 불러오기", async () => { await vm.OpenMonthAsync(month.Text.Trim()); ShowPositions(); })); Body.Children.Add(row);
        summary = FlowUi.Id(FlowUi.Text(""), "MonthSummary"); Body.Children.Add(summary);
        Body.Children.Add(FlowUi.Button("HolidayShortcut", "공휴일 직접 입력", () => navigate("Holidays")));
        Body.Children.Add(FlowUi.Button("GenerationSettings", "빠진 설정 확인", () => navigate(settings.Current.Workers.Count == 0 ? "Workers" : "Pattern")));
        retry = FlowUi.Button("RetryRecalculation", "복구·후속 재계산 재시도", async () => { await vm.RetryRecalculationAsync(); ShowPositions(); }); Body.Children.Add(retry);
        Body.Children.Add(positions);
        var actions = new WrapPanel();
        generate = FlowUi.Button("Generate", "근무표 만들기", async () => await GenerateAsync(false), true);
        cancel = FlowUi.Button("CancelGeneration", "생성 취소", vm.Cancel);
        actions.Children.Add(generate); actions.Children.Add(cancel);
        different = FlowUi.Button("DifferentResult", "다른 결과로 다시 생성", async () => await GenerateAsync(true)); actions.Children.Add(different);
        actions.Children.Add(FlowUi.Button("ReviewRoster", "달력에서 검토·수정", () => navigate("Roster"))); Body.Children.Add(actions);
        Body.Children.Add(progress); message = FlowUi.Id(FlowUi.Text(""), "GenerationMessage"); Body.Children.Add(message); Body.Children.Add(report);
        vm.Changed += Update; Unloaded += (_, _) => vm.Changed -= Update;
        Ready = InitializeAsync();
    }
    private async Task InitializeAsync() { await vm.OpenMonthAsync(vm.YearMonth); ShowPositions(); }
    private async Task GenerateAsync(bool different)
    {
        if (month.Text.Trim() != vm.YearMonth) { if (!await vm.OpenMonthAsync(month.Text.Trim())) return; ShowPositions(); }
        await vm.GenerateAsync(different);
    }
    private void ShowPositions() { positions.Children.Clear(); if (vm.Positions is not null) positions.Children.Add(new StartPositionForm(vm, settings.Current)); Update(); }
    private void Update()
    {
        message.Text = vm.Message; progress.Visibility = vm.Generating ? Visibility.Visible : Visibility.Collapsed;
        cancel.IsEnabled = vm.Generating; month.IsEnabled = !vm.Busy; positions.IsEnabled = !vm.Busy && !vm.ReadOnly;
        var issues = SettingsValidator.ValidateForGeneration(settings.Current, vm.YearMonth);
        generate.IsEnabled = !vm.Busy && !vm.ReadOnly && !vm.RecalculationRequired && vm.PositionsConfirmed && issues.Count == 0;
        different.IsEnabled = !vm.Busy && !vm.ReadOnly && !vm.RecalculationRequired && issues.Count == 0;
        retry.Visibility = vm.RecalculationRequired ? Visibility.Visible : Visibility.Collapsed; retry.IsEnabled = !vm.Busy;
        generate.ToolTip = issues.Count > 0 ? string.Join("\n", issues.Select(i => i.FieldPath + ": " + i.MessageKo)) : !vm.PositionsConfirmed ? "시작 차례를 확인해 주세요." : "초안 만들기";
        var days = DayResolver.ResolveMonth(vm.YearMonth, settings.Current);
        summary.Text = $"{vm.YearMonth} · 근무 {days.Count(d => d.Tracks.Count > 0)}일 / 근무 없음 {days.Count(d => d.Tracks.Count == 0)}일" +
            (!HolidayCatalog.Covers(DayResolver.MonthStart(vm.YearMonth).Year) ? " · 휴일 정보 미포함: 공휴일을 직접 입력해 주세요." : " · 내장 공휴일 포함") +
            (issues.Count > 0 ? "\n" + string.Join("\n", issues.Select(i => i.FieldPath + ": " + i.MessageKo)) : "");
        report.Children.Clear(); if (vm.Report is { } value) report.Children.Add(new InfeasibleReportView(value, () => navigate("Rules"), () => navigate("Roster")));
    }
}
