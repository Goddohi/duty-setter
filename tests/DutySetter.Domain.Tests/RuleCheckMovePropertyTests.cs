using FsCheck.Xunit;

namespace DutySetter.Domain.Tests;

public class RuleCheckMovePropertyTests
{
    [Property(MaxTest=1000)]
    public bool MiddleMoveDeltasMatchFullEvaluation(int seed)
    {
        var random=new Random(seed);var s=Pattern() with{Carry=CarryMode.Equalize,Fairness=new(new(true,1),new(true,1),new(true,1),new(true,480))};
        var configs=new[]{Rule(RuleKind.DailyStaffing,new DailyStaffingParams([])),Rule(RuleKind.Fairness),Rule(RuleKind.Unavailable),Rule(RuleKind.MaxConsecutiveWork,new MaxConsecutiveParams(5)),Rule(RuleKind.PatternOrder),Rule(RuleKind.PatternRunLength),
            Rule(RuleKind.ShiftSpecific,new RestAfterShiftParams(I("night"),3),id:I("rest")),Rule(RuleKind.ShiftSpecific,new ForbiddenNextParams(I("night"),I("morning")),id:I("next")),
            Rule(RuleKind.ShiftSpecific,new ShiftMaxConsecutiveParams(I("night"),1),id:I("max")),Rule(RuleKind.ShiftSpecific,new AllowedWorkersParams(I("morning"),[I("A")]),id:I("allowed")),
            Rule(RuleKind.MinRestHours,new MinRestParams(660)),Rule(RuleKind.DayBalance,new DayBalanceParams(1)),Rule(RuleKind.WorkRelation,new WorkRelationParams(RelationKind.Together,I("A"),I("B"),null,null)),Rule(RuleKind.WorkRelation,new WorkRelationParams(RelationKind.Separate,I("B"),I("C"),null,null),id:I("separate"))};
        var view=PatternCells();var before=view.Shifts.Where(c=>c.Date.Day>=10&&c.Date.Day<=20).ElementAt(random.Next(30));
        var after=before with{WorkerId=s.Workers[random.Next(4)].Id,ShiftTypeId=s.ShiftTypes[random.Next(3)].Id,Origin=CellOrigin.Manual};
        var move=new RosterMove([new(before,after)]);var ctx=Context(s,positions:PatternPositions);var changed=view.Apply(move);
        foreach(var rule in configs.Select(RosterEvaluator.CreateRule).Append(new StructuralChecks()))
        {
            var delta=rule.CheckMove(view,move,ctx).ByRuleId;
            var old=rule.Evaluate(view,ctx).GroupBy(v=>v.RuleId).ToDictionary(g=>g.Key,g=>g.Count());
            var next=rule.Evaluate(changed,ctx).GroupBy(v=>v.RuleId).ToDictionary(g=>g.Key,g=>g.Count());
            if(old.Keys.Concat(next.Keys).Concat(delta.Keys).Distinct().Any(id=>delta.GetValueOrDefault(id)!=next.GetValueOrDefault(id)-old.GetValueOrDefault(id)))return false;
        }
        return true;
    }
}
