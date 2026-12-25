using DutySetter.Engine.Carry;
using DutySetter.Domain.Defaults;

namespace DutySetter.Engine.Tests;

public class PositionRecoveryTests
{
    [Fact] public void T21_FairPatternEndPositionsFollowActualMonth()
    {
        var s = Fair(Pattern() with { Rules = [Rule(RuleKind.PatternOrder, severity: Severity.Required), Rule(RuleKind.PatternRunLength, severity: Severity.Required)] });
        var dec = Generator.Generate(new("2026-12", s, PatternPositions, Budget: new(LocalMoves: 0))); Assert.NotNull(dec.Draft);
        Assert.Equal(new TrackPosition(3, 2), dec.Draft!.EndPositions.Map[I("A")][I("pattern")]);
        var jan = Generator.Generate(new("2027-01", s, History: [Confirm(dec.Draft)], Budget: new(LocalMoves: 0))); Assert.NotEqual(GenerationStatus.CONFIG_INVALID, jan.Status); Assert.DoesNotContain(jan.Evaluation!.Violations, v => v.Severity == Severity.Required);
        Assert.Contains(jan.Draft!.Cells, c => c.Date.Day == 1 && c.WorkerId == I("A") && c.State == CellState.PatternOff);
    }
    [Fact] public void T24_ConfirmedNewPatternVersionDoesNotReinterpretOldRuns()
    {
        var s = Pattern() with { Rules = [] }; var dec = Confirm(Generator.Generate(new("2026-12", s, PatternPositions)).Draft!);
        var newTrack = s.Tracks[0] with { Steps = [new(I("morning"), 3), new(I("mid"), 2), new(I("night"), 2), new(null, 2)] };
        var changed = s with { PatternVersion = 2, Tracks = [newTrack], Rules = [Rule(RuleKind.PatternOrder, severity: Severity.Required), Rule(RuleKind.PatternRunLength, severity: Severity.Required)] };
        var p = EmptyPositions with { Map = changed.Workers.ToDictionary(w => w.Id, _ => (IReadOnlyDictionary<string, TrackPosition>)new Dictionary<string, TrackPosition> { [newTrack.Id] = new(0, 1) }) };
        var r = Generator.Generate(new("2027-01", changed, p, [dec])); Assert.Equal(GenerationStatus.OK, r.Status); Assert.Empty(r.Evaluation!.Violations);
    }
    [Fact] public void FairnessUsesTheSameConfirmationForAStoredSequentialPointerMismatch()
    {
        var s = Own(); var dec = Confirm(Generator.Generate(new("2026-12", s, OwnPositions)).Draft!);
        dec = dec with { Cells = dec.Cells.Select(c => c.Date.Day == 31 ? c with { WorkerId = I("E"), Origin = CellOrigin.Manual } : c).ToArray() };
        var nextSettings=Fair(January(s));
        var r=Generator.Generate(new("2027-01",nextSettings,History:[dec]));
        Assert.Equal(GenerationStatus.CONFIG_INVALID,r.Status);
        Assert.Null(r.Draft);
        var recovery=Assert.IsType<RecoveryResult>(r.Recovery);
        Assert.Equal(I("C"),recovery.Suggested.QueueNext[I("week")]);
        Assert.Equal(new QueueTurnDifference(I("C"),I("A")),recovery.QueueTurnDifferences[I("week")]);
        Assert.NotNull(Generator.Generate(new("2027-01",nextSettings,recovery.Suggested,[dec])).Draft);
    }
    [Fact] public void T27_InconsistentSavedPointerNeedsConfirmation()
    {
        var s = Own(); var dec = Confirm(Generator.Generate(new("2026-12", s, OwnPositions)).Draft!);
        dec = dec with { EndPositions = dec.EndPositions with { QueueNext = new Dictionary<string, string> { [I("week")] = I("E"), [I("sat")] = I("C") } } };
        var r=Generator.Generate(new("2027-01",January(s),History:[dec]));
        Assert.True(r.Recovery!.NeedsConfirmation);
        Assert.Equal(I("E"),r.Recovery.Suggested.QueueNext[I("week")]);
        Assert.Equal(new QueueTurnDifference(I("E"),I("C")),r.Recovery.QueueTurnDifferences[I("week")]);
        Assert.DoesNotContain(I("sat"),r.Recovery.QueueTurnDifferences.Keys);
    }
    [Fact] public void T23_PatternPositionCanBeRecoveredWithoutSavedState()
    {
        var s = Pattern() with { Rules = [] }; var d = Confirm(Generator.Generate(new("2026-12", s, PatternPositions)).Draft!);
        // The contract must survive removal of the generated saved state; it is not an oracle.
        d = d with { EndPositions = EmptyPositions };
        var expected = new TrackPosition(0, 2); // Plan AC10: B is morning day 2 on 2027-01-01, including Dec31 LeaveBlank.
        d = d with { Cells = d.Cells.Select(c => c.Date.Day == 31 && c.WorkerId == I("B") ? c with { State = CellState.LeaveBlank } : c).ToArray(), EndPositions = EmptyPositions };
        var recovered = PositionRecovery.Recover(d, s.Tracks[0], I("B")); Assert.Equal("ready", recovered.State); Assert.Equal(expected, recovered.Position);
        var next = Generator.Generate(new("2027-01", s, History: [d])); Assert.NotNull(next.Draft);
        Assert.Equal(GenerationStatus.CONFIG_INVALID, Generator.Generate(new("2027-02", s, History: [d])).Status);
    }
    [Fact] public void T24_PatternVersionChangesRequireConfirmation()
    {
        var s = Pattern(); var first = Confirm(Generator.Generate(new("2026-12", s, PatternPositions)).Draft!);
        var r = Generator.Generate(new("2027-01", s with { PatternVersion = s.PatternVersion + 1 }, History: [first])); Assert.True(r.Recovery!.NeedsConfirmation);
        var explicitChoice = Generator.Generate(new("2027-01", s with { PatternVersion = s.PatternVersion + 1 }, r.Recovery.Suggested, [first])); Assert.NotNull(explicitChoice.Draft);
    }
    [Fact] public void T25_ModeReturnShowsLastSequentialStateAndReentryStartsNewLedger()
    {
        var s = Own(); var dec = Confirm(Generator.Generate(new("2026-12", s, OwnPositions)).Draft!);
        var fair = DefaultSettings.SelectMode(January(s), ScheduleMode.Fairness);
        var jan = Confirm(Generator.Generate(new("2027-01", fair, History: [dec], Seed: 3)).Draft!);
        var r = Generator.Generate(new("2027-02", s, History: [dec, jan])); Assert.True(r.Recovery!.NeedsConfirmation); Assert.Equal(I("C"), r.Recovery.Suggested.QueueNext[I("week")]);
        var equal = s with { Carry = CarryMode.Equalize }; r = Generator.Generate(new("2027-02", equal, r.Recovery.Suggested, [dec, jan]));
        Assert.All(r.Draft!.Baselines, l => Assert.Equal("2027-02", l.LedgerStartMonth)); Assert.Contains(r.Evaluation!.Notes, n => n.Code == "LEDGER_RESTART");
    }
    [Fact] public void T23_EmptyConfirmedMonthPreservesPointerAndDeferred()
    {
        var s = Own(); s = s with { Tracks = s.Tracks.Select(t => t with { LeaveTurnPolicy = LeaveTurnPolicy.ReturnFirst }).ToArray(), Rules = [Rule(RuleKind.Unavailable, severity: Severity.Required)], DayClasses = s.DayClasses.Select(d => d with { Working = false }).ToArray() };
        var p = OwnPositions with { QueueDeferred = new Dictionary<string, IReadOnlyList<DeferredTurn>> { [I("week")] = [new(I("B"), D(1), 1)] } };
        var dec = Confirm(Generator.Generate(new("2026-12", s, p)).Draft!);
        var jan = Generator.Generate(new("2027-01", January(s), History: [dec])); Assert.Equal(I("A"), jan.Draft!.EndPositions.QueueNext[I("week")]); Assert.Single(jan.Draft.EndPositions.QueueDeferred[I("week")]);
    }
    [Fact] public void T44_MissingDeferredStateReplaysOriginalInput()
    {
        var s = OnlyWeek(Own(), ["A", "B", "C"]); s = s with { Tracks = [s.Tracks[0] with { LeaveTurnPolicy = LeaveTurnPolicy.ReturnFirst }], Rules = [Rule(RuleKind.Unavailable, severity: Severity.Required)],
            Workers = s.Workers.Select(w => w.Name == "B" ? w with { UnavailableDates = [D(31)] } : w).ToArray(), DateExceptions = Enumerable.Range(1, 30).Select(day => new DateException(D(day), DateExceptionKind.Off, [], [])).ToArray() };
        var p = OwnPositions with { QueueNext = new Dictionary<string, string> { [I("week")] = I("B") } };
        var d = Confirm(Generator.Generate(new("2026-12", s, p)).Draft!); d = d with { EndPositions = d.EndPositions with { QueueDeferred = new Dictionary<string, IReadOnlyList<DeferredTurn>>() } };
        var january = January(s) with { DateExceptions = [] };
        var r = Generator.Generate(new("2027-01", january, History: [d]));
        // QA T44 requires replay + confirmation, not silent acceptance of the replay.
        Assert.Null(r.Draft); Assert.True(r.Recovery!.NeedsConfirmation);
        Assert.Equal(I("A"), r.Recovery.Suggested.QueueNext[I("week")]);
        Assert.Equal(new DeferredTurn(I("B"), D(31), 1), Assert.Single(r.Recovery.Suggested.QueueDeferred[I("week")]));
        var confirmedPositions = EmptyPositions with { QueueNext = new Dictionary<string, string> { [I("week")] = I("A") },
            QueueDeferred = new Dictionary<string, IReadOnlyList<DeferredTurn>> { [I("week")] = [new(I("B"), D(31), 1)] } };
        var accepted = Generator.Generate(new("2027-01", january, confirmedPositions, [d]));
        Assert.Equal("B", Names(accepted.Draft!, 4)); Assert.True(accepted.Draft!.Cells.Single(c => c.Date.Day == 4).FulfillsDeferredTurn);
    }
}
