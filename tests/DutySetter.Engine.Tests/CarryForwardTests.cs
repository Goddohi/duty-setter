using System.Text.Json;
using DutySetter.Engine.Carry;

namespace DutySetter.Engine.Tests;

public class CarryForwardTests
{
    [Fact] public void T23_FirstMonthRequiresChoicePatternAndQueue()
    { Assert.True(Generator.Generate(new("2026-12", Own())).Recovery!.NeedsConfirmation); Assert.True(Generator.Generate(new("2026-12", Pattern())).Recovery!.NeedsConfirmation); }
    [Fact] public void T23_PatternCarryAndWildcards()
    {
        var s = Pattern() with { Rules = [] }; var first = Generator.Generate(new("2026-12", s, PatternPositions)); var previous = Confirm(first.Draft!);
        var next = Generator.Generate(new("2027-01", s, History: [previous])); Assert.Equal(GenerationStatus.OK, next.Status);
        Assert.Equal(new[] { 24, 23, 23, 23 }, Counts(next.Draft!, "A", "B", "C", "D"));
        Assert.Contains(next.Draft!.Cells, c => c.Date.Day == 1 && c.WorkerId == I("A") && c.State == CellState.PatternOff);
        var wild = previous with { Cells = previous.Cells.Select(c => c.Date.Day >= 24 ? c with { State = CellState.LeaveBlank } : c).ToArray() };
        Assert.Equal("ready", PositionRecovery.Recover(wild, s.Tracks[0], I("A")).State);
        Assert.Equal("ambiguous", PositionRecovery.Recover(wild with { EndPositions = EmptyPositions }, s.Tracks[0], I("A")).State);
    }
    [Theory] [InlineData(false, GenerationStatus.OK_WITH_WARNINGS)] [InlineData(true, GenerationStatus.OK)]
    public void T22_OwnEqualize(bool adjust, GenerationStatus status)
    {
        var s = Own() with { Carry = CarryMode.Equalize, Rules = [Rule(RuleKind.DayBalance, new DayBalanceParams(1))] };
        var dec = Generator.Generate(new("2026-12", s, OwnPositions)); Assert.Equal(new[] { 6, 6, 4, 5, 5 }, Counts(dec.Draft!, "A", "B", "C", "D", "E"));
        var jan = Generator.Generate(new("2027-01", January(s) with { AdjustmentEnabled = adjust }, History: [Confirm(dec.Draft!)]));
        Assert.Equal(status, jan.Status); Assert.Equal(adjust ? new[] { 4, 4, 7, 5, 5 } : new[] { 5, 5, 5, 5, 5 }, Counts(jan.Draft!, "A", "B", "C", "D", "E"));
        Assert.Equal(adjust ? 2 : 0, jan.Draft!.Cells.Count(c => c.Origin == CellOrigin.Adjusted));
    }
    [Fact] public void T24_QueueMembershipEditsPreservePointer()
    {
        var s = Own(); var dec = Confirm(Generator.Generate(new("2026-12", s, OwnPositions)).Draft!);
        var extra = January(s) with { Workers = s.Workers.Append(Worker("F")).ToArray(), Tracks = s.Tracks.Select(t => t with { QueueWorkerIds = t.QueueWorkerIds.Append(I("F")).ToArray() }).ToArray() };
        var next = Generator.Generate(new("2027-01", extra, History: [dec])); Assert.Null(next.Recovery); Assert.Equal("C", Names(next.Draft!, 4));
        var reordered = January(s) with { Tracks = [s.Tracks[0] with { QueueWorkerIds = new[] { "C", "A", "B", "D", "E" }.Select(I).ToArray() }, s.Tracks[1]] };
        next = Generator.Generate(new("2027-01", reordered, History: [dec])); Assert.Equal("C", Names(next.Draft!, 4)); Assert.Equal("A", Names(next.Draft!, 5));
        var removed = January(s) with { Tracks = s.Tracks.Select(t => t with { QueueWorkerIds = t.QueueWorkerIds.Where(id => id != I("C")).ToArray() }).ToArray() };
        next = Generator.Generate(new("2027-01", removed, History: [dec])); Assert.Equal("D", Names(next.Draft!, 4)); Assert.Contains(next.Evaluation!.Notes, n => n.Code == "QUEUE_MEMBERSHIP_CHANGE");
    }
    [Fact] public void T27_ManualLastAssignmentRequiresConfirmation()
    {
        var s = Own(); var dec = Confirm(Generator.Generate(new("2026-12", s, OwnPositions)).Draft!);
        dec = dec with { Cells = dec.Cells.Select(c => c.Date.Day == 31 ? c with { WorkerId = I("E"), Origin = CellOrigin.Manual } : c).ToArray() };
        var r = Generator.Generate(new("2027-01", January(s), History: [dec]));
        Assert.True(r.Recovery!.NeedsConfirmation);
        Assert.Equal(I("C"),r.Recovery.Suggested.QueueNext[I("week")]);
        Assert.Equal(new QueueTurnDifference(I("C"),I("A")),r.Recovery.QueueTurnDifferences[I("week")]);
        Assert.Null(r.Draft);
    }
    [Fact] public void T44_T45_DeferredMonthCarryRoundTripAndExpiry()
    {
        var s = OnlyWeek(Own(), ["A", "B", "C"]); s = s with { Tracks = [s.Tracks[0] with { LeaveTurnPolicy = LeaveTurnPolicy.ReturnFirst }], Rules = [Rule(RuleKind.Unavailable, severity: Severity.Required)], Workers = s.Workers.Select(w => w.Name == "B" ? w with { UnavailableDates = [D(31)] } : w).ToArray(), DateExceptions = Enumerable.Range(1, 30).Select(d => new DateException(D(d), DateExceptionKind.Off, [], [])).ToArray() };
        var p = OwnPositions with { QueueNext = new Dictionary<string, string> { [I("week")] = I("B") } };
        var dec = Confirm(Generator.Generate(new("2026-12", s, p)).Draft!); Assert.Equal(I("A"), dec.EndPositions.QueueNext[I("week")]); Assert.Single(dec.EndPositions.QueueDeferred[I("week")]);
        var saved = JsonSerializer.Deserialize<ConfirmedRoster>(JsonSerializer.Serialize(dec))!;
        var janSettings = January(s) with { DateExceptions = [] }; var jan = Generator.Generate(new("2027-01", janSettings, History: [saved]));
        Assert.Equal("B", Names(jan.Draft!, 4)); Assert.Equal("A", Names(jan.Draft!, 5)); Assert.True(jan.Draft!.Cells.Single(c => c.Date.Day == 4).FulfillsDeferredTurn);
        var expired = janSettings with { Workers = janSettings.Workers.Select(w => w.Name == "B" ? w with { EmploymentEnd = new(2027, 1, 3) } : w).ToArray() };
        jan = Generator.Generate(new("2027-01", expired, History: [saved])); Assert.Equal("A", Names(jan.Draft!, 4)); Assert.Contains(jan.Draft!.TurnEvents, e => e.Kind == TurnEventKind.Removed && e.WorkerId == I("B"));
    }
}
