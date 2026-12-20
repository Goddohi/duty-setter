namespace DutySetter.Engine.Tests;

public class QaRegressionTests
{
    [Fact] public void T14_FairnessCanUseShorterOffRunsWhilePreservingRequiredWorkSegments()
    {
        var s = AllDays(Basic(2) with { ShiftTypes = [Shift("morning")], Rules = [] });
        var track = new PatternTrack(I("flex"), "근무1/휴무3", Enum.GetValues<DayClass>(), TrackForm.Pattern, [new(I("morning"), 1), new(null, 3)], [I("A"), I("B")], [], null, 1, LeaveTurnPolicy.LoseTurn);
        s = Fair(s with { Tracks = [track], Rules = [Rule(RuleKind.PatternOrder, severity: Severity.Required), Rule(RuleKind.PatternRunLength, severity: Severity.Required), Rule(RuleKind.DailyStaffing, new DailyStaffingParams(Enum.GetValues<DayClass>().Select(d => new StaffingDemand(d, track.Id, I("morning"), 1)).ToArray()), Severity.Required)] });
        var p = EmptyPositions with { Map = new Dictionary<string, IReadOnlyDictionary<string, TrackPosition>> { [I("A")] = new Dictionary<string, TrackPosition> { [track.Id] = new(0, 1) }, [I("B")] = new Dictionary<string, TrackPosition> { [track.Id] = new(1, 1) } } };
        var r = Generator.Generate(new("2026-12", s, p, Seed: 0, UsePatternInitial: false)); Assert.Equal(GenerationStatus.OK, r.Status); Assert.Empty(r.Evaluation!.Violations);
        Assert.Equal(31, r.Draft!.Cells.Count(c => c.State == CellState.Shift)); Assert.Contains(r.Draft.Cells, c => c.State == CellState.PatternOff);
        foreach (var w in s.Workers) Assert.True(r.Draft.Cells.Count(c => c.WorkerId == w.Id && c.State == CellState.Shift) >= 15);
    }
    [Fact] public void T14_AllOffPatternCannotInventWorkForRequiredDemand()
    {
        var s = Pattern(); s = Fair(s with { Tracks = [s.Tracks[0] with { Steps = [new(null, 1)] }], Rules = [] });
        var r = Generator.Generate(new("2026-12", s)); Assert.Equal(GenerationStatus.OK, r.Status); Assert.Empty(r.Draft!.Cells);
        s = s with { Rules = s.Rules.Append(Rule(RuleKind.DailyStaffing, new DailyStaffingParams(Enum.GetValues<DayClass>().Select(c => new StaffingDemand(c, I("pattern"), I("morning"), 1)).ToArray()), Severity.Required)).ToArray() };
        r = Generator.Generate(new("2026-12", s)); Assert.Equal(GenerationStatus.INFEASIBLE, r.Status); Assert.DoesNotContain(r.Draft!.Cells, c => c.State == CellState.Shift);
    }
    [Fact] public void T19_RecommendedShortageRemainsReviewable()
    {
        var s = F6().Settings; s = s with { Rules = s.Rules.Select(r => r.Kind == RuleKind.DailyStaffing ? r with { Severity = Severity.Recommended } : r).Append(Rule(RuleKind.Unavailable, severity: Severity.Required)).ToArray(),
            Workers = s.Workers.Select(w => w with { UnavailableDates = Enumerable.Range(1, 31).Select(D).ToArray() }).ToArray() };
        var r = Generator.Generate(new("2026-12", s)); Assert.Equal(GenerationStatus.OK_WITH_WARNINGS, r.Status); Assert.NotNull(r.Draft); Assert.Null(r.Report);
    }
    [Fact] public void T45_ChangingPolicyDeletesDebtAndReportsReason()
    {
        var s = OnlyWeek(Own(), ["A", "B", "C"]); s = s with { Tracks = [s.Tracks[0] with { LeaveTurnPolicy = LeaveTurnPolicy.ReturnFirst }], Rules = [Rule(RuleKind.Unavailable, severity: Severity.Required)], Workers = s.Workers.Select(w => w.Name == "B" ? w with { UnavailableDates = [D(31)] } : w).ToArray(), DateExceptions = Enumerable.Range(1, 30).Select(day => new DateException(D(day), DateExceptionKind.Off, [], [])).ToArray() };
        var dec = Confirm(Generator.Generate(new("2026-12", s, OwnPositions with { QueueNext = new Dictionary<string, string> { [I("week")] = I("B") } })).Draft!);
        var next = January(s) with { Tracks = [s.Tracks[0] with { LeaveTurnPolicy = LeaveTurnPolicy.LoseTurn }], DateExceptions = [] };
        var jan = Generator.Generate(new("2027-01", next, History: [dec])); Assert.Equal("A", Names(jan.Draft!, 4)); Assert.Empty(jan.Draft!.EndPositions.QueueDeferred[I("week")]); Assert.Contains(jan.Draft.TurnEvents, e => e.Kind == TurnEventKind.Removed);
    }
    [Fact] public void T37_StaffingExactAndMinimumDoNotReorderSequentialPattern()
    {
        var s = Pattern(); var track = s.Tracks[0];
        var needs = Enum.GetValues<DayClass>().SelectMany(c => new[] { new StaffingDemand(c, track.Id, I("morning"), 2), new(c, track.Id, I("mid"), 1), new(c, track.Id, I("night"), 1) }).ToArray();
        foreach (var severity in Enum.GetValues<Severity>()) foreach (var mode in Enum.GetValues<StaffingMode>())
        {
            var cfg = s with { Staffing = mode, Rules = [Rule(RuleKind.DailyStaffing, new DailyStaffingParams(needs), severity)] };
            var r = Generator.Generate(new("2026-12", cfg, PatternPositions)); Assert.Equal(31, r.Evaluation!.Violations.Count); Assert.Equal(severity == Severity.Required ? GenerationStatus.PATTERN_CONFLICT : GenerationStatus.OK_WITH_WARNINGS, r.Status);
            Assert.Equal(new[] { 24, 23, 23, 23 }, Counts(r.Draft!, "A", "B", "C", "D"));
        }
    }
}
