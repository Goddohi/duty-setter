namespace DutySetter.Domain.Tests;

public class F6MetricsTests
{
    [Fact] public void T18_F6ContractMetrics()
    {
        var (s,view)=F6();var ctx=Context(s);var metrics=FairnessMetrics.Calculate(view,ctx,Assert.Single(ctx.FairnessGroups));
        Assert.Equal(62,view.Shifts.Count);Assert.Equal(new[]{11,11,10,10,10,10},Enumerable.Range(1,6).Select(i=>metrics.Single(m=>m.WorkerId==I("W"+i)).TotalShifts));
        Assert.All(metrics,m=>Assert.Equal(3,m.WeekendHoliday));
        Assert.Equal(8,metrics.Max(m=>m.Hours)-metrics.Min(m=>m.Hours));
        foreach(var shift in s.ShiftTypes) Assert.Equal(1,metrics.Max(m=>m.PerShift[shift.Id])-metrics.Min(m=>m.PerShift[shift.Id]));
        Assert.Empty(RosterEvaluator.Evaluate(view,ctx).Violations);
    }
    [Theory] [InlineData("total")] [InlineData("weekend")] [InlineData("type")] [InlineData("hours")]
    public void T18_TurningOffOneCriterionExcludesIt(string disabled)
    {
        var (s,view)=F6();var before=view.Cells.Single(c=>c.Date==D(5)&&c.ShiftTypeId==I("open"));
        view=view.Apply(new([new(before,before with{WorkerId=I("W1")})]));
        s=s with{Fairness=new(new(disabled!="total",0),new(disabled!="weekend",0),new(disabled!="type",0),new(disabled!="hours",0))};
        var violations=new FairnessRule(Rule(RuleKind.Fairness)).Evaluate(view,Context(s)).ToArray();
        var label=disabled switch{"total"=>"총 근무 횟수","weekend"=>"주말·공휴일","type"=>"유형별:",_=>"근무 시간"};
        Assert.DoesNotContain(violations,v=>v.MessageKo.Contains(label,StringComparison.Ordinal));
    }
    [Fact] public void T21_FairnessQueuesDoNotRequirePointers()
    { Assert.Empty(SettingsValidator.ValidatePositions(Own() with{Mode=ScheduleMode.Fairness},EmptyPositions)); }
}
