using System.Diagnostics;
using Xunit.Abstractions;

namespace DutySetter.Domain.Tests;

public class PerformanceTests(ITestOutputHelper output)
{
    [Fact] public void F30_EvaluatorMeasurement()
    {
        var s=Basic(30) with{ShiftTypes=[Shift("morning"),Shift("mid",8,"14:00","22:00"),Shift("night",10,"22:00","06:00")],DayClasses=Enum.GetValues<DayClass>().Select(c=>new DayClassConfig(c,true)).ToArray()};
        var cells=new List<RosterCell>();
        for(int day=1;day<=31;day++)
        {
            bool weekend=D(day).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || day==25;
            var counts=weekend?new[]{4,3,3}:new[]{8,6,4};int n=0;
            for(int shift=0;shift<3;shift++)for(int slot=0;slot<counts[shift];slot++,n++)
                cells.Add(new(D(day),s.Workers[(day+n)%30].Id,s.ShiftTypes[shift].Id,null,CellState.Shift,CellOrigin.Generated));
        }
        Assert.Equal(486,cells.Count);
        s=s with{Workers=s.Workers.Select((w,i)=>w with{UnavailableDates=[D(i%31+1),D((i+7)%31+1)]}).ToArray(),Rules=[Rule(RuleKind.Unavailable),Rule(RuleKind.MaxConsecutiveWork,new MaxConsecutiveParams(6)),Rule(RuleKind.ShiftSpecific,new RestAfterShiftParams(I("night"),1)),Rule(RuleKind.Fairness)],Fairness=new(new(true,1),new(true,1),new(true,1),new(true,600))};
        var ctx=Context(s);var view=new RosterView(cells);RosterEvaluator.Evaluate(view,ctx);
        var watch=Stopwatch.StartNew();var result=RosterEvaluator.Evaluate(view,ctx);watch.Stop();
        output.WriteLine($"F30 486 slots / 30 workers: Evaluate={watch.Elapsed.TotalMilliseconds:F3}ms, violations={result.Violations.Count}");
        Assert.True(watch.Elapsed.TotalMilliseconds<50,$"Measured {watch.Elapsed.TotalMilliseconds:F3}ms");
    }
}
