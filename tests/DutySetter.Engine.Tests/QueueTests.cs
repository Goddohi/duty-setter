namespace DutySetter.Engine.Tests;

public class QueueTests
{
    [Fact] public void T03_OwnUseAndContinue()
    {
        var s = Own(); var r = Generator.Generate(new("2026-12", s, OwnPositions)); Assert.Equal(GenerationStatus.OK, r.Status); var d = r.Draft!;
        Assert.Equal(26, d.Cells.Count); Assert.Equal(new[] { 6, 6, 4, 5, 5 }, Counts(d, "A", "B", "C", "D", "E"));
        Assert.Equal("D", Names(d, 4)); Assert.Equal("D", Names(d, 5)); Assert.Equal(I("C"), d.EndPositions.QueueNext[I("week")]); Assert.Equal(I("C"), d.EndPositions.QueueNext[I("sat")]);
        var next = Generator.Generate(new("2027-01", January(s), History: [Confirm(d)])); Assert.Equal(GenerationStatus.OK, next.Status);
        Assert.Equal("C", Names(next.Draft!, 2)); Assert.Equal("C", Names(next.Draft!, 4)); Assert.Equal(new[] { 5, 5, 5, 5, 5 }, Counts(next.Draft!, "A", "B", "C", "D", "E"));
        Assert.Equal("B", Names(next.Draft!, 29)); Assert.Equal("B", Names(next.Draft!, 30));
    }
    [Theory] [InlineData(false)] [InlineData(true)]
    public void T09_T42_RequiredLeaveTurnPolicy(bool returnFirst)
    {
        foreach (bool adjust in new[] { false, true })
        {
            var s = Own(); s = s with { Workers = s.Workers.Select(w => w.Name == "B" ? w with { UnavailableDates = [D(2)] } : w).ToArray(), Tracks = s.Tracks.Select(t => t with { LeaveTurnPolicy = returnFirst ? LeaveTurnPolicy.ReturnFirst : LeaveTurnPolicy.LoseTurn }).ToArray(), Rules = [Rule(RuleKind.Unavailable, severity: Severity.Required)], AdjustmentEnabled = adjust };
            var r = Generator.Generate(new("2026-12", s, OwnPositions)); Assert.Equal(GenerationStatus.OK, r.Status); var d = r.Draft!;
            Assert.Equal("C", Names(d, 2)); Assert.Equal(returnFirst ? "B" : "D", Names(d, 3)); Assert.Equal(returnFirst ? "D" : "E", Names(d, 4));
            Assert.Equal(returnFirst ? "B" : "C", Names(d, 31)); Assert.Equal(I(returnFirst ? "C" : "D"), d.EndPositions.QueueNext[I("week")]);
            Assert.Equal(returnFirst ? 6 : 5, Counts(d, "B")[0]);
            Assert.Equal(returnFirst ? 1 : 0, d.Cells.Count(c => c.FulfillsDeferredTurn));
        }
    }
    [Theory] [InlineData(false)] [InlineData(true)]
    public void T09_OffAndRecommendedLeavePreserveAssignment(bool enabled)
    {
        var s = Own(); s = s with { Workers = s.Workers.Select(w => w.Name == "B" ? w with { UnavailableDates = [D(2)] } : w).ToArray(), Rules = [Rule(RuleKind.Unavailable, enabled: enabled)], AdjustmentEnabled = true };
        var r = Generator.Generate(new("2026-12", s, OwnPositions)); Assert.Equal("B", Names(r.Draft!, 2)); Assert.Equal(enabled ? 1 : 0, r.Evaluation!.Violations.Count);
    }
    [Fact] public void T10_TwoPeopleAndPartialStaffing()
    {
        var s = Own(); s = s with { Tracks = s.Tracks.Select(t => t with { PeoplePerDay = 2 }).ToArray() };
        var r = Generator.Generate(new("2026-12", s, OwnPositions)); Assert.Equal("A/B", Names(r.Draft!, 1)); Assert.Equal("C/D", Names(r.Draft!, 2)); Assert.Equal("A/E", Names(r.Draft!, 3)); Assert.Equal("D/E", Names(r.Draft!, 5));
        Assert.Equal(I("E"), r.Draft!.EndPositions.QueueNext[I("week")]); Assert.Equal(I("B"), r.Draft.EndPositions.QueueNext[I("sat")]);
        s = OnlyWeek(Own(), ["A", "B"], 2) with { Rules = [Rule(RuleKind.Unavailable, severity: Severity.Required)] };
        s = s with { Workers = s.Workers.Select(w => w.Name == "A" ? w with { UnavailableDates = [D(2)] } : w).ToArray() };
        r = Generator.Generate(new("2026-12", s, OwnPositions)); Assert.Equal("B", Names(r.Draft!, 2)); Assert.Single(r.Draft!.Cells, c => c.Date == D(2) && c.State == CellState.Unfilled); Assert.Equal(GenerationStatus.PATTERN_CONFLICT, r.Status);
    }
    [Fact] public void T43_MultipleDeferredAndAllUnavailable()
    {
        var s = OnlyWeek(Own(), people: 2); s = s with { Tracks = [s.Tracks[0] with { LeaveTurnPolicy = LeaveTurnPolicy.ReturnFirst }], Rules = [Rule(RuleKind.Unavailable, severity: Severity.Required)],
            Workers = s.Workers.Select(w => w.Name == "B" ? w with { UnavailableDates = [D(1), D(2)] } : w.Name == "C" ? w with { UnavailableDates = [D(1)] } : w).ToArray() };
        var p = OwnPositions with { QueueNext = new Dictionary<string, string> { [I("week")] = I("B") } };
        var r = Generator.Generate(new("2026-12", s, p)); Assert.Equal("D/E", Names(r.Draft!, 1)); Assert.Equal("A/C", Names(r.Draft!, 2)); Assert.Equal("B/C", Names(r.Draft!, 3));
        Assert.Equal(2, r.Draft!.TurnEvents.Count(e => e.Kind == TurnEventKind.Deferred)); Assert.Equal(2, r.Draft.TurnEvents.Count(e => e.Kind == TurnEventKind.Fulfilled));
        s = s with { Workers = s.Workers.Select(w => w with { UnavailableDates = Enumerable.Range(1, 31).Select(D).ToArray() }).ToArray() };
        r = Generator.Generate(new("2026-12", s, p)); Assert.Equal(I("B"), r.Draft!.EndPositions.QueueNext[I("week")]); Assert.Equal(5, r.Draft.EndPositions.QueueDeferred[I("week")].Count); Assert.Equal(GenerationStatus.PATTERN_CONFLICT, r.Status);
    }
    [Fact] public void T40_EmploymentPeriodDoesNotAccumulateDebt()
    {
        var s = OnlyWeek(Own(), ["A", "B", "C"]); s = s with { Workers = s.Workers.Select(w => w.Name == "A" ? w with { EmploymentStart = D(3) } : w.Name == "B" ? w with { EmploymentEnd = D(2) } : w).ToArray() };
        var r = Generator.Generate(new("2026-12", s, OwnPositions)); Assert.Equal(new[] { "B", "C", "A", "C", "A", "C" }, new[] { 1, 2, 3, 4, 7, 8 }.Select(day => Names(r.Draft!, day)));
        Assert.Empty(r.Draft!.TurnEvents);
    }
}
