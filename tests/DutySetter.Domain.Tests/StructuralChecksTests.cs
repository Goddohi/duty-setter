namespace DutySetter.Domain.Tests;

public class StructuralChecksTests
{
    [Fact] public void CandidatesAndMovesEnforceStructuralConstraints()
    {
        var rule=new StructuralChecks();var ctx=Context(Basic());var cell=Cell(1);var cand=new Candidate(cell.Date,cell.WorkerId!,cell.ShiftTypeId!,null);
        Assert.True(rule.CanAssign(new PartialRoster([]),cand,ctx).Allowed);
        Assert.False(rule.CanAssign(new PartialRoster([cell]),cand,ctx).Allowed);
        Assert.False(rule.CanAssign(new PartialRoster([cell]),cand with{ShiftTypeId=I("night")},ctx).Allowed);
        var view=new RosterView([cell]);var move=new RosterMove([new(cell,cell with{WorkerId=I("missing")})]);
        Assert.Equal(1,rule.CheckMove(view,move,ctx).ByRuleId["EMPLOYMENT_PERIOD"]);
        Assert.Throws<ArgumentException>(()=>view.Apply(new([new(Cell(2),null)])));
    }
    [Fact] public void TimingNotesAndDuplicateIntervals()
    {
        var s=Basic() with{ShiftTypes=[Shift("morning",start:null,end:null)],Rules=[]};
        Assert.Contains(RosterEvaluator.Evaluate(new RosterView([Cell(1)]),Context(s)).Notes,n=>n.Code=="MISSING_SHIFT_TIME");
        Assert.Empty(RosterEvaluator.Evaluate(new RosterView([]),Context(s)).Violations);
    }
}
