using DutySetter.Engine.Ports;

namespace DutySetter.Engine.Tests;

public class InfeasibleTests
{
    [Fact] public void T36_CancellationDuringActiveGenerationDoesNotReplacePriorDraft()
    {
        var previous = Generator.Generate(new("2026-12", Own(), OwnPositions)).Draft!; var saved = System.Text.Json.JsonSerializer.Serialize(previous);
        using var cts = new CancellationTokenSource(); cts.CancelAfter(20);
        var watch = System.Diagnostics.Stopwatch.StartNew(); var r = Generator.Generate(new("2026-12", LargeFixture(30, false)), cancellationToken: cts.Token); watch.Stop();
        Assert.Equal(GenerationStatus.CANCELLED, r.Status); Assert.Null(r.Draft); Assert.Null(r.Report); Assert.True(watch.Elapsed.TotalMilliseconds < 1000); Assert.Equal(saved, System.Text.Json.JsonSerializer.Serialize(previous));
    }
    [Fact] public void T36_DailyAvailabilityProofDoesNotInvokeSolver()
    {
        var s = RestFixture(); s = s with { Rules = s.Rules.Where(r => r.Kind is RuleKind.DailyStaffing or RuleKind.Fairness).Append(Rule(RuleKind.Unavailable, severity: Severity.Required)).ToArray(), Workers = s.Workers.Select((w, i) => i < 2 ? w with { UnavailableDates = [D(15)] } : w).ToArray() };
        var r = Generator.Generate(new("2026-12", s), new MustNotRun()); Assert.Equal(Confidence.PROVEN, r.Report!.Confidence); Assert.Equal(2, r.Report.Evidence.Required); Assert.Equal(1, r.Report.Evidence.Available); Assert.Equal(D(15), Assert.Single(r.Report.Dates));
        Assert.DoesNotContain("끄세요", r.Report.Evidence.Detail, StringComparison.Ordinal);
    }
    [Fact] public void T18_TotalFairnessZeroProvesPigeonhole()
    {
        var s = F6().Settings; s = s with { Rules = s.Rules.Select(r => r.Kind == RuleKind.Fairness ? r with { Severity = Severity.Required } : r).ToArray(), Fairness = s.Fairness with { Total = new(true, 0) } };
        var r = Generator.Generate(new("2026-12", s), new MustNotRun()); Assert.Equal(Confidence.PROVEN, r.Report!.Confidence); Assert.Contains("FAIRNESS", r.Report.RuleIds);
    }
    [Fact] public void T36_NodeBudgetNeverClaimsProofAndCancellationReturnsNoDraft()
    {
        var r = Generator.Generate(new("2026-12", LargeFixture(30, false), Seed: 0, Budget: new(Nodes: 10))); Assert.Equal(GenerationStatus.INFEASIBLE, r.Status); Assert.Equal(Confidence.BUDGET, r.Report!.Confidence); Assert.NotNull(r.Draft);
        using var cts = new CancellationTokenSource(); cts.Cancel(); r = Generator.Generate(new("2026-12", Own(), OwnPositions), cancellationToken: cts.Token); Assert.Equal(GenerationStatus.CANCELLED, r.Status); Assert.Null(r.Draft); Assert.Null(r.Report);
    }
    [Fact] public void RequiredConsecutiveWindowProvidesNumbers()
    {
        var s = Fair(Staffing(AllDays(Basic(5) with { ShiftTypes = [Shift("morning")], Rules = [Rule(RuleKind.MaxConsecutiveWork, new MaxConsecutiveParams(5), Severity.Required)] }), ("morning", 5)));
        var r = Generator.Generate(new("2026-12", s), new MustNotRun()); Assert.Equal(Confidence.PROVEN, r.Report!.Confidence); Assert.Equal(30, r.Report.Evidence.Required); Assert.Equal(25, r.Report.Evidence.Available); Assert.Equal(D(1), r.Report.Dates.Min()); Assert.Equal(D(6), r.Report.Dates.Max());
    }
    [Fact] public void T16_EmptyAllowedWorkersProven()
    {
        var s = Fair(Staffing(AllDays(Basic(1) with { ShiftTypes = [Shift("morning")], Rules = [Rule(RuleKind.ShiftSpecific, new AllowedWorkersParams(I("morning"), []), Severity.Required)] }), ("morning", 1)));
        Assert.Equal(Confidence.PROVEN, Generator.Generate(new("2026-12", s), new MustNotRun()).Report!.Confidence);
    }
    [Fact] public void T41_EmploymentIsNotDisabledByLeaveOrException()
    {
        var s = OnlyWeek(Own(), ["A"]); s = s with { Workers = [s.Workers[0] with { EmploymentEnd = D(2) }], DateExceptions = [new(D(6), DateExceptionKind.Work, [I("week")], [])] };
        var r = Generator.Generate(new("2026-12", s, OwnPositions)); Assert.Equal(GenerationStatus.PATTERN_CONFLICT, r.Status); Assert.Equal("", Names(r.Draft!, 3)); Assert.Equal("", Names(r.Draft!, 6));
        s = Fair(s) with { Rules = [Rule(RuleKind.DailyStaffing, new DailyStaffingParams([]), Severity.Required), Rule(RuleKind.Fairness)] };
        r = Generator.Generate(new("2026-12", s)); Assert.Equal(Confidence.PROVEN, r.Report!.Confidence); Assert.Equal(0, r.Report.Evidence.Available);
    }
    private sealed class MustNotRun : IFairnessSolver
    { public SolveOutcome Solve(SolveRequest request, CancellationToken cancellationToken) => throw new InvalidOperationException("Precheck proof must run above the solver port."); }
}
