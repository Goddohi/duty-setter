using System.Diagnostics;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DutySetter.App.ViewModels;
using DutySetter.App.Views;
using DutySetter.Domain.Calendar;
using DutySetter.Engine.Ports;
using DutySetter.Storage;
using Xunit.Abstractions;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;
public class GenerateFlowTests(ITestOutputHelper output)
{
    [Theory] [InlineData("2026-02", 28)] [InlineData("2028-02", 29)] [InlineData("2026-04", 30)] [InlineData("2026-12", 31)]
    public Task AC6_MonthDatesAndFirstQueuePositionsThroughUi(string month, int days) => UiThread.Run(async () => {
        var w = await Window(); try {
            Assert.True(await w.Roster.OpenMonthAsync(month));
            var page = new GeneratePage(w.Roster, w.Session, w.Navigate); await page.Ready;
            Assert.False(UiThread.Find<Button>(page, "Generate").IsEnabled);
            UiThread.Click(page, "ConfirmPositions"); Assert.True(UiThread.Find<Button>(page, "Generate").IsEnabled);
            UiThread.Click(page, "Generate"); await Wait(w.Roster); Assert.NotNull(w.Roster.Draft);
            var roster = new RosterPage(w.Roster, w.Navigate);
            for (int day = 1; day <= days; day++) Assert.NotNull(UiThread.Find<Button>(roster, $"{month}-{day:00}_날짜"));
            Assert.All(w.Roster.Draft!.Cells, c => Assert.Equal(month, c.Date.ToString("yyyy-MM")));
            Assert.Equal(GenerationStatus.OK, w.Roster.Status);
        } finally { w.Close(); }
    });
    [Fact] public Task AC6_T03_T05_OwnFixedAssignmentsAndIndependentPointers() => UiThread.Run(async () => {
        var w = await Window(); try {
            await Create(w.Roster, OwnPositions); w.Navigate("Roster");
            var d = w.Roster.Draft!;
            foreach (var (day, worker) in new[] { (1,"A"),(2,"B"),(3,"C"),(4,"D"),(7,"E"),(24,"C"),(28,"D"),(31,"B"),(5,"D"),(12,"E"),(19,"A"),(26,"B") })
                Assert.NotNull(UiThread.Find<Button>(w, $"2026-12-{day:00}_{I(worker)}_{I(day is 5 or 12 or 19 or 26 ? "saturday" : "weekday")}"));
            Assert.DoesNotContain(d.Cells, c => c.Date.DayOfWeek == DayOfWeek.Sunday || c.Date == D(25));
            Assert.Equal(26, d.Cells.Count); Assert.Equal(I("C"), d.EndPositions.QueueNext[I("week")]); Assert.Equal(I("C"), d.EndPositions.QueueNext[I("sat")]);
        } finally { w.Close(); }
    });
    [Fact] public Task AC7_PatternInputAndMonthEndAreFixedContract() => UiThread.Run(async () => {
        var session = await Session(Pattern(), PatternPositions); var vm = new RosterViewModel(session);
        var page = new GeneratePage(vm, session, _ => { }); await page.Ready; Assert.True(await vm.OpenMonthAsync("2026-12"));
        page = new GeneratePage(vm, session, _ => { }); await page.Ready; UiThread.Click(page, "ConfirmPositions"); UiThread.Click(page, "Generate"); await Wait(vm);
        Assert.Equal(24, vm.Draft!.Cells.Count(c => c.WorkerId == I("A") && c.State == CellState.Shift));
        foreach (var worker in new[] { "B", "C", "D" }) Assert.Equal(23, vm.Draft.Cells.Count(c => c.WorkerId == I(worker) && c.State == CellState.Shift));
        Assert.Contains(vm.Draft.Cells, c => c.Date == D(31) && c.WorkerId == I("B") && c.ShiftTypeId == I("morning"));
        Assert.Contains(vm.Draft.Cells, c => c.Date == D(31) && c.WorkerId == I("A") && c.State == CellState.PatternOff);
    });
    [Fact] public Task AC8_F6UsesActualGeneratedCellsAndFourLimits() => UiThread.Run(async () => {
        var session = await Session(F6().Settings, EmptyPositions); var vm = new RosterViewModel(session); await Create(vm, EmptyPositions);
        var cells = vm.Draft!.Cells.Where(c => c.State == CellState.Shift).ToArray(); Assert.Equal(62, cells.Length);
        var ids = session.Current.Workers.Select(w => w.Id).ToArray();
        int Spread(Func<string, int> metric) => ids.Max(metric) - ids.Min(metric);
        Assert.InRange(Spread(id => cells.Count(c => c.WorkerId == id)), 0, 1);
        Assert.InRange(Spread(id => cells.Count(c => c.WorkerId == id && (c.Date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || c.Date == D(25)))), 0, 1);
        foreach (var t in session.Current.ShiftTypes) Assert.InRange(Spread(id => cells.Count(c => c.WorkerId == id && c.ShiftTypeId == t.Id)), 0, 1);
        var hours = ids.Select(id => cells.Where(c => c.WorkerId == id).Sum(c => session.Current.ShiftTypes.Single(t => t.Id == c.ShiftTypeId).Hours)).ToArray();
        Assert.InRange(hours.Max() - hours.Min(), 0, 8); Assert.DoesNotContain(vm.Evaluation!.Violations, v => v.Severity == Severity.Required);
        Assert.All(cells.GroupBy(c => (c.Date, c.WorkerId)), g => Assert.Single(g));
    });
    [Fact] public Task T21_SeedDefaultAndDifferentResultArePersisted() => UiThread.Run(async () => {
        var session = await Session(Own() with { SettingsVersion = 0 }); var vm = new RosterViewModel(session) { Confirm = _ => true };
        var page = new GeneratePage(vm, session, _ => { }); await page.Ready; Assert.True(await vm.OpenMonthAsync("2026-12"));
        page = new GeneratePage(vm, session, _ => { }); await page.Ready;
        UiThread.Click(page, "ConfirmPositions"); UiThread.Click(page, "Generate"); await Wait(vm);
        Assert.Equal(-22249576, vm.Draft!.Snapshot.Seed); // FNV-1a UTF-8 "2026-12:1", independently fixed vector.
        var original = JsonSerializer.Serialize(vm.Draft, JsonStore.Options);
        UiThread.Click(page, "Generate"); await Wait(vm); Assert.Equal(original, JsonSerializer.Serialize(vm.Draft, JsonStore.Options));
        UiThread.Click(page, "DifferentResult"); await Wait(vm); Assert.Equal(-22249575, vm.Draft!.Snapshot.Seed);
        var reload = new RosterViewModel(session); Assert.True(await reload.OpenMonthAsync("2026-12")); Assert.Equal(-22249575, reload.Draft!.Snapshot.Seed);
    });
    [Fact] public Task AC9_T36_ProvenReportAndBudgetAreDistinctInUi() => UiThread.Run(async () => {
        var s = F6().Settings with { Workers = F6().Settings.Workers.Take(3).Select((w, i) => w with { UnavailableDates = i < 2 ? [D(15)] : [] }).ToArray(), Rules = F6().Settings.Rules.Append(Rule(RuleKind.Unavailable, severity: Severity.Required)).ToArray() };
        var session = await Session(s, EmptyPositions); var vm = new RosterViewModel(session); await Create(vm, EmptyPositions);
        Assert.Equal(GenerationStatus.INFEASIBLE, vm.Status); Assert.Equal(Confidence.PROVEN, vm.Report!.Confidence); Assert.Contains(D(15), vm.Report.Dates);
        Assert.Equal(2, vm.Report.Evidence.Required); Assert.Equal(1, vm.Report.Evidence.Available);
        Assert.NotNull(UiThread.Find<Button>(new InfeasibleReportView(vm.Report, () => { }, () => { }), "ReportSettings"));
        session = await Session(Large(), EmptyPositions); vm = new(session) { Budget = new(Nodes: 10) }; await Create(vm, EmptyPositions);
        Assert.Equal(Confidence.BUDGET, vm.Report!.Confidence); Assert.Contains("불가능이 증명된 것은", vm.Report.MessageKo);
    });
    [Fact] public Task T31_T36_CancelKeepsPriorBytesAndDispatcherResponsive() => UiThread.Run(async () => {
        var session = await Session(Large(), EmptyPositions); var vm = new RosterViewModel(session) { Confirm = _ => true, Budget = new(Nodes: 10) }; await Create(vm, EmptyPositions);
        var file = Path.Combine(session.Root, "drafts", "2026-12.json"); var prior = await File.ReadAllBytesAsync(file); var old = vm.Draft;
        vm.Budget = new(Nodes: 2000000, LocalMoves: 2000000); var page = new GeneratePage(vm, session, _ => { }); await page.Ready;
        var intervals = new List<double>(); var clock = Stopwatch.StartNew(); double last = clock.Elapsed.TotalMilliseconds;
        var timer = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(20) };
        timer.Tick += (_, _) => { var now = clock.Elapsed.TotalMilliseconds; intervals.Add(now - last); last = now; }; timer.Start();
        UiThread.Click(page, "Generate"); Assert.True(vm.Generating); await Task.Delay(100);
        var cancelClock = Stopwatch.StartNew(); UiThread.Click(page, "CancelGeneration"); await Wait(vm); cancelClock.Stop(); timer.Stop();
        Assert.Equal(GenerationStatus.CANCELLED, vm.Status); Assert.Equal(prior, await File.ReadAllBytesAsync(file));
        Assert.NotNull(vm.Draft); Assert.NotEmpty(intervals); Assert.True(intervals.Max() < 200, $"Dispatcher {intervals.Max()}ms"); Assert.True(cancelClock.ElapsedMilliseconds < 1000);
        output.WriteLine($"F-30 Dispatcher max={intervals.Max():F3}ms; cancel={cancelClock.Elapsed.TotalMilliseconds:F3}ms; previous draft bytes={prior.Length}");
    });
    [Fact] public Task T06_HolidayMissingAndInvalidMonthHaveVisibleGuidance() => UiThread.Run(async () => {
        var session = await Session(); var vm = new RosterViewModel(session); Assert.True(await vm.OpenMonthAsync("2029-01"));
        var page = new GeneratePage(vm, session, _ => { }); await page.Ready; Assert.Contains("휴일 정보 미포함", UiThread.Find<TextBlock>(page, "MonthSummary").Text);
        Assert.False(await vm.OpenMonthAsync("1999-12")); Assert.Contains("2000-01", vm.Message);
        session = await Session(DutySetter.Domain.Defaults.DefaultSettings.Create(), EmptyPositions); vm = new(session); page = new(vm, session, _ => { }); await page.Ready;
        Assert.False(UiThread.Find<Button>(page, "Generate").IsEnabled); Assert.NotNull(UiThread.Find<Button>(page, "GenerationSettings"));
    });
}
