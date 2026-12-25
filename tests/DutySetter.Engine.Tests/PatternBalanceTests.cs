namespace DutySetter.Engine.Tests;

public class PatternBalanceTests
{
    [Fact] public void T51_FutureHireBeginsAtCurrentMinimumWhenOpportunityStarts()
    {
        var s = Own() with { Carry = CarryMode.Equalize }; var dec = Confirm(Generator.Generate(new("2026-12", s, OwnPositions)).Draft!);
        s = January(s) with { Workers = s.Workers.Append(Worker("F") with { EmploymentStart = new(2027, 2, 1) }).ToArray(), Tracks = s.Tracks.Select(t => t with { QueueWorkerIds = t.QueueWorkerIds.Append(I("F")).ToArray() }).ToArray() };
        var jan = Confirm(Generator.Generate(new("2027-01", s, History: [dec])).Draft!); var janGroup = jan.Baselines.Single(l => l.MemberWorkerIds.Contains(I("F")));
        Assert.DoesNotContain(janGroup.Baselines, b => b.WorkerId == I("F"));
        var feb = Generator.Generate(new("2027-02", s, History: [dec, jan])); var opening = feb.Draft!.Snapshot.OpeningBaselines.Single(l => l.GroupId == janGroup.GroupId);
        Assert.Equal(janGroup.Baselines.Min(b => b.TotalShifts), opening.Baselines.Single(b => b.WorkerId == I("F")).TotalShifts);
    }
    [Fact] public void PatternSixMonthEqualizationContract()
    {
        var s = Pattern() with { Carry = CarryMode.Equalize, AdjustmentEnabled = true, Rules = [Rule(RuleKind.DayBalance, new DayBalanceParams(1))] };
        int[][] expected = [[24, 23, 23, 23], [22, 24, 24, 23], [22, 20, 20, 22], [23, 24, 24, 22], [22, 22, 22, 24], [24, 24, 23, 22]];
        var history = new List<ConfirmedRoster>();
        for (int month = 0; month < 6; month++)
        {
            var date = new DateOnly(2026, 12, 1).AddMonths(month); var ym = date.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);
            var r = Generator.Generate(new(ym, s, month == 0 ? PatternPositions : null, history));
            Assert.Equal(GenerationStatus.OK, r.Status); Assert.Equal(expected[month], Counts(r.Draft!, "A", "B", "C", "D")); history.Add(Confirm(r.Draft!));
        }
    }
    [Theory] [InlineData(2, 6, 0)] [InlineData(1, 7, 2)]
    public void T22_AdjustmentNeverAddsRequiredRuleViolations(int rest, int maximum, int moves)
    {
        var s = Pattern() with { Carry = CarryMode.Equalize, AdjustmentEnabled = true, Rules = [Rule(RuleKind.DayBalance, new DayBalanceParams(1)), Rule(RuleKind.MaxConsecutiveWork, new MaxConsecutiveParams(maximum), Severity.Required), Rule(RuleKind.ShiftSpecific, new RestAfterShiftParams(I("night"), rest), Severity.Required)] };
        var dec = Confirm(Generator.Generate(new("2026-12", s, PatternPositions)).Draft!); var jan = Generator.Generate(new("2027-01", s, History: [dec]));
        Assert.DoesNotContain(jan.Evaluation!.Violations, v => v.Severity == Severity.Required); Assert.Equal(moves * 2, jan.Draft!.Cells.Count(c => c.Origin == CellOrigin.Adjusted));
        Assert.Equal(moves == 0 ? new[] { 24, 23, 23, 23 } : new[] { 22, 24, 24, 23 }, Counts(jan.Draft, "A", "B", "C", "D"));
    }
    [Fact] public void T22_RequiredBalanceWithAdjustmentOffIsConflict()
    {
        var s = Own() with { Carry = CarryMode.Equalize, Rules = [Rule(RuleKind.DayBalance, new DayBalanceParams(1), Severity.Required)] };
        var dec = Confirm(Generator.Generate(new("2026-12", s, OwnPositions)).Draft!); var r = Generator.Generate(new("2027-01", January(s), History: [dec]));
        Assert.Equal(GenerationStatus.PATTERN_CONFLICT, r.Status); Assert.Equal(Confidence.PATTERN_CONFLICT, r.Report!.Confidence);
    }
    [Fact] public void T51_NewMemberStartsAtGroupMinimumAndOldLedgerIsPreserved()
    {
        var s = Own() with { Carry = CarryMode.Equalize }; var dec = Confirm(Generator.Generate(new("2026-12", s, OwnPositions)).Draft!);
        s = January(s) with { Workers = s.Workers.Append(Worker("F")).ToArray(), Tracks = s.Tracks.Select(t => t with { QueueWorkerIds = t.QueueWorkerIds.Append(I("F")).ToArray() }).ToArray() };
        var r = Generator.Generate(new("2027-01", s, History: [dec])); var old = Assert.Single(dec.Baselines);
        Assert.Contains(r.Draft!.Baselines, l => l.GroupId == old.GroupId); var opening = r.Draft.Snapshot.OpeningBaselines.Single(l => l.MemberWorkerIds.Contains(I("F")));
        Assert.Equal(4, opening.Baselines.Single(b => b.WorkerId == I("F")).TotalShifts); Assert.Equal("2027-01", opening.LedgerStartMonth); Assert.Contains(r.Evaluation!.Notes, n => n.Code == "LEDGER_RESTART");
    }
}
