namespace DutySetter.Domain.Tests;

public class RuleStrengthMatrixTests
{
    // QA §4.1 P/F and T09, T13, T15, T16, T18, T19, T22, T37.
    // Expected dates/cells are fixture contracts, never another Evaluate invocation.
    [Theory]
    [InlineData(ScheduleMode.Sequential, Severity.Required)] [InlineData(ScheduleMode.Sequential, Severity.Recommended)]
    [InlineData(ScheduleMode.Fairness, Severity.Required)] [InlineData(ScheduleMode.Fairness, Severity.Recommended)]
    public void T37_AllRuleFamiliesPreserveStrengthAndAreInactiveWhenOff(ScheduleMode mode, Severity severity)
    {
        var pattern = Pattern();
        var changed = PatternCells().Cells.Select(c => c.WorkerId == I("A") && c.Date == D(3)
            ? c with { ShiftTypeId = I("night"), Origin = CellOrigin.Manual } : c).ToArray();
        Check(Rule(RuleKind.PatternOrder), pattern, new(changed), mode == ScheduleMode.Sequential
            ? [One(3, "A", "night")] : [One(3, "A", "night"), One(4, "A", "mid")], PatternPositions);
        Check(Rule(RuleKind.PatternRunLength), pattern, new(changed), [One(3, "A", "night"), One(4, "A", "mid")], PatternPositions);

        Check(Rule(RuleKind.Unavailable), Basic() with { Workers = [Worker("A") with { UnavailableDates = [D(2)] }] },
            new([Cell(2)]), [One(2)]); // T09: B's unavailable date, equivalent single-person witness.
        Check(Rule(RuleKind.MaxConsecutiveWork, new MaxConsecutiveParams(5)), pattern, PatternCells(),
            [One(6,"A","night"), One(14,"A","night"), One(22,"A","night"), One(30,"A","night"),
             One(12,"B","night"), One(20,"B","night"), One(28,"B","night"),
             One(10,"C","night"), One(18,"C","night"), One(26,"C","night"),
             One(8,"D","night"), One(16,"D","night"), One(24,"D","night")]);
        Check(Rule(RuleKind.ShiftSpecific, new ShiftMaxConsecutiveParams(I("morning"), 1)), Basic(),
            new([Cell(1), Cell(2)]), [One(2)]);
        Check(Rule(RuleKind.ShiftSpecific, new RestAfterShiftParams(I("night"), 3)), pattern, PatternCells(),
            [One(9,"A"), One(17,"A"), One(25,"A"), One(7,"B"), One(15,"B"), One(23,"B"), One(31,"B"),
             One(5,"C"), One(13,"C"), One(21,"C"), One(29,"C"), One(11,"D"), One(19,"D"), One(27,"D")]);
        var evenDays = Enumerable.Range(1, 15).Select(i => One(i * 2)).ToArray(); // T15: 15, even dates.
        Check(Rule(RuleKind.ShiftSpecific, new ForbiddenNextParams(I("night"), I("morning"))), Basic(1), NightMorning(), evenDays);
        Check(Rule(RuleKind.MinRestHours, new MinRestParams(660)), Basic(1), NightMorning(), evenDays);
        Check(Rule(RuleKind.ShiftSpecific, new AllowedWorkersParams(I("morning"), [])), Basic(), new([Cell(1)]), [One(1)]);

        var staffing = Rule(RuleKind.DailyStaffing, new DailyStaffingParams(Enum.GetValues<DayClass>().SelectMany(c =>
            new[] { new StaffingDemand(c,I("pattern"),I("morning"),2), new(c,I("pattern"),I("mid"),1), new(c,I("pattern"),I("night"),1) }).ToArray()));
        Check(staffing, pattern with { Rules = [staffing] }, PatternCells(), Enumerable.Range(1, 31)
            .Select(d => new Expected([D(d)], [new CellRef(D(d),null,I("morning"),1)])).ToArray());
        var f = F6();
        Check(Rule(RuleKind.Fairness), f.Settings with { Fairness = new(new(true,0),new(false,1),new(false,1),new(false,480)) }, f.Roster,
            [new(Enumerable.Range(1,31).Select(D).ToArray(), [])]); // T18: 62/6, one total-count criterion.

        // T22 January: actual 5 each + opening 6/6/4/5/5 = 11/11/9/10/10, one balance violation.
        var january = Own() with { Holidays = [new(new(2027,1,1),"신정",HolidaySource.Statutory,[],false,false)] };
        var groupId = Assert.Single(FairnessGroupBuilder.Build(january,"2027-01")).GroupId;
        FairnessGroupLedger[] ledger = [new(groupId,[I("A"),I("B"),I("C"),I("D"),I("E")],"2026-12",
            new[] { ("A",6), ("B",6), ("C",4), ("D",5), ("E",5) }.Select(x => new FairnessBaseline(I(x.Item1),x.Item2,x.Item2,0,new Dictionary<string,int>(),x.Item2*8,0)).ToArray())];
        int[] janDates = [2,4,5,6,7,8,9,11,12,13,14,15,16,18,19,20,21,22,23,25,26,27,28,29,30];
        var janCells = janDates.Select((d,i) => Cell(1,((char)('A'+i%5)).ToString(),d is 2 or 9 or 16 or 23 or 30 ? "saturday" : "weekday",d is 2 or 9 or 16 or 23 or 30 ? "sat" : "week") with { Date = new(2027,1,d) });
        Check(Rule(RuleKind.DayBalance,new DayBalanceParams(1)), january with { Carry=CarryMode.Equalize }, new(janCells),
            [new(Enumerable.Range(1,31).Select(d=>new DateOnly(2027,1,d)).ToArray(),[])], month:"2027-01", ledger:ledger);

        void Check(RuleConfig config, Settings settings, RosterView view, Expected[] expected, StartPositions? positions=null,
            string month="2026-12", IReadOnlyList<FairnessGroupLedger>? ledger=null)
        {
            var ctx=Context(settings with { Mode=mode },month,positions:positions,ledger:ledger);
            var enabled=RosterEvaluator.CreateRule(config with { Severity=severity });
            var actual=enabled.Evaluate(view,ctx).ToArray();
            Assert.Equal(expected.Length,actual.Length);
            Assert.Equal(Sort(expected.Select(Signature)),Sort(actual.Select(v=>Signature(new(v.Dates,v.Cells)))));
            Assert.All(actual,v=> { Assert.Equal(config.RuleId,v.RuleId); Assert.Equal(config.Kind,v.Kind); Assert.Equal(severity,v.Severity); });
            var disabled=RosterEvaluator.CreateRule(config with { Enabled=false });
            Assert.Empty(disabled.Evaluate(view,ctx));
            Assert.True(disabled.CanAssign(new PartialRoster(view.Cells),new(D(15),I("A"),I("morning"),I("pattern")),ctx).Allowed);
            Assert.All(disabled.CheckMove(view,new([new(view.Cells[0],null)]),ctx).ByRuleId.Values,v=>Assert.Equal(0,v));
        }
    }
    private sealed record Expected(IReadOnlyList<DateOnly> Dates,IReadOnlyList<CellRef> Cells);
    private static Expected One(int day,string worker="A",string shift="morning") => new([D(day)],[new(D(day),I(worker),I(shift),null)]);
    private static string Signature(Expected e) => string.Join(',',e.Dates.Order())+"|"+string.Join(';',e.Cells.Select(c=>$"{c.Date}:{c.WorkerId}:{c.ShiftTypeId}:{c.SlotIndex}").Order(StringComparer.Ordinal));
    private static string[] Sort(IEnumerable<string> values) => values.Order(StringComparer.Ordinal).ToArray();
}
