namespace DutySetter.Domain.Tests;

public class WorkRelationRuleTests
{
    [Theory]
    [InlineData(RelationKind.Together, "A", null, 1)] [InlineData(RelationKind.Together,"A","B",0)]
    [InlineData(RelationKind.Together,"B","C",1)] [InlineData(RelationKind.Separate,"A","B",1)]
    [InlineData(RelationKind.Separate,"A","C",0)] [InlineData(RelationKind.Together,"C",null,0)]
    public void T46_T47_TruthTable(RelationKind kind,string first,string? second,int expected)
    {
        var config=Rule(RuleKind.WorkRelation,new WorkRelationParams(kind,I("A"),I("B"),null,null));
        var roster=new RosterView(second is null?[Cell(1,first)]:[Cell(1,first),Cell(1,second)]);var ctx=Context(Basic());
        var rule=new WorkRelationRule(config);var v=rule.Evaluate(roster,ctx).ToArray();Assert.Equal(expected,v.Length);
        if(expected>0)
        {
            Assert.Equal(new[]{I("A"),I("B")}.Order(StringComparer.Ordinal),v[0].WorkerIds);
            Assert.All(v[0].Cells,c=>Assert.Contains(roster.Cells,x=>x.WorkerId==c.WorkerId));
            Assert.Contains(kind==RelationKind.Together?"같이 근무 조건이 어긋납니다":"분리 근무 조건에 어긋납니다",v[0].MessageKo,StringComparison.Ordinal);
        }
        Assert.Empty(new WorkRelationRule(config with{Enabled=false}).Evaluate(roster,ctx));
    }
    [Theory] [InlineData(false)] [InlineData(true)]
    public void T48_CrossTrackTimesDoNotAffectRelation(bool nonOverlapping)
    {
        var s=Own();var view=new RosterView([Cell(1,"A","weekday","week"),Cell(1,"B","saturday","sat")]);
        if(nonOverlapping)
        {
            // QA T48: morning A / evening B on the same calendar date, disjoint intervals.
            s=s with { ShiftTypes=[Shift("weekday",8,"06:00","14:00"),Shift("saturday",8,"14:00","22:00")] };
            Assert.Equal(new TimeOnly(6,0),s.ShiftTypes[0].Start); Assert.Equal(new TimeOnly(14,0),s.ShiftTypes[0].End);
            Assert.Equal(new TimeOnly(14,0),s.ShiftTypes[1].Start); Assert.Equal(new TimeOnly(22,0),s.ShiftTypes[1].End);
        }
        foreach(var kind in Enum.GetValues<RelationKind>())
        {
            var r=new WorkRelationRule(Rule(RuleKind.WorkRelation,new WorkRelationParams(kind,I("A"),I("B"),null,null)));
            var violations=r.Evaluate(view,Context(s)).ToArray();
            Assert.Equal(kind==RelationKind.Separate?1:0,violations.Length);
            if(kind==RelationKind.Separate)
            {
                var v=Assert.Single(violations); Assert.Equal(new[]{D(1)},v.Dates);
                Assert.Equal(new[]{new CellRef(D(1),I("A"),I("weekday"),null),new CellRef(D(1),I("B"),I("saturday"),null)},v.Cells);
            }
        }
    }
    [Fact] public void T49_TransitiveTogetherNontransitiveSeparateAndDateBounds()
    {
        foreach(var kind in Enum.GetValues<RelationKind>())
        {
            var rules=new[]{Rule(RuleKind.WorkRelation,new WorkRelationParams(kind,I("A"),I("B"),D(2),D(3)),id:I("AB")),Rule(RuleKind.WorkRelation,new WorkRelationParams(kind,I("B"),I("C"),D(2),D(3)),id:I("BC"))};
            var s=Basic() with{Rules=rules};
            var view=new RosterView(Enumerable.Range(1,4).SelectMany(d=>kind==RelationKind.Together?new[]{Cell(d,"A"),Cell(d,"B")}:new[]{Cell(d,"A"),Cell(d,"C")}));
            var v=RosterEvaluator.Evaluate(view,Context(s)).Violations.Where(v=>v.Kind==RuleKind.WorkRelation).ToArray();
            Assert.Equal(kind==RelationKind.Together?2:0,v.Length);
            if(kind==RelationKind.Together) Assert.Equal(new[]{D(2),D(3)},v.SelectMany(v=>v.Dates));
        }
    }
    [Fact] public void TogetherCanAssignWaitsForDayCompletionButRejectsImpossiblePartner()
    {
        var r=new WorkRelationRule(Rule(RuleKind.WorkRelation,new WorkRelationParams(RelationKind.Together,I("A"),I("B"),null,null)));
        var ctx=Context(Basic()); var cand=new Candidate(D(1),I("A"),I("morning"),null);
        Assert.True(r.CanAssign(new PartialRoster([]),cand,ctx).Allowed);
        Assert.False(r.CheckDayComplete(new PartialRoster([Cell(1)]),D(1),ctx).Allowed);
        Assert.True(r.CheckDayComplete(new PartialRoster([Cell(1),Cell(1,"B")]),D(1),ctx).Allowed);
        var s=Basic() with{Workers=Basic().Workers.Select(w=>w.Id==I("B")?w with{EmploymentStart=D(2)}:w).ToArray()};
        Assert.False(r.CanAssign(new PartialRoster([]),cand,Context(s)).Allowed);
        s=Basic() with{Workers=Basic().Workers.Select(w=>w.Id==I("B")?w with{UnavailableDates=[D(1)]}:w).ToArray(),Rules=[Rule(RuleKind.Unavailable,severity:Severity.Required)]};
        Assert.False(r.CanAssign(new PartialRoster([]),cand,Context(s)).Allowed);
    }
}
