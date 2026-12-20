namespace DutySetter.Domain.Tests;

public class FairnessGroupTests
{
    [Fact] public void T51_SameMembersMergeDifferentMembersRemainSeparate()
    {
        var s=Own(); Assert.Single(FairnessGroupBuilder.Build(s,"2026-12"));
        s=s with{Tracks=[s.Tracks[0] with{QueueWorkerIds=[I("A"),I("B"),I("C")]},s.Tracks[1] with{QueueWorkerIds=[I("C"),I("D")]}]};
        var groups=FairnessGroupBuilder.Build(s,"2026-12");Assert.Equal(2,groups.Count);
        var view=new RosterView([Cell(1,"C","weekday","week"),Cell(5,"C","saturday","sat")]);var ctx=Context(s);
        Assert.Equal(2,groups.Sum(g=>FairnessMetrics.Calculate(view,ctx,g).Sum(m=>m.TotalShifts)));
        Assert.All(groups,g=>Assert.DoesNotContain(I("E"),g.MemberWorkerIds));
        foreach(var group in groups)Assert.Single(FairnessMetrics.Calculate(view,ctx,group),m=>m.WorkerId==I("C") && m.TotalShifts==1);
    }
    [Fact] public void T51_EmploymentOpportunityExcludesButLeaveDoesNotAlterGroup()
    {
        var s=Own();var original=Assert.Single(FairnessGroupBuilder.Build(s,"2026-12"));
        s=s with{Workers=s.Workers.Select(w=>w.Id==I("C")?w with{EmploymentStart=D(15)}:w.Id==I("D")?w with{EmploymentStart=new(2027,1,1)}:w.Id==I("E")?w with{UnavailableDates=Enumerable.Range(1,31).Select(D).ToArray()}:w).ToArray()};
        var g=Assert.Single(FairnessGroupBuilder.Build(s,"2026-12")); Assert.Equal(original.GroupId,g.GroupId);
        var comparable=FairnessGroupBuilder.ComparableMembers(g,Context(s));Assert.Contains(I("C"),comparable);Assert.DoesNotContain(I("D"),comparable);Assert.Contains(I("E"),comparable);
    }
    [Fact] public void T51_OnlyRequiredAllowedWorkersRestrictionsPartition()
    {
        var s=Own();var r=Rule(RuleKind.ShiftSpecific,new AllowedWorkersParams(I("weekday"),[I("A"),I("B")]));
        Assert.Single(FairnessGroupBuilder.Build(s with{Rules=[r]},"2026-12"));
        Assert.Equal(2,FairnessGroupBuilder.Build(s with{Rules=[r with{Severity=Severity.Required}]},"2026-12").Count);
    }
    [Fact] public void T18_T20_HoursAreConfiguredSlotsAreNotDaysAndOffCriteriaAreExcluded()
    {
        var s=Basic(2) with{Mode=ScheduleMode.Fairness,AllowMultipleShiftsPerDay=true,ShiftTypes=[Shift("morning",10),Shift("night",6,"16:00","22:00")]};
        var view=new RosterView([Cell(1),Cell(1,"A","night"),Cell(2,"B")]);var ctx=Context(s);var g=Assert.Single(ctx.FairnessGroups);
        var metrics=FairnessMetrics.Calculate(view,ctx,g); var a=metrics.Single(m=>m.WorkerId==I("A"));Assert.Equal(2,a.TotalShifts);Assert.Equal(1,a.WorkDays);Assert.Equal(16,a.Hours);
        var r=Rule(RuleKind.Fairness);s=s with{Fairness=new(new(false,0),new(false,0),new(false,0),new(false,0))};Assert.Empty(new FairnessRule(r).Evaluate(view,Context(s)));
        Assert.Single(new FairnessRule(r).Evaluate(view,Context(s with{Fairness=s.Fairness with{Total=new(true,0)}})));
    }
    [Fact] public void T38_HolidayExceptionCountsAsHolidayMetric()
    {
        var s=Own() with{DateExceptions=[new(D(25),DateExceptionKind.Work,[I("week")],[])]};
        var ctx=Context(s);var m=FairnessMetrics.Calculate(new RosterView([Cell(25,"A","weekday","week")]),ctx,Assert.Single(ctx.FairnessGroups));
        Assert.Equal(1,m.Single(m=>m.WorkerId==I("A")).WeekendHoliday);
    }
    [Fact] public void T51_FairnessAndDayBalanceIndependentlyEvaluate()
    {
        var fairness=Rule(RuleKind.Fairness);var balance=Rule(RuleKind.DayBalance,new DayBalanceParams(1));
        var s=Basic(2) with{Carry=CarryMode.Equalize,Rules=[fairness,balance],Fairness=new(new(true,0),new(false,0),new(false,0),new(false,0))};
        var result=RosterEvaluator.Evaluate(new RosterView([Cell(1)]),Context(s));
        Assert.Single(result.Violations,v=>v.RuleId=="FAIRNESS");Assert.DoesNotContain(result.Violations,v=>v.RuleId=="DAY_BALANCE");
    }
}
