namespace DutySetter.Engine.Carry;

public sealed record PatternRecovery(TrackPosition? Position, string State);

public static class PositionRecovery
{
    public static PatternRecovery Recover(ConfirmedRoster previous, PatternTrack track, string workerId)
        => Recover(previous.Cells, previous.EndPositions, track, workerId);

    public static PatternRecovery Recover(IReadOnlyList<RosterCell> source, StartPositions savedPositions, PatternTrack track, string workerId)
    {
        var cycle = track.Steps.SelectMany(s => Enumerable.Repeat(s.ShiftTypeId, s.Days)).ToArray();
        var cells = source.Where(c => c.WorkerId == workerId && c.TrackId == track.Id).OrderBy(c => c.Date).TakeLast(cycle.Length).ToArray();
        int Phase(TrackPosition p) => track.Steps.Take(p.StepIndex).Sum(s => s.Days) + p.DayInStep - 1;
        bool Match(int end) => cells.Select((c, i) => c.State == CellState.LeaveBlank || c.Origin == CellOrigin.Adjusted ||
            (c.State == CellState.PatternOff ? null : c.ShiftTypeId) == cycle[(end - cells.Length + i + cycle.Length * 2) % cycle.Length]).All(x => x);
        if (savedPositions.Map.TryGetValue(workerId, out var map) && map.TryGetValue(track.Id, out var saved)
            && saved.StepIndex >= 0 && saved.StepIndex < track.Steps.Count && saved.DayInStep >= 1 && saved.DayInStep <= track.Steps[saved.StepIndex].Days && Match(Phase(saved))) return new(saved, "ready");
        var matches = Enumerable.Range(0, cycle.Length).Where(Match).ToArray();
        if (matches.Length == 1) return new(FromPhase(track, matches[0]), "ready");
        if (matches.Length > 1) return new(FromPhase(track, matches[0]), "ambiguous");
        var best = Enumerable.Range(0, cycle.Length).OrderByDescending(end => cells.Select((c, i) => c.ShiftTypeId == cycle[(end - cells.Length + i + cycle.Length * 2) % cycle.Length]).Count(x => x)).First();
        return new(FromPhase(track, best), "unmatched");
    }
    public static TrackPosition FromPhase(PatternTrack track, int phase)
    {
        for (int i = 0; i < track.Steps.Count; i++)
        { if (phase < track.Steps[i].Days) return new(i, phase + 1); phase -= track.Steps[i].Days; }
        throw new ArgumentOutOfRangeException(nameof(phase));
    }
}
