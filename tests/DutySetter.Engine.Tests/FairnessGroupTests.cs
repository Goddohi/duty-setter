namespace DutySetter.Engine.Tests;

public class FairnessGroupTests
{
    [Fact] public void T51_OverlappingPeopleInDifferentGroupsUseSeparateQuotas()
    {
        var s = Own(); s = Fair(s with { Carry = CarryMode.Equalize,
            Tracks = [s.Tracks[0] with { QueueWorkerIds = new[] { "A", "B", "C" }.Select(I).ToArray() }, s.Tracks[1] with { QueueWorkerIds = new[] { "C", "D" }.Select(I).ToArray() }],
            Workers = s.Workers.Select(w => w.Name == "C" ? w with { EmploymentStart = D(15) } : w.Name == "D" ? w with { UnavailableDates = [D(19)] } : w).ToArray(),
            Rules = [Rule(RuleKind.Unavailable, severity: Severity.Required), Rule(RuleKind.DailyStaffing, new DailyStaffingParams([]), Severity.Required), Rule(RuleKind.DayBalance, new DayBalanceParams(1))] });
        var r = Generator.Generate(new("2026-12", s, Seed: 3)); Assert.Equal(GenerationStatus.OK, r.Status);
        var ledgers = r.Draft!.Baselines; Assert.Equal(2, ledgers.Count);
        var week = ledgers.Single(l => l.MemberWorkerIds.Contains(I("A"))); var sat = ledgers.Single(l => l.MemberWorkerIds.Contains(I("D")));
        Assert.Equal(new[] { 8, 7, 7 }, new[] { "A", "B", "C" }.Select(n => week.Baselines.Single(b => b.WorkerId == I(n)).TotalShifts));
        Assert.Equal(new[] { 2, 2 }, new[] { "C", "D" }.Select(n => sat.Baselines.Single(b => b.WorkerId == I(n)).TotalShifts)); Assert.Equal(26, r.Draft.Cells.Count(c => c.State == CellState.Shift));
    }
    [Fact] public void T51_TwoSlotLeaveOpportunityCapsCreditAtTwo()
    {
        var s = F6().Settings; s = s with { Carry = CarryMode.Equalize, AllowMultipleShiftsPerDay = true, Rules = s.Rules.Append(Rule(RuleKind.Unavailable, severity: Severity.Required)).ToArray(),
            Workers = s.Workers.Select(w => w.Name == "W6" ? w with { EmploymentStart = D(1), EmploymentEnd = D(1), UnavailableDates = Enumerable.Range(1, 31).Select(D).ToArray() } : w).ToArray() };
        var r = Generator.Generate(new("2026-12", s, Seed: 3)); Assert.Equal(2, Assert.Single(r.Draft!.Baselines).Baselines.Single(b => b.WorkerId == I("W6")).LeaveCredit);
    }
    [Theory] [InlineData("total")] [InlineData("weekend")] [InlineData("type")] [InlineData("hours")]
    public void T18_DisabledCriterionExcludedFromGenerationAndWarnings(string disabled)
    {
        var s = F6().Settings; var f = s.Fairness;
        s = s with { Fairness = new(f.Total with { Enabled = disabled != "total" }, f.WeekendHoliday with { Enabled = disabled != "weekend" }, f.PerShiftType with { Enabled = disabled != "type" }, f.Hours with { Enabled = disabled != "hours" }) };
        var r = Generator.Generate(new("2026-12", s, Seed: 3)); Assert.Equal(GenerationStatus.OK, r.Status); Assert.DoesNotContain(r.Evaluation!.Violations, v => v.Kind == RuleKind.Fairness);
    }
    [Fact] public void T21_FairnessIgnoresTheInputPointerForPlacementAndCarriesTheActualLastTurn()
    {
        var s = Fair(Own()); var a = Generator.Generate(new("2026-12", s, OwnPositions));
        var alternate = OwnPositions with { QueueNext = new Dictionary<string, string> { [I("week")] = I("E"), [I("sat")] = I("B") }, QueueDeferred = new Dictionary<string, IReadOnlyList<DeferredTurn>> { [I("week")] = [new(I("D"), D(1), 3)] } };
        var b = Generator.Generate(new("2026-12", s, alternate));
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(a.Draft!.Cells), System.Text.Json.JsonSerializer.Serialize(b.Draft!.Cells));
        Assert.DoesNotContain(b.Draft.Cells, c => c.FulfillsDeferredTurn);
        Assert.Equal("C",Names(b.Draft,31,"week"));
        Assert.Equal(I("D"),a.Draft.EndPositions.QueueNext[I("week")]);
        Assert.Equal(I("D"),b.Draft.EndPositions.QueueNext[I("week")]);
    }
    [Fact] public void T51_OffExceptionAndZeroDemandNeverProduceLeaveCredit()
    {
        var s = Own(); s = s with { Carry = CarryMode.Equalize, Rules = [Rule(RuleKind.Unavailable, severity: Severity.Required)],
            Workers = s.Workers.Select(w => w with { UnavailableDates = [D(6), D(9)] }).ToArray(), DateExceptions = [new(D(9), DateExceptionKind.Work, [I("week")], [new(I("week"), I("weekday"), 0)])] };
        var r = Generator.Generate(new("2026-12", s, OwnPositions)); Assert.All(r.Draft!.Baselines.SelectMany(l => l.Baselines), b => Assert.Equal(0, b.LeaveCredit));
    }
    [Fact] public void T45_EqualizationCannotRemoveFulfilledDeferredShift()
    {
        var s = OnlyWeek(Own(), ["A", "B", "C"]); s = s with { Carry = CarryMode.Equalize, Tracks = [s.Tracks[0] with { LeaveTurnPolicy = LeaveTurnPolicy.ReturnFirst }], Rules = [Rule(RuleKind.Unavailable, severity: Severity.Required), Rule(RuleKind.DayBalance, new DayBalanceParams(1))],
            Workers = s.Workers.Select(w => w.Name == "B" ? w with { UnavailableDates = [D(31)] } : w).ToArray(), DateExceptions = Enumerable.Range(1, 30).Select(d => new DateException(D(d), DateExceptionKind.Off, [], [])).ToArray() };
        var p = OwnPositions with { QueueNext = new Dictionary<string, string> { [I("week")] = I("B") } };
        var dec = Confirm(Generator.Generate(new("2026-12", s, p)).Draft!);
        dec = dec with { Baselines = dec.Baselines.Select(l => l with { Baselines = l.Baselines.Select(b => b.WorkerId == I("B") ? b with { TotalShifts = 30, WorkDays = 30 } : b).ToArray() }).ToArray() };
        var jan = Generator.Generate(new("2027-01", January(s) with { DateExceptions = [], AdjustmentEnabled = true }, History: [dec]));
        Assert.Contains(jan.Draft!.Cells, c => c.Date.Day == 4 && c.WorkerId == I("B") && c.FulfillsDeferredTurn && c.Origin != CellOrigin.Adjusted);
    }
}
