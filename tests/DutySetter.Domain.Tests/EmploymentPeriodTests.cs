namespace DutySetter.Domain.Tests;

public class EmploymentPeriodTests
{
    [Theory] [InlineData(1,false)] [InlineData(2,true)] [InlineData(3,true)] [InlineData(4,false)]
    public void T40_InclusiveBounds(int day, bool expected) => Assert.Equal(expected, EmploymentPeriod.Contains(Worker("A") with { EmploymentStart=D(2),EmploymentEnd=D(3) },D(day)));
    [Fact] public void T41_StartDateControlsOvernight()
    {
        var w = Worker("A") with { EmploymentStart = D(2), EmploymentEnd = D(2) };
        Assert.True(EmploymentPeriod.Contains(w,D(2))); Assert.False(EmploymentPeriod.Contains(w,D(3)));
        var s = Basic(1) with { Workers = [w] };
        var v = new StructuralChecks().Evaluate(new RosterView([Cell(2,"A","night"),Cell(3,"A","night")]),Context(s)).Where(v => v.RuleId=="EMPLOYMENT_PERIOD").ToArray();
        Assert.Equal(D(3),Assert.Single(Assert.Single(v).Dates));
    }
}
