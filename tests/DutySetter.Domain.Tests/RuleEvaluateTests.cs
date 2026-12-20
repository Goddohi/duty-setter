namespace DutySetter.Domain.Tests;

public class RuleEvaluateTests
{
    [Theory] [InlineData(3,true,14)] [InlineData(3,false,0)] [InlineData(2,true,0)]
    public void T13_RestAfterShift(int days, bool enabled, int expected)
    {
        var r=Rule(RuleKind.ShiftSpecific,new RestAfterShiftParams(I("night"),days),enabled:enabled);
        var values=new ShiftSpecificRules(r).Evaluate(PatternCells(),Context(Pattern())).ToArray(); Assert.Equal(expected,values.Length);
        if(expected>0)
        {
            Assert.Equal(new[]{3,4,4,3},new[]{"A","B","C","D"}.Select(w=>values.Count(v=>v.WorkerIds.Contains(I(w)))));
            Assert.Equal(D(9),values.Where(v=>v.WorkerIds.Contains(I("A"))).SelectMany(v=>v.Dates).Min());
        }
    }
    [Fact] public void T13_ConsecutiveCountsDatesAndRuns()
    {
        var r=Rule(RuleKind.MaxConsecutiveWork,new MaxConsecutiveParams(5));
        var values=new MaxConsecutiveRule(r).Evaluate(PatternCells(),Context(Pattern())).ToArray();
        Assert.Equal(13,values.Length);Assert.Equal(new[]{4,3,3,3},new[]{"A","B","C","D"}.Select(w=>values.Count(v=>v.WorkerIds.Contains(I(w)))));
        Assert.Equal(D(6),values.Where(v=>v.WorkerIds.Contains(I("A"))).SelectMany(v=>v.Dates).Min());
    }
    [Theory] [InlineData(true,15)] [InlineData(false,0)]
    public void T15_TwoIndependentRules(bool enabled, int expected)
    {
        var forbidden=Rule(RuleKind.ShiftSpecific,new ForbiddenNextParams(I("night"),I("morning")),enabled:enabled);
        var rest=Rule(RuleKind.MinRestHours,new MinRestParams(660),enabled:enabled);
        var ctx=Context(Basic(1));var roster=NightMorning();
        foreach(var r in new IRule[]{new ShiftSpecificRules(forbidden),new MinRestHoursRule(rest)})
        {
            var values=r.Evaluate(roster,ctx).ToArray();Assert.Equal(expected,values.Length);
            if(enabled) Assert.Equal(Enumerable.Range(1,15).Select(i=>D(i*2)),values.SelectMany(v=>v.Dates));
        }
    }
    [Theory] [InlineData(480,0)] [InlineData(540,1)]
    public void T16_ExactMinimumAndCalendarNext(int minimum,int expected)
    {
        var s=Basic() with { ShiftTypes=[Shift("mid",8,"14:00","22:00"),Shift("morning")] };
        var roster=new RosterView([Cell(1,"A","mid"),Cell(2)]);var ctx=Context(s);
        Assert.Equal(expected,new MinRestHoursRule(Rule(RuleKind.MinRestHours,new MinRestParams(minimum))).Evaluate(roster,ctx).Count());
        var next=new ShiftSpecificRules(Rule(RuleKind.ShiftSpecific,new ForbiddenNextParams(I("mid"),I("morning"))));
        Assert.Single(next.Evaluate(roster,ctx)); Assert.Empty(next.Evaluate(new RosterView([Cell(1,"A","mid"),Cell(3)]),ctx));
    }
    [Fact] public void T16_EmptyAllowedWorkersMeansZero()
    {
        var rule=new ShiftSpecificRules(Rule(RuleKind.ShiftSpecific,new AllowedWorkersParams(I("morning"),[])));
        Assert.Single(rule.Evaluate(new RosterView([Cell(1)]),Context(Basic())));
        Assert.False(rule.CanAssign(new PartialRoster([]),new(D(1),I("A"),I("morning"),null),Context(Basic())).Allowed);
    }
    [Fact] public void T17_MaximumEarlierEndAndAllOverlapPairs()
    {
        var s=Basic(1) with { ShiftTypes=[Shift("X",20,"00:00","20:00"),Shift("Y",1,"08:00","09:00"),Shift("Z",1,"10:00","11:00")],AllowMultipleShiftsPerDay=true,MaxShiftsPerDay=3 };
        var roster=new RosterView([Cell(1,"A","X"),Cell(1,"A","Y"),Cell(1,"A","Z")]); var ctx=Context(s);
        Assert.Equal(2,new StructuralChecks().Evaluate(roster,ctx).Count(v=>v.RuleId=="TIME_OVERLAP"));
        var rest=new MinRestHoursRule(Rule(RuleKind.MinRestHours,new MinRestParams(0)));
        Assert.Equal(2,rest.Evaluate(roster,ctx).Count());
        Assert.False(rest.CanAssign(new PartialRoster(roster.Cells.Take(2)),new(D(1),I("A"),I("Z"),null),ctx).Allowed);
    }
    [Theory] [InlineData(0,0)] [InlineData(1,1)]
    public void T17_TouchingIntervals(int minutes,int count)
    {
        var s=Basic(1) with { ShiftTypes=[Shift("X",1,"08:00","09:00"),Shift("Y",1,"09:00","10:00")],AllowMultipleShiftsPerDay=true };
        var roster=new RosterView([Cell(1,"A","X"),Cell(1,"A","Y")]);var ctx=Context(s);
        Assert.Empty(new StructuralChecks().Evaluate(roster,ctx)); Assert.Equal(count,new MinRestHoursRule(Rule(RuleKind.MinRestHours,new MinRestParams(minutes))).Evaluate(roster,ctx).Count());
    }
    [Theory] [InlineData(StaffingMode.Exact,31)] [InlineData(StaffingMode.Minimum,31)]
    public void T19_StaffingShortage(StaffingMode mode,int expected)
    {
        var s=Pattern();var t=I("pattern");
        s=s with { Staffing=mode,Rules=[Rule(RuleKind.DailyStaffing,new DailyStaffingParams(Enum.GetValues<DayClass>().SelectMany(c=>new[]{new StaffingDemand(c,t,I("morning"),2),new(c,t,I("mid"),1),new(c,t,I("night"),1)}).ToArray()))] };
        var v=new StaffingRule(s.Rules[0]).Evaluate(PatternCells(),Context(s)).ToArray(); Assert.Equal(expected,v.Length);Assert.All(v,x=>Assert.Contains(x.Cells,c=>c.WorkerId is null && c.SlotIndex==1));
    }
    [Theory] [InlineData(StaffingMode.Exact,1)] [InlineData(StaffingMode.Minimum,0)]
    public void T19_ZeroDemandOverstaffing(StaffingMode mode,int expected)
    {
        var r=Rule(RuleKind.DailyStaffing,new DailyStaffingParams([]));var s=Basic() with{Mode=ScheduleMode.Fairness,Staffing=mode,Rules=[r]};
        Assert.Equal(expected,new StaffingRule(r).Evaluate(new RosterView([Cell(1)]),Context(s)).Count());
    }
    [Fact] public void T20_TwoSlotsAreOneConsecutiveDayAndDuplicateIsRejected()
    {
        var s=Basic() with{AllowMultipleShiftsPerDay=true}; var roster=new RosterView([Cell(1),Cell(1,"A","night"),Cell(2)]);
        var ctx=Context(s); var v=new MaxConsecutiveRule(Rule(RuleKind.MaxConsecutiveWork,new MaxConsecutiveParams(1))).Evaluate(roster,ctx);
        Assert.Equal(D(2),Assert.Single(Assert.Single(v).Dates));
        Assert.Contains(new StructuralChecks().Evaluate(new RosterView([Cell(1),Cell(1)]),ctx),v=>v.RuleId=="DUPLICATE_CELL");
        Assert.Contains(new StructuralChecks().Evaluate(roster,Context(s with{AllowMultipleShiftsPerDay=false})),v=>v.RuleId=="MAX_SHIFTS_PER_DAY");
    }
    [Fact] public void T15_T30_MonthBoundaryUsesSnapshotTime()
    {
        var s=Basic(1);var previous=Confirm(s,NightMorning());
        var current=s with{ShiftTypes=s.ShiftTypes.Select(t=>t.Id==I("night")?t with{Start=new(20,0),End=new(4,0)}:t).ToArray()};
        var roster=NightMorning("2027-01",true);var ctx=Context(current,"2027-01",history:[previous]);
        var rest=new MinRestHoursRule(Rule(RuleKind.MinRestHours,new MinRestParams(660)));
        var next=new ShiftSpecificRules(Rule(RuleKind.ShiftSpecific,new ForbiddenNextParams(I("night"),I("morning"))));
        Assert.Equal(16,rest.Evaluate(roster,ctx).Count()); Assert.Equal(16,next.Evaluate(roster,ctx).Count());
        Assert.Contains(rest.Evaluate(roster,ctx),v=>v.Dates.Contains(new DateOnly(2027,1,1)) && v.MessageKo.Contains("간격 0분",StringComparison.Ordinal));
        Assert.Equal(15,next.Evaluate(roster,Context(current,"2027-01")).Count());
    }
    [Fact] public void T30_EmptyConfirmedMonthAndFortyDayHistory()
    {
        var r=Rule(RuleKind.ShiftSpecific,new RestAfterShiftParams(I("night"),40));var s=Basic(1) with{Rules=[r]};
        var november=Confirm(s,new RosterView([Cell(1,"A","night") with{Date=new(2026,11,30)}]),"2026-11");
        var december=Confirm(s,new RosterView([])); var january=new RosterView([Cell(1) with{Date=new(2027,1,1)}]);
        var result=RosterEvaluator.Evaluate(january,Context(s,"2027-01",history:[november,december]));
        Assert.Single(result.Violations);Assert.Empty(result.History.Gaps);
        var missing=RosterEvaluator.Evaluate(january,Context(s,"2027-01",history:[december]));Assert.Contains(missing.Notes,n=>n.Code=="HISTORY_GAP");
    }
    [Theory] [InlineData(Severity.Required)] [InlineData(Severity.Recommended)]
    public void T37_StrengthPreservedAndOffHasNoImpact(Severity severity)
    {
        var r=Rule(RuleKind.Unavailable,severity:severity);var s=Basic() with{Workers=[Worker("A") with{UnavailableDates=[D(1)]}]};
        var rule=new UnavailableRule(r);var ctx=Context(s);Assert.Equal(severity,Assert.Single(rule.Evaluate(new RosterView([Cell(1)]),ctx)).Severity);
        Assert.Empty(new UnavailableRule(r with{Enabled=false}).Evaluate(new RosterView([Cell(1)]),ctx));
    }
    [Fact] public void PatternQueueAndContinueBalanceAreInactive()
    {
        var s=Own();var view=new RosterView([Cell(1,"A","weekday","week")]);var ctx=Context(s);
        Assert.Empty(new PatternOrderRule(Rule(RuleKind.PatternOrder)).Evaluate(view,ctx));
        Assert.Empty(new PatternRunLengthRule(Rule(RuleKind.PatternRunLength)).Evaluate(view,ctx));
        Assert.Empty(new DayBalanceRule(Rule(RuleKind.DayBalance,new DayBalanceParams(0))).Evaluate(view,ctx));
    }
}
