namespace DutySetter.Engine.Tests;

public class SequentialTests
{
    [Fact] public void T12_PatternAndLeaveAdvance()
    {
        var s = Pattern() with { Rules = [] }; var r = Generator.Generate(new("2026-12", s, PatternPositions));
        Assert.Equal(GenerationStatus.OK, r.Status); Assert.Equal(new[] { 24, 23, 23, 23 }, Counts(r.Draft!, "A", "B", "C", "D"));
        Assert.Equal(new[] { "morning", "morning", "mid", "mid", "night", "night", "off", "off" }, r.Draft!.Cells.Where(c => c.WorkerId == I("A")).Take(8).Select(c => c.State == CellState.PatternOff ? "off" : s.ShiftTypes.First(t => t.Id == c.ShiftTypeId).Name));
        s = s with { Workers = s.Workers.Select(w => w.Name == "A" ? w with { UnavailableDates = [D(3)] } : w).ToArray(), Rules = [Rule(RuleKind.Unavailable, severity: Severity.Required)] };
        r = Generator.Generate(new("2026-12", s, PatternPositions)); Assert.Contains(r.Draft!.Cells, c => c.WorkerId == I("A") && c.Date == D(3) && c.State == CellState.LeaveBlank); Assert.Contains(r.Draft.Cells, c => c.WorkerId == I("A") && c.Date == D(4) && c.ShiftTypeId == I("mid"));
    }
    [Theory] [InlineData(false, false)] [InlineData(true, false)] [InlineData(true, true)]
    public void T11_AdjustmentFillsOnlySafeOffWorker(bool adjust, bool otherUnavailable)
    {
        var s = Pattern(); var track = s.Tracks[0];
        s = s with { AdjustmentEnabled = adjust, Workers = s.Workers.Select(w => w.Name == "A" || otherUnavailable && w.Name == "C" ? w with { UnavailableDates = [D(3)] } : w).ToArray(),
            Rules = [Rule(RuleKind.Unavailable, severity: Severity.Required), Rule(RuleKind.DailyStaffing, new DailyStaffingParams(Enum.GetValues<DayClass>().SelectMany(c => s.ShiftTypes.Select(t => new StaffingDemand(c, track.Id, t.Id, 1))).ToArray()), Severity.Required)] };
        var r = Generator.Generate(new("2026-12", s, PatternPositions));
        Assert.Equal(adjust && !otherUnavailable ? GenerationStatus.OK : GenerationStatus.PATTERN_CONFLICT, r.Status);
        Assert.Equal(adjust && !otherUnavailable, r.Draft!.Cells.Any(c => c.Date == D(3) && c.WorkerId == I("C") && c.ShiftTypeId == I("mid") && c.Origin == CellOrigin.Adjusted));
    }
    [Theory] [InlineData(Severity.Required, true, GenerationStatus.PATTERN_CONFLICT, 14)] [InlineData(Severity.Recommended, true, GenerationStatus.OK_WITH_WARNINGS, 14)] [InlineData(Severity.Required, false, GenerationStatus.OK, 0)]
    public void T13_SeverityStatus(Severity severity, bool enabled, GenerationStatus status, int count)
    {
        var s = Pattern() with { Rules = [Rule(RuleKind.ShiftSpecific, new RestAfterShiftParams(I("night"), 3), severity, enabled)] };
        var r = Generator.Generate(new("2026-12", s, PatternPositions)); Assert.Equal(status, r.Status); Assert.Equal(count, r.Evaluation!.Violations.Count);
        if (count > 0 && severity == Severity.Required) Assert.Equal(Confidence.PATTERN_CONFLICT, r.Report!.Confidence);
    }
    [Fact] public void T41_PatternEmploymentStartsAtPosition()
    {
        var s = Pattern() with { Workers = Pattern().Workers.Select(w => w.Name == "A" ? w with { EmploymentStart = D(3) } : w).ToArray(), Rules = [] };
        var r = Generator.Generate(new("2026-12", s, PatternPositions)); Assert.DoesNotContain(r.Draft!.Cells, c => c.WorkerId == I("A") && c.Date < D(3)); Assert.Contains(r.Draft.Cells, c => c.WorkerId == I("A") && c.Date == D(3) && c.ShiftTypeId == I("morning"));
    }
}
