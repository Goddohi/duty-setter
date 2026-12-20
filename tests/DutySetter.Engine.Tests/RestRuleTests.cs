namespace DutySetter.Engine.Tests;

public class RestRuleTests
{
    [Theory] [InlineData(Severity.Required, true, GenerationStatus.PATTERN_CONFLICT)] [InlineData(Severity.Recommended, true, GenerationStatus.OK_WITH_WARNINGS)] [InlineData(Severity.Required, false, GenerationStatus.OK)]
    public void T15_NightMorningStatusAndBoundary(Severity severity, bool enabled, GenerationStatus expected)
    {
        var s = AllDays(Basic(1)); var track = new PatternTrack(I("nm"), "나이트/모닝", Enum.GetValues<DayClass>(), TrackForm.Pattern, [new(I("night"), 1), new(I("morning"), 1)], [I("A")], [], null, 1, LeaveTurnPolicy.LoseTurn);
        s = s with { Tracks = [track], Rules = [Rule(RuleKind.MinRestHours, new MinRestParams(660), severity, enabled), Rule(RuleKind.ShiftSpecific, new ForbiddenNextParams(I("night"), I("morning")), severity, enabled)] };
        var p = EmptyPositions with { Map = new Dictionary<string, IReadOnlyDictionary<string, TrackPosition>> { [I("A")] = new Dictionary<string, TrackPosition> { [track.Id] = new(0, 1) } } };
        var dec = Generator.Generate(new("2026-12", s, p)); Assert.Equal(expected, dec.Status); Assert.Equal(enabled ? 30 : 0, dec.Evaluation!.Violations.Count);
        var jan = Generator.Generate(new("2027-01", s, History: [Confirm(dec.Draft!)])); Assert.Equal(expected, jan.Status); Assert.Equal(enabled ? 32 : 0, jan.Evaluation!.Violations.Count);
    }
    [Fact] public void T08_MixedTracksCheckCombinedDailyStructure()
    {
        var s = Own(); s = OnlyWeek(s, ["A", "B"]);
        s = s with { AllowMultipleShiftsPerDay = true, ShiftTypes = [Shift("weekday", 4, "08:00", "12:00"), Shift("saturday", 4, "16:00", "20:00")],
            Tracks = [s.Tracks[0], new(I("pat"), "저녁", [DayClass.Weekday], TrackForm.Pattern, [new(I("saturday"), 1)], [I("A")], [], null, 1, LeaveTurnPolicy.LoseTurn)], Rules = [] };
        var p = OwnPositions with { Map = new Dictionary<string, IReadOnlyDictionary<string, TrackPosition>> { [I("A")] = new Dictionary<string, TrackPosition> { [I("pat")] = new(0, 1) } } };
        var r = Generator.Generate(new("2026-12", s, p)); Assert.Equal(GenerationStatus.OK, r.Status); Assert.Empty(r.Evaluation!.Violations); Assert.Equal(2, r.Draft!.Cells.Count(c => c.Date == D(1)));
    }
}
