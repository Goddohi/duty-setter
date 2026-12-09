using System.Diagnostics;
using Xunit.Abstractions;

namespace DutySetter.Engine.Tests;

public class PerformanceTests(ITestOutputHelper output)
{
    [Fact] public void OwnUseAndBudgetFailureMeasurements()
    {
        var watch = Stopwatch.StartNew(); var own = Generator.Generate(new("2026-12", Own(), OwnPositions)); watch.Stop();
        output.WriteLine($"F-OWN Generate={watch.Elapsed.TotalMilliseconds:F3}ms, status={own.Status}"); Assert.True(watch.Elapsed.TotalMilliseconds < 1000);
        watch.Restart(); var failed = Generator.Generate(new("2026-12", LargeFixture(30, false), Budget: new(Nodes: 10))); watch.Stop();
        output.WriteLine($"F-30 failure diagnosis={watch.Elapsed.TotalMilliseconds:F3}ms, confidence={failed.Report?.Confidence}, nodes={failed.Trace?.Nodes}"); Assert.True(watch.Elapsed.TotalMilliseconds < 15000); Assert.Equal(Confidence.BUDGET, failed.Report!.Confidence); Assert.Equal(10, failed.Trace!.Nodes);
    }
}
