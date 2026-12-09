namespace DutySetter.Engine.Tests;

public class FairnessTests
{
    [Fact] public void RecommendedFairnessMissKeepsDraftAndBudgetNotice()
    {
        var s = F6().Settings with { Fairness = new(new(false, 1), new(false, 1), new(false, 1), new(true, 60)) };
        var r = Generator.Generate(new("2026-12", s, Seed: 1, Budget: new(LocalMoves: 0)));
        Assert.Equal(GenerationStatus.OK_WITH_WARNINGS, r.Status); Assert.NotNull(r.Draft); Assert.Null(r.Report);
        Assert.Contains(r.Evaluation!.Notes, n => n.Code == "BUDGET");
    }
    [Fact] public void T20_MultipleShiftCapacityAndExactDemand()
    {
        var s = Fair(Staffing(AllDays(Basic(3) with { ShiftTypes = [Shift("open", 8, "06:00", "14:00"), Shift("close", 6, "14:00", "20:00")], Rules = [] }), ("open", 2), ("close", 2)));
        var r = Generator.Generate(new("2026-12", s)); Assert.Equal(Confidence.PROVEN, r.Report!.Confidence); Assert.Equal(4, r.Report.Evidence.Required); Assert.Equal(3, r.Report.Evidence.Available);
        r = Generator.Generate(new("2026-12", s with { AllowMultipleShiftsPerDay = true })); Assert.Equal(124, r.Draft!.Cells.Count); Assert.DoesNotContain(r.Evaluation!.Violations, v => v.Severity == Severity.Required || v.Kind == RuleKind.Structural);
        var counts = Counts(r.Draft, "A", "B", "C"); Assert.True(counts.Max() - counts.Min() <= 1);
    }
    [Fact] public void T19_MinimumDoesNotGenerateExtraAssignments()
    {
        var s = F6().Settings; var r = Generator.Generate(new("2026-12", s with { Staffing = StaffingMode.Minimum }, Seed: 9)); Assert.Equal(62, r.Draft!.Cells.Count);
    }
    [Fact] public void T18_TimeOnlyRequiredFailureIsBudgetNotProof()
    {
        var s = F6().Settings; s = s with { Rules = s.Rules.Select(r => r.Kind == RuleKind.Fairness ? r with { Severity = Severity.Required } : r).ToArray(), Fairness = new(new(false, 1), new(false, 1), new(false, 1), new(true, 60)) };
        var r = Generator.Generate(new("2026-12", s, Seed: 1)); Assert.Equal(Confidence.BUDGET, r.Report!.Confidence); Assert.Equal(GenerationStatus.INFEASIBLE, r.Status);
        Assert.Contains("FAIRNESS", r.Report.RuleIds); Assert.Contains("최대", r.Report.Evidence.Detail, StringComparison.Ordinal); Assert.Contains("최소", r.Report.Evidence.Detail, StringComparison.Ordinal); Assert.NotEmpty(r.Report.WorkerIds); Assert.Equal(31, r.Report.Dates.Count);
    }
    [Fact] public void T17_OverlappingTimesCannotBeGenerated()
    {
        var s = Fair(Staffing(AllDays(Basic(1) with { ShiftTypes = [Shift("X", 20, "00:00", "20:00"), Shift("Y", 1, "08:00", "09:00"), Shift("Z", 1, "10:00", "11:00")], AllowMultipleShiftsPerDay = true, MaxShiftsPerDay = 3, Rules = [] }), ("X", 1), ("Y", 1), ("Z", 1)));
        var r = Generator.Generate(new("2026-12", s)); Assert.Equal(GenerationStatus.INFEASIBLE, r.Status); Assert.DoesNotContain(r.Evaluation!.Violations, v => v.RuleId == "TIME_OVERLAP"); Assert.Contains("TIME_OVERLAP", r.Report!.RuleIds);
    }
    [Theory] [InlineData(0, true)] [InlineData(1, false)]
    public void T17_TouchingIntervalsRespectZeroOrOneMinute(int minutes, bool feasible)
    {
        var s = Fair(Staffing(AllDays(Basic(1) with { ShiftTypes = [Shift("X", 1, "08:00", "09:00"), Shift("Y", 1, "09:00", "10:00")], AllowMultipleShiftsPerDay = true, Rules = [Rule(RuleKind.MinRestHours, new MinRestParams(minutes), Severity.Required)] }), ("X", 1), ("Y", 1)));
        var r = Generator.Generate(new("2026-12", s)); Assert.Equal(feasible, r.Status is GenerationStatus.OK or GenerationStatus.OK_WITH_WARNINGS);
    }
}
