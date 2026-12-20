using FsCheck.Xunit;

namespace DutySetter.Domain.Tests;

public class RuleCanAssignPatternPropertyTests
{
    [Property(MaxTest=500)]
    public bool CompleteValidPatternReplaysWithoutFalseRejection(bool fairness, bool reversedWorkers)
    {
        var s=Pattern() with{Mode=fairness?ScheduleMode.Fairness:ScheduleMode.Sequential};var ctx=Context(s,positions:PatternPositions);
        var rules=new IRule[]{new PatternOrderRule(Rule(RuleKind.PatternOrder)),new PatternRunLengthRule(Rule(RuleKind.PatternRunLength)),new StaffingRule(Rule(RuleKind.DailyStaffing,new DailyStaffingParams([]))),new FairnessRule(Rule(RuleKind.Fairness)),new DayBalanceRule(Rule(RuleKind.DayBalance,new DayBalanceParams(0)))};
        var prefix=new List<RosterCell>();
        foreach(var group in PatternCells().Cells.GroupBy(c=>c.Date))
        {
            foreach(var cell in reversedWorkers?group.Reverse():group)
            {
                if(cell.State==CellState.Shift && rules.Any(r=>!r.CanAssign(new PartialRoster(prefix),new(cell.Date,cell.WorkerId!,cell.ShiftTypeId!,cell.TrackId),ctx).Allowed))return false;
                prefix.Add(cell);
            }
        }
        return !rules.Take(2).Any(r=>r.Evaluate(new RosterView(prefix),ctx).Any());
    }
}
