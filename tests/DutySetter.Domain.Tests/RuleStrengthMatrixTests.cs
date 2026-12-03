namespace DutySetter.Domain.Tests;

public class RuleStrengthMatrixTests
{
    [Theory]
    [InlineData(ScheduleMode.Sequential,Severity.Required)] [InlineData(ScheduleMode.Sequential,Severity.Recommended)]
    [InlineData(ScheduleMode.Fairness,Severity.Required)] [InlineData(ScheduleMode.Fairness,Severity.Recommended)]
    public void T37_AllRuleFamiliesPreserveStrengthAndAreInactiveWhenOff(ScheduleMode mode,Severity severity)
    {
        var s=Pattern() with{Mode=mode,Carry=CarryMode.Equalize,Workers=Pattern().Workers.Select(w=>w with{UnavailableDates=[D(1)]}).ToArray(),Fairness=new(new(true,0),new(true,0),new(true,0),new(true,0))};
        var configs=new[]{Rule(RuleKind.DailyStaffing,new DailyStaffingParams([])),Rule(RuleKind.Fairness),Rule(RuleKind.Unavailable),Rule(RuleKind.MaxConsecutiveWork,new MaxConsecutiveParams(1)),Rule(RuleKind.PatternOrder),Rule(RuleKind.PatternRunLength),Rule(RuleKind.ShiftSpecific,new ShiftMaxConsecutiveParams(I("morning"),1)),Rule(RuleKind.ShiftSpecific,new RestAfterShiftParams(I("night"),3)),Rule(RuleKind.ShiftSpecific,new ForbiddenNextParams(I("morning"),I("morning"))),Rule(RuleKind.ShiftSpecific,new AllowedWorkersParams(I("morning"),[])),Rule(RuleKind.MinRestHours,new MinRestParams(1440)),Rule(RuleKind.DayBalance,new DayBalanceParams(0)),Rule(RuleKind.WorkRelation,new WorkRelationParams(RelationKind.Separate,I("A"),I("B"),null,null))};
        var view=PatternCells();var before=view.Cells.Single(c=>c.WorkerId==I("A")&&c.Date==D(3));view=view.Apply(new([new(before,before with{ShiftTypeId=I("night"),Origin=CellOrigin.Manual})]));
        var ctx=Context(s,positions:PatternPositions);
        foreach(var config in configs)
        {
            var enabled=RosterEvaluator.CreateRule(config with{Severity=severity});Assert.All(enabled.Evaluate(view,ctx),v=>Assert.Equal(severity,v.Severity));
            var disabled=RosterEvaluator.CreateRule(config with{Enabled=false});Assert.Empty(disabled.Evaluate(view,ctx));
            Assert.True(disabled.CanAssign(new PartialRoster(view.Cells),new(D(15),I("A"),I("morning"),I("pattern")),ctx).Allowed);
            Assert.All(disabled.CheckMove(view,new([new(view.Cells[0],null)]),ctx).ByRuleId.Values,v=>Assert.Equal(0,v));
        }
    }
}
