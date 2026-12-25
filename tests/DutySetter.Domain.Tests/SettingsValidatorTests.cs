using DutySetter.Domain.Defaults;

namespace DutySetter.Domain.Tests;

public class SettingsValidatorTests
{
    [Theory]
    [InlineData(0, false)] [InlineData(.5, true)] [InlineData(24, true)] [InlineData(24.5, false)] [InlineData(.25, false)]
    public void T02_Hours(decimal hours, bool valid)
    {
        var s = Basic() with { ShiftTypes = [Shift("morning", hours)] };
        Assert.Equal(valid, !SettingsValidator.ValidateStored(s).Any(i => i.FieldPath.EndsWith(".Hours", StringComparison.Ordinal)));
    }
    [Theory] [InlineData("", true)] [InlineData("가나다", true)] [InlineData("가나다라", false)]
    public void T02_ShortLabels(string label, bool valid)
    {
        var s = Basic() with { ShiftTypes = [Shift("morning") with { ShortLabel = label }] };
        Assert.Equal(valid, !SettingsValidator.ValidateStored(s).Any(i => i.FieldPath.EndsWith(".ShortLabel", StringComparison.Ordinal)));
    }
    [Theory] [InlineData("22:00", "06:00", 480, 8)] [InlineData("09:00", "09:00", 1440, 24)] [InlineData("09:00", "09:20", 20, .5)] [InlineData("09:00", "09:45", 45, 1)]
    public void T02_ActualTimeAndPrefill(string start, string end, int minutes, decimal hours)
    {
        var shift = Shift("morning", 10, start, end);
        Assert.Equal(minutes, ShiftTimes.DurationMinutes(shift)); Assert.Equal(hours, ShiftTimes.PrefillHours(shift)); Assert.Equal(10, shift.Hours);
    }
    [Fact] public void T02_OneTimeMissing()
    { Assert.Contains(SettingsValidator.ValidateStored(Basic() with { ShiftTypes = [Shift("morning", start: null)] }), i => i.FieldPath.Contains("Start/End", StringComparison.Ordinal)); }
    [Theory] [InlineData(0, false)] [InlineData(-1, false)] [InlineData(1, true)] [InlineData(5, true)] [InlineData(6, false)]
    public void T01_PeoplePerDay(int count, bool valid)
    {
        var s = Own(); s = s with { Tracks = s.Tracks.Select(t => t with { PeoplePerDay = count }).ToArray() };
        Assert.Equal(valid, SettingsValidator.ValidateStored(s).Count == 0);
    }
    [Fact] public void T01_ListsPointersAndNames()
    {
        var s = Own(); var t = s.Tracks[0];
        Assert.NotEmpty(SettingsValidator.ValidateStored(s with { Tracks = [t with { QueueWorkerIds = [] }] }));
        Assert.NotEmpty(SettingsValidator.ValidateStored(s with { Tracks = [t with { QueueWorkerIds = [I("A"), I("A")] }] }));
        Assert.NotEmpty(SettingsValidator.ValidatePositions(s, EmptyPositions with { QueueNext = new Dictionary<string, string> { [t.Id] = I("outside") } }));
        Assert.Empty(SettingsValidator.ValidateStored(Basic(1) with { Workers = [Worker(new string('가', 50))] }));
        Assert.NotEmpty(SettingsValidator.ValidateStored(Basic(1) with { Workers = [Worker(new string('가', 51))] }));
        var empty = Basic(0) with { Mode = ScheduleMode.Fairness };
        Assert.Empty(SettingsValidator.ValidateStored(empty));
        Assert.Contains(SettingsValidator.ValidateForGeneration(empty, "2026-12"), i => i.MessageKo.Contains("등록된 근무자가 없습니다", StringComparison.Ordinal));
    }
    [Fact] public void T07_MissingAndOverlappingTracks()
    {
        var s = Own(); Assert.Empty(SettingsValidator.ValidateForGeneration(s, "2026-12"));
        Assert.Contains(SettingsValidator.ValidateForGeneration(s with { Tracks = [s.Tracks[1]] }, "2026-12"), i => i.FieldPath == "Tracks.DayClasses[Weekday]");
        Assert.NotEmpty(SettingsValidator.ValidateForGeneration(s with { Tracks = [] }, "2026-12"));
        Assert.NotEmpty(SettingsValidator.ValidateStored(s with { Tracks = [s.Tracks[0], s.Tracks[1] with { DayClasses = [DayClass.Weekday] }] }));
        Assert.Empty(SettingsValidator.ValidateForGeneration(s with { DayClasses = s.DayClasses.Select(d => d with { Working = false }).ToArray(), Tracks = [] }, "2026-12"));
    }
    [Fact] public void T08_MixedTracksAndContradictoryDemand()
    {
        var s = Own(); var pattern = Pattern().Tracks[0] with { DayClasses = [DayClass.Weekday], Steps = [new(I("weekday"), 1)], PatternWorkerIds = [I("A")] };
        s = s with { Tracks = [s.Tracks[0], pattern], AllowMultipleShiftsPerDay = true };
        Assert.Empty(SettingsValidator.ValidateStored(s));
        var r = Rule(RuleKind.DailyStaffing, new DailyStaffingParams([new(DayClass.Weekday, s.Tracks[0].Id, I("weekday"), 2)]));
        Assert.NotEmpty(SettingsValidator.ValidateStored(s with { Rules = [r] }));
    }
    [Theory] [InlineData("empty", false)] [InlineData("off", true)] [InlineData("adjacent", false)] [InlineData("repeat", true)] [InlineData("single", true)]
    public void T14_PatternShapes(string shape, bool valid)
    {
        var s = Pattern(); PatternStep[] steps = shape switch
        {
            "empty" => [], "off" => [new(null, 2)], "adjacent" => [new(I("morning"), 1), new(I("morning"), 2)],
            "repeat" => [new(I("morning"), 1), new(null, 1), new(I("morning"), 2), new(I("night"), 1)], _ => [new(I("morning"), 1)]
        };
        Assert.Equal(valid, SettingsValidator.ValidateStored(s with { Tracks = [s.Tracks[0] with { Steps = steps }] }).Count == 0);
    }
    [Fact] public void T17_MissingTimesForRestEvenAtZero()
    {
        var s = Own(); s = s with { ShiftTypes = s.ShiftTypes.Select(t => t with { Start = null, End = null }).ToArray(), Rules = [Rule(RuleKind.MinRestHours, new MinRestParams(0))] };
        Assert.Contains(SettingsValidator.ValidateForGeneration(s, "2026-12"), i => i.MessageKo.StartsWith("최소 휴식", StringComparison.Ordinal));
    }
    [Fact] public void T21_ModesAndFirstFairnessSelection()
    {
        var s = Basic(); Assert.NotEmpty(SettingsValidator.ValidateForGeneration(s, "2026-12"));
        s = DefaultSettings.SelectMode(s, ScheduleMode.Fairness); Assert.Empty(SettingsValidator.ValidateForGeneration(s, "2026-12"));
        var disabled = s.Fairness with { Total = new(false, 1), Hours = new(false, 0), WeekendHoliday = new(false, 1), PerShiftType = new(false, 1) };
        Assert.Contains(SettingsValidator.ValidateForGeneration(s with { Fairness = disabled }, "2026-12"), i => i.FieldPath == "Fairness");
        Assert.Equal(disabled, DefaultSettings.SelectMode(s with { Fairness = disabled }, ScheduleMode.Fairness).Fairness);
        Assert.NotEmpty(SettingsValidator.ValidateForGeneration(s with { Rules = [] }, "2026-12"));
    }
    [Fact] public void T32_CountsArchivedReferencesAndSameName()
    {
        var s = Basic(30); Assert.Empty(SettingsValidator.ValidateStored(s));
        Assert.NotEmpty(SettingsValidator.ValidateStored(Basic(31)));
        Assert.Empty(SettingsValidator.ValidateStored(Basic(31) with { Workers = Basic(31).Workers.Select((w,i) => w with { Archived = i == 30 }).ToArray() }));
        Assert.Empty(SettingsValidator.ValidateStored(Basic(2) with { Workers = [Worker("A"), Worker("B") with { Name = "A" }] }));
        Assert.Empty(SettingsValidator.ValidateStored(s with { ShiftTypes = Enumerable.Range(0, 100).Select(i => Shift("type" + i)).ToArray() }));
        Assert.NotEmpty(SettingsValidator.ValidateStored(s with { ShiftTypes = Enumerable.Range(0, 101).Select(i => Shift("type" + i)).ToArray() }));
        s = Own(); Assert.Contains(SettingsValidator.ValidateStored(s with { ShiftTypes = s.ShiftTypes.Select(t => t with { Archived = true }).ToArray() }), i => i.MessageKo.Contains("참조를 변경", StringComparison.Ordinal));
    }
    [Fact] public void T40_EmploymentDatesInverted()
    { Assert.Contains(SettingsValidator.ValidateStored(Basic() with { Workers = [Worker("A") with { EmploymentStart = D(3), EmploymentEnd = D(2) }] }), i => i.MessageKo == "퇴사일은 입사일과 같거나 뒤여야 합니다."); }
    [Fact] public void T50_RelationValidationAndCoexistence()
    {
        RuleConfig Relation(string a, string b, RelationKind kind = RelationKind.Together, string? id = null) => Rule(RuleKind.WorkRelation, new WorkRelationParams(kind, I(a), I(b), null, null), id: id);
        Assert.NotEmpty(SettingsValidator.ValidateStored(Basic() with { Rules = [Relation("A", "A")] }));
        Assert.NotEmpty(SettingsValidator.ValidateStored(Basic() with { Rules = [Relation("A", "missing")] }));
        Assert.NotEmpty(SettingsValidator.ValidateStored(Basic() with { Rules = [Relation("A", "B"), Relation("B", "A", id: I("second"))] }));
        Assert.NotEmpty(SettingsValidator.ValidateStored(Basic() with { Rules = [Rule(RuleKind.WorkRelation, new WorkRelationParams(RelationKind.Together, I("A"), I("B"), D(3), D(2)))] }));
        Assert.Empty(SettingsValidator.ValidateStored(Basic() with { Rules = [Relation("A", "B"), Relation("A", "B", RelationKind.Separate, I("separate"))] }));
    }
    [Fact] public void ParameterKindMismatchIsInvalid()
    { Assert.NotEmpty(SettingsValidator.ValidateStored(Basic() with { Rules = [Rule(RuleKind.Fairness, new MinRestParams(0))] })); }
    [Fact] public void TextNormalizationAndGraphemeCounts()
    {
        var s = Basic() with { ShiftTypes = [Shift("가나다") with { ShortLabel = " " }] };
        Assert.Equal("가나", SettingsNormalizer.ShortLabel(s.ShiftTypes[0]));
        Assert.Equal(1, SettingsNormalizer.TextLength("가"));
        Assert.Equal("가", SettingsNormalizer.Text(" 가 "));
    }
}
