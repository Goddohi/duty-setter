namespace DutySetter.Domain.Tests;

public class PatternRuleTests
{
    [Fact] public void T37_SequentialManualChangeAndAdjustedWildcard()
    {
        var s=Pattern();var view=PatternCells();var before=view.Cells.Single(c=>c.WorkerId==I("A")&&c.Date==D(3));
        var changed=view.Apply(new([new(before,before with{ShiftTypeId=I("night"),Origin=CellOrigin.Manual})]));
        var rule=new PatternOrderRule(Rule(RuleKind.PatternOrder));var ctx=Context(s,positions:PatternPositions);
        var v=Assert.Single(rule.Evaluate(changed,ctx));Assert.Equal(D(3),Assert.Single(v.Dates));
        var adjusted=view.Apply(new([new(before,before with{ShiftTypeId=I("night"),Origin=CellOrigin.Adjusted})]));Assert.Empty(rule.Evaluate(adjusted,ctx));
    }
    [Fact] public void T14_FairnessOffLengthNotEvaluatedSingleStepDisabledAndRepeatedPaths()
    {
        var s=Pattern() with{Mode=ScheduleMode.Fairness};var t=s.Tracks[0] with{PatternWorkerIds=[I("A")],Steps=[new(I("morning"),1),new(null,3)]};
        s=s with{Tracks=[t]};var view=new RosterView([Cell(1,track:"pattern"),Cell(2,track:"pattern",state:CellState.PatternOff),Cell(3,track:"pattern")]);
        var rule=new PatternRunLengthRule(Rule(RuleKind.PatternRunLength));Assert.Empty(rule.Evaluate(view,Context(s)));
        Assert.Empty(rule.Evaluate(new RosterView([Cell(1,track:"pattern"),Cell(2,track:"pattern")]),Context(s with{Tracks=[t with{Steps=[new(I("morning"),1)]}]})));
        t=t with{Steps=[new(I("morning"),1),new(I("mid"),1),new(I("morning"),2),new(I("night"),1)]};s=s with{Tracks=[t]};
        view=new RosterView([Cell(1,track:"pattern"),Cell(2,"A","mid","pattern"),Cell(3,track:"pattern"),Cell(4,track:"pattern"),Cell(5,"A","night","pattern")]);
        Assert.Empty(rule.Evaluate(view,Context(s)));Assert.Empty(new PatternOrderRule(Rule(RuleKind.PatternOrder)).Evaluate(view,Context(s)));
    }
    [Fact] public void CompletedInteriorRunsMustHaveExpectedLength()
    {
        var s=Pattern() with{Mode=ScheduleMode.Fairness};
        var view=new RosterView([Cell(1,"A","mid","pattern"),Cell(2,"A","night","pattern"),Cell(3,track:"pattern"),Cell(4,"A","mid","pattern")]);
        Assert.NotEmpty(new PatternRunLengthRule(Rule(RuleKind.PatternRunLength)).Evaluate(view,Context(s)));
    }
    [Fact] public void OpeningPositionAndHistoryConstrainFirstSegment()
    {
        var s=Pattern() with{Mode=ScheduleMode.Fairness};var ctx=Context(s,positions:PatternPositions);
        var wrong=new RosterView([Cell(1,"A","night","pattern"),Cell(2,"A","night","pattern")]);
        Assert.NotEmpty(new PatternOrderRule(Rule(RuleKind.PatternOrder)).Evaluate(wrong,ctx));
        var shortened=new RosterView([Cell(1,track:"pattern"),Cell(2,"A","mid","pattern")]);
        Assert.NotEmpty(new PatternRunLengthRule(Rule(RuleKind.PatternRunLength)).Evaluate(shortened,ctx));
        var rule=new PatternRunLengthRule(Rule(RuleKind.PatternRunLength));
        Assert.False(rule.CanAssign(new PartialRoster([Cell(1,track:"pattern")]),new(D(2),I("A"),I("mid"),I("pattern")),ctx).Allowed);
    }
}
