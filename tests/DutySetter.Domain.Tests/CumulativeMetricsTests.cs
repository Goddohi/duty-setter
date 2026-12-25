namespace DutySetter.Domain.Tests;

public class CumulativeMetricsTests
{
    [Theory] [InlineData(false,1)] [InlineData(true,0)]
    public void CreditsAreSeparateFromActualAndOptionalForBalance(bool correctLeave,int expected)
    {
        var s=Own() with{Carry=CarryMode.Equalize,CorrectLeaveDaysNextMonth=correctLeave};var group=Assert.Single(FairnessGroupBuilder.Build(s,"2026-12"));
        var ledger=new FairnessGroupLedger(group.GroupId,group.MemberWorkerIds,"2026-11",s.Workers.Select(w=>new FairnessBaseline(w.Id,2,2,1,new Dictionary<string,int>{[I("weekday")]=2},16,w.Name=="A"?3:0)).ToArray());
        var ctx=Context(s,ledger:[ledger]);var metrics=FairnessMetrics.Calculate(new RosterView([Cell(1,"A","weekday","week")]),ctx,group,true);
        var a=metrics.Single(m=>m.WorkerId==I("A"));Assert.Equal(3,a.TotalShifts);Assert.Equal(3,a.WorkDays);Assert.Equal(24,a.Hours);Assert.Equal(1,a.WeekendHoliday);Assert.Equal(3,a.PerShift[I("weekday")]);
        var balance=new DayBalanceRule(Rule(RuleKind.DayBalance,new DayBalanceParams(1)));
        Assert.Equal(expected,balance.Evaluate(new RosterView([Cell(1,"A","weekday","week")]),ctx).Count());
    }
    [Theory] [InlineData("total")] [InlineData("weekend")] [InlineData("type")] [InlineData("hours")]
    public void EachFairnessCriterionCanBeEnabledAlone(string criterion)
    {
        var s=Own() with{Fairness=new(new(criterion=="total",0),new(criterion=="weekend",0),new(criterion=="type",0),new(criterion=="hours",0))};
        var view=new RosterView([Cell(5,"A","saturday","sat")]);var rule=new FairnessRule(Rule(RuleKind.Fairness));
        Assert.Single(rule.Evaluate(view,Context(s)));
    }
    [Fact] public void PatternWithZeroDemandIsValidAndPositiveDemandEvaluatesShortage()
    {
        var s=Pattern();var track=s.Tracks[0] with{Steps=[new(null,1)]};s=s with{Tracks=[track],Rules=[]};
        Assert.Empty(SettingsValidator.ValidateForGeneration(s,"2026-12"));Assert.All(DayResolver.ResolveMonth("2026-12",s),d=>Assert.Empty(d.Tracks));
        var staffing=Rule(RuleKind.DailyStaffing,new DailyStaffingParams(Enum.GetValues<DayClass>().Select(c=>new StaffingDemand(c,track.Id,I("morning"),1)).ToArray()));s=s with{Rules=[staffing]};
        Assert.Equal(31,new StaffingRule(staffing).Evaluate(new RosterView([]),Context(s)).Count());
    }
}
