namespace DutySetter.Engine.Tests;

public class WorkRelationTests
{
    [Theory] [InlineData(Severity.Required, true, GenerationStatus.PATTERN_CONFLICT)] [InlineData(Severity.Recommended, true, GenerationStatus.OK_WITH_WARNINGS)] [InlineData(Severity.Required, false, GenerationStatus.OK)]
    public void T46_SequentialNeverChangesDemandToSatisfyTogether(Severity severity, bool enabled, GenerationStatus expected)
    {
        var s = OnlyWeek(Own(), ["A", "B"]); s = s with { Rules = [Rule(RuleKind.WorkRelation, new WorkRelationParams(RelationKind.Together, I("A"), I("B"), null, null), severity, enabled)] };
        var r = Generator.Generate(new("2026-12", s, OwnPositions)); Assert.Equal(expected, r.Status); Assert.Equal("A", Names(r.Draft!, 1)); Assert.Equal(22, r.Draft!.Cells.Count);
    }
    [Fact] public void T46_T50_TogetherSeparateProofAndCoexistence()
    {
        foreach (bool third in new[] { false, true })
        {
            var s = Fair(OnlyWeek(Own(), third ? ["A", "B", "C"] : ["A", "B"]));
            s = s with { Rules = s.Rules.Where(r => r.Kind != RuleKind.DailyStaffing).Append(Rule(RuleKind.DailyStaffing, new DailyStaffingParams([]), Severity.Required)).Append(Rule(RuleKind.WorkRelation, new WorkRelationParams(RelationKind.Together, I("A"), I("B"), null, null), Severity.Required, id: I("together"))).Append(Rule(RuleKind.WorkRelation, new WorkRelationParams(RelationKind.Separate, I("A"), I("B"), null, null), Severity.Required, id: I("separate"))).ToArray() };
            var r = Generator.Generate(new("2026-12", s));
            if (!third) { Assert.Equal(Confidence.PROVEN, r.Report!.Confidence); Assert.Equal(GenerationStatus.INFEASIBLE, r.Status); }
            else { Assert.Equal(22, r.Draft!.Cells.Count); Assert.All(r.Draft.Cells, c => Assert.Equal(I("C"), c.WorkerId)); Assert.DoesNotContain(r.Evaluation!.Violations, v => v.Kind == RuleKind.WorkRelation); }
        }
    }
    [Fact] public void T47_SeparateFairnessFindsOtherMember()
    {
        var s = Fair(OnlyWeek(Own(), ["A", "B", "C"], 2)); s = s with { Rules = s.Rules.Where(r => r.Kind != RuleKind.DailyStaffing).Append(Rule(RuleKind.DailyStaffing, new DailyStaffingParams([]), Severity.Required)).Append(Rule(RuleKind.WorkRelation, new WorkRelationParams(RelationKind.Separate, I("A"), I("B"), null, null), Severity.Required)).ToArray() };
        var r = Generator.Generate(new("2026-12", s)); Assert.DoesNotContain(r.Evaluation!.Violations, v => v.Kind == RuleKind.WorkRelation); Assert.Equal(44, r.Draft!.Cells.Count); Assert.DoesNotContain(r.Draft.Cells.GroupBy(c => c.Date), day => day.Any(c => c.WorkerId == I("A")) && day.Any(c => c.WorkerId == I("B")));
    }
    [Fact] public void T48_AbsentPartnerMakesOtherRestAndCMayCoverBothTracks()
    {
        foreach (bool includeC in new[] { false, true })
        {
            var s = Own(); var ids = includeC ? new[] { I("A"), I("C") } : new[] { I("A") };
            s = Fair(s with { Workers = s.Workers.Where(w => w.Name is "A" or "B" || includeC && w.Name == "C").Select(w => w.Name == "B" ? w with { EmploymentStart = new(2027, 1, 1) } : w).ToArray(),
                ShiftTypes = [Shift("weekday", 4, "08:00", "12:00"), Shift("saturday", 4, "16:00", "20:00")], AllowMultipleShiftsPerDay = true,
                Tracks = [s.Tracks[0] with { QueueWorkerIds = ids }, s.Tracks[1] with { DayClasses = [DayClass.Weekday], QueueWorkerIds = includeC ? [I("B"), I("C")] : [I("B")] }], DayClasses = s.DayClasses.Select(d => d with { Working = d.Class == DayClass.Weekday }).ToArray() });
            s = s with { Rules = s.Rules.Where(r => r.Kind != RuleKind.DailyStaffing).Append(Rule(RuleKind.DailyStaffing, new DailyStaffingParams([]), Severity.Required)).Append(Rule(RuleKind.WorkRelation, new WorkRelationParams(RelationKind.Together, I("A"), I("B"), null, null), Severity.Required)).ToArray() };
            var r = Generator.Generate(new("2026-12", s));
            if (includeC) { Assert.Equal(44, r.Draft!.Cells.Count); Assert.All(r.Draft.Cells, c => Assert.Equal(I("C"), c.WorkerId)); }
            else Assert.Equal(Confidence.PROVEN, r.Report!.Confidence);
        }
    }
}
