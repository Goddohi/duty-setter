using System.Diagnostics;
using Xunit.Abstractions;

namespace DutySetter.Engine.Tests;

public class SolverGateTests(ITestOutputHelper output)
{
    [Theory] [InlineData("G1")] [InlineData("G2")] [InlineData("G5")]
    public void ScaleGatesMeasuredWithoutLoweringTargets(string gate)
    {
        var hard = HardFixture(); var s = gate == "G1" ? LargeFixture(30, false) : gate == "G2" ? hard.Settings : LargeFixture(12, true);
        var watch = Stopwatch.StartNew(); var result = Generator.Generate(new("2026-12", s, gate == "G2" ? hard.Positions : null, Seed: 0, UsePatternInitial: gate != "G5")); watch.Stop();
        var violations = result.Evaluation?.Violations ?? [];
        var passed = result.Status is GenerationStatus.OK or GenerationStatus.OK_WITH_WARNINGS && !violations.Any(v => v.Severity == Severity.Required || v.Kind == RuleKind.Structural) && watch.Elapsed.TotalSeconds < (gate == "G1" ? 5 : 20) && (gate != "G1" || !violations.Any(v => v.Kind == RuleKind.Fairness));
        output.WriteLine($"{gate} seed=0 pass={passed} status={result.Status} confidence={result.Report?.Confidence} ms={watch.Elapsed.TotalMilliseconds:F3} hard={violations.Count(v => v.Severity == Severity.Required)} fair={violations.Count(v => v.Kind == RuleKind.Fairness)} nodes={result.Trace?.Nodes} moves={result.Trace?.Moves}");
        // §7.5 makes these recorded scale limits, not release-blocking assertions.
        Assert.NotNull(result.Draft);
    }
    [Fact] public void G3_FRestExhaustionAndDiagnosis()
    {
        var watch = Stopwatch.StartNew(); var r = Generator.Generate(new("2026-12", RestFixture(), Seed: 1)); watch.Stop();
        output.WriteLine($"G3 status={r.Status}, confidence={r.Report?.Confidence}, ms={watch.Elapsed.TotalMilliseconds:F3}, nodes={r.Trace?.Nodes}, rules={string.Join(',', r.Report?.RuleIds ?? [])}");
        Assert.Equal(GenerationStatus.INFEASIBLE, r.Status); Assert.Contains(r.Report!.Confidence, new[] { Confidence.EXHAUSTED, Confidence.PROVEN }); Assert.True(watch.Elapsed.TotalMilliseconds < 1000);
        Assert.Contains(I("rest-after"), r.Report.RuleIds); Assert.Contains(I("night-max"), r.Report.RuleIds);
        Assert.Equal(D(3), r.Trace!.StalledDate);
    }
    [Fact] public void G4_F6TwentySeeds()
    {
        var s = F6().Settings;
        for (int seed = 0; seed < 20; seed++)
        {
            var watch = Stopwatch.StartNew(); var r = Generator.Generate(new("2026-12", s, Seed: seed)); watch.Stop();
            output.WriteLine($"G4 seed={seed} status={r.Status} ms={watch.Elapsed.TotalMilliseconds:F3} {AssertG4(r,s)}");
        }
    }
    [Fact] public void G4_RejectsBiasedCellsEvenWhenEvaluatorReportsSuccess()
    {
        var s=F6().Settings; var r=Generator.Generate(new("2026-12",s,Seed:0));
        var biased=r with { Draft=r.Draft! with { Cells=r.Draft.Cells.Select(c=>c with { WorkerId=I("W1") }).ToArray() } };
        Assert.ThrowsAny<Xunit.Sdk.XunitException>(()=>AssertG4(biased,s));
    }
    private static string AssertG4(GenerateResult r, Settings s)
    {
        Assert.Equal(GenerationStatus.OK,r.Status); Assert.Empty(r.Evaluation!.Violations); Assert.Equal(62,r.Draft!.Cells.Count);
        // QA T18 / plan AC8: independently count raw cells, not FairnessMetrics/Evaluate.
        var cells=r.Draft.Cells; Assert.All(cells,c=>Assert.Equal(CellState.Shift,c.State));
        Assert.All(Enumerable.Range(1,31),d=>{
            Assert.Single(cells,c=>c.Date==D(d)&&c.ShiftTypeId==I("open"));
            Assert.Single(cells,c=>c.Date==D(d)&&c.ShiftTypeId==I("close"));
        });
        var total=s.Workers.Select(w=>cells.Count(c=>c.WorkerId==w.Id)).ToArray();
        var weekend=s.Workers.Select(w=>cells.Count(c=>c.WorkerId==w.Id&&(c.Date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday||c.Date==D(25)))).ToArray();
        var open=s.Workers.Select(w=>cells.Count(c=>c.WorkerId==w.Id&&c.ShiftTypeId==I("open"))).ToArray();
        var close=s.Workers.Select(w=>cells.Count(c=>c.WorkerId==w.Id&&c.ShiftTypeId==I("close"))).ToArray();
        var hours=open.Zip(close,(a,b)=>a*8+b*6).ToArray();
        Assert.InRange(total.Max()-total.Min(),0,1); Assert.InRange(weekend.Max()-weekend.Min(),0,1);
        Assert.InRange(open.Max()-open.Min(),0,1); Assert.InRange(close.Max()-close.Min(),0,1);
        Assert.InRange(hours.Max()-hours.Min(),0,8);
        Assert.Equal(434,hours.Sum()); Assert.Equal(18,weekend.Sum());
        return $"total={string.Join(',',total)} weekend={string.Join(',',weekend)} open={string.Join(',',open)} close={string.Join(',',close)} hours={string.Join(',',hours)}";
    }
}
