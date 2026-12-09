using DutySetter.Engine.Carry;
using Xunit.Abstractions;

namespace DutySetter.Engine.Tests;

public class BalanceLedgerTests(ITestOutputHelper output)
{
    [Theory] [InlineData(false)] [InlineData(true)]
    public void T26_LeaveCreditAndNextMonthQuotas(bool correct)
    {
        var s = F6().Settings; s = s with { Carry = CarryMode.Equalize, CorrectLeaveDaysNextMonth = correct,
            Workers = s.Workers.Select(w => w.Name == "W6" ? w with { UnavailableDates = Enumerable.Range(1, 31).Select(D).ToArray() } : w).ToArray(),
            Rules = s.Rules.Append(Rule(RuleKind.Unavailable, severity: Severity.Required)).Append(Rule(RuleKind.DayBalance, new DayBalanceParams(1))).ToArray() };
        var dec = Generator.Generate(new("2026-12", s, Seed: 3)); Assert.NotNull(dec.Draft);
        Assert.Equal(new[] { 13, 13, 12, 12, 12, 0 }, Counts(dec.Draft!, "W1", "W2", "W3", "W4", "W5", "W6"));
        var ledger = Assert.Single(dec.Draft!.Baselines); Assert.Equal(correct ? 0 : 10, ledger.Baselines.Single(b => b.WorkerId == I("W6")).LeaveCredit);
        var janSettings = January(s) with { Workers = s.Workers.Select(w => w with { UnavailableDates = [] }).ToArray() };
        var jan = Generator.Generate(new("2027-01", janSettings, History: [Confirm(dec.Draft)], Seed: 3));
        output.WriteLine($"T26 correct={correct} status={jan.Status} counts={string.Join(',', Counts(jan.Draft!, "W1", "W2", "W3", "W4", "W5", "W6"))}");
        Assert.Equal(correct ? new[] { 7, 7, 9, 9, 9, 21 } : new[] { 9, 9, 11, 10, 10, 13 }, Counts(jan.Draft!, "W1", "W2", "W3", "W4", "W5", "W6"));
    }
    [Fact] public void F6_SixMonthEqualizationTargets()
    {
        var s = F6().Settings with { Carry = CarryMode.Equalize }; s = s with { Rules = s.Rules.Append(Rule(RuleKind.DayBalance, new DayBalanceParams(1))).ToArray() };
        int[][] expected = [[11, 11, 10, 10, 10, 10], [9, 9, 11, 11, 11, 11], [10, 10, 9, 9, 9, 9], [11, 11, 10, 10, 10, 10], [9, 9, 11, 11, 10, 10], [11, 11, 9, 9, 11, 11]];
        var history = new List<ConfirmedRoster>();
        for (int m = 0; m < 6; m++)
        {
            var date = new DateOnly(2026, 12, 1).AddMonths(m); var month = date.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);
            var r = Generator.Generate(new(month, s, History: history, Seed: 3)); Assert.NotNull(r.Draft);
            output.WriteLine($"month={month}, actual={string.Join(',', Counts(r.Draft!, "W1", "W2", "W3", "W4", "W5", "W6"))}");
            Assert.Equal(expected[m], Counts(r.Draft!, "W1", "W2", "W3", "W4", "W5", "W6")); history.Add(Confirm(r.Draft!));
        }
    }
    [Fact] public void T51_GroupsAndCreditUseActualOpportunities()
    {
        var s = Own() with { Carry = CarryMode.Equalize, Tracks = [Own().Tracks[0] with { QueueWorkerIds = new[] { "A", "B", "C" }.Select(I).ToArray() }, Own().Tracks[1] with { QueueWorkerIds = new[] { "C", "D" }.Select(I).ToArray() }], Rules = [Rule(RuleKind.Unavailable, severity: Severity.Required)] };
        s = s with { Workers = s.Workers.Select(w => w.Name == "C" ? w with { EmploymentStart = D(15) } : w.Name == "D" ? w with { UnavailableDates = [D(19)] } : w).ToArray() };
        var p = OwnPositions with { QueueNext = new Dictionary<string, string> { [I("week")] = I("A"), [I("sat")] = I("C") } };
        var r = Generator.Generate(new("2026-12", s, p)); Assert.Equal(2, r.Draft!.Baselines.Count); Assert.Equal(r.Draft.Cells.Count(c => c.State == CellState.Shift), r.Draft.Baselines.Sum(g => g.Baselines.Sum(b => b.TotalShifts)));
        Assert.DoesNotContain(r.Draft.Baselines.SelectMany(g => g.Baselines), b => b.WorkerId == I("E"));
    }
}
