using FsCheck.Xunit;

namespace DutySetter.Domain.Tests;

public class RuleCanAssignPropertyTests
{
    [Property(MaxTest=500)]
    public bool ValidChronologicalCompletionsNeverReject(int seed)
    {
        var random=new Random(seed); var s=Basic(3);
        var rules=new IRule[]{new UnavailableRule(Rule(RuleKind.Unavailable)),new MaxConsecutiveRule(Rule(RuleKind.MaxConsecutiveWork,new MaxConsecutiveParams(2))),
            new ShiftSpecificRules(Rule(RuleKind.ShiftSpecific,new AllowedWorkersParams(I("morning"),s.Workers.Select(w=>w.Id).ToArray()))),new MinRestHoursRule(Rule(RuleKind.MinRestHours,new MinRestParams(660))),
            new WorkRelationRule(Rule(RuleKind.WorkRelation,new WorkRelationParams(RelationKind.Separate,I("A"),I("B"),null,null)))};
        var cells=Enumerable.Range(1,31).Where(d=>d%3!=0).Select(d=>Cell(d,((char)('A'+random.Next(3))).ToString())).ToArray();
        var ctx=Context(s);var prefix=new List<RosterCell>();
        foreach(var cell in cells)
        {
            var cand=new Candidate(cell.Date,cell.WorkerId!,cell.ShiftTypeId!,cell.TrackId);
            if(rules.Any(r=>!r.CanAssign(new PartialRoster(prefix),cand,ctx).Allowed))return false;
            prefix.Add(cell);
        }
        return rules.All(r=>!r.Evaluate(new RosterView(cells),ctx).Any());
    }
    [Property(MaxTest=500)]
    public bool LocalRejectionMatchesCandidateViolations(int seed)
    {
        var random=new Random(seed);var s=Basic() with{Workers=Basic().Workers.Select(w=>w with{UnavailableDates=[D(10)]}).ToArray()};
        var rules=new IRule[]{new UnavailableRule(Rule(RuleKind.Unavailable)),new MaxConsecutiveRule(Rule(RuleKind.MaxConsecutiveWork,new MaxConsecutiveParams(2))),new ShiftSpecificRules(Rule(RuleKind.ShiftSpecific,new ShiftMaxConsecutiveParams(I("morning"),1))),new ShiftSpecificRules(Rule(RuleKind.ShiftSpecific,new ForbiddenNextParams(I("night"),I("morning"))))};
        var cells=Enumerable.Range(1,9).Where(_=>random.Next(2)==0).Select(d=>Cell(d,"A",random.Next(2)==0?"morning":"night")).ToArray();
        var cell=Cell(10,"A",random.Next(2)==0?"morning":"night");var ctx=Context(s);var cand=new Candidate(cell.Date,cell.WorkerId!,cell.ShiftTypeId!,null);
        return rules.All(r=>r.CanAssign(new PartialRoster(cells),cand,ctx).Allowed==!r.Evaluate(new RosterView(cells.Append(cell)),ctx).Any(v=>v.Dates.Contains(D(10))));
    }
    [Property(MaxTest=500)]
    public bool TogetherDayCompletionMatchesEvaluation(int seed)
    {
        var random=new Random(seed);var s=Basic();var cells=s.Workers.Where(_=>random.Next(2)==0).Select(w=>Cell(1) with{WorkerId=w.Id}).ToArray();
        var rule=new WorkRelationRule(Rule(RuleKind.WorkRelation,new WorkRelationParams(RelationKind.Together,I("A"),I("B"),null,null)));
        var ctx=Context(s);return rule.CheckDayComplete(new PartialRoster(cells),D(1),ctx).Allowed==!rule.Evaluate(new RosterView(cells),ctx).Any();
    }
}
