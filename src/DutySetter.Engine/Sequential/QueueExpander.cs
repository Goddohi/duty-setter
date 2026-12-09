namespace DutySetter.Engine.Sequential;

public sealed class QueueExpander
{
    private readonly Dictionary<string, string> next;
    private readonly Dictionary<string, List<DeferredTurn>> deferred;
    public List<TurnEvent> Events { get; } = [];
    public List<Violation> Blocked { get; } = [];
    public QueueExpander(StartPositions positions)
    {
        next = new(positions.QueueNext, StringComparer.Ordinal);
        deferred = positions.QueueDeferred.ToDictionary(p => p.Key, p => p.Value.ToList(), StringComparer.Ordinal);
    }
    public void Cleanup(PatternTrack track, DateOnly date, EvaluationContext ctx)
    {
        var keep = deferred.GetValueOrDefault(track.Id, []);
        foreach (var turn in keep.ToArray())
        {
            var worker = ctx.Settings.Workers.FirstOrDefault(w => w.Id == turn.WorkerId);
            if (track.LeaveTurnPolicy == LeaveTurnPolicy.LoseTurn || !track.QueueWorkerIds.Contains(turn.WorkerId) || worker is null || worker.Archived || worker.EmploymentEnd < date)
            { keep.Remove(turn); Events.Add(new(date, track.Id, turn.WorkerId, TurnEventKind.Removed, "차례 정책·명단·보관·퇴사 변경으로 보류 제거")); }
        }
        deferred[track.Id] = keep;
    }
    public void Day(PatternTrack track, ResolvedDay day, ResolvedTrackDay resolved, List<RosterCell> cells, EvaluationContext ctx)
    {
        if (track.QueueWorkerIds.Count == 0) return;
        var count = resolved.Demand.Sum(d => d.Required);
        if (count == 0) return;
        var ids = track.QueueWorkerIds;
        var shift = track.QueueShiftTypeId!;
        var pointer = next.GetValueOrDefault(track.Id, ids[0]);
        var start = Math.Max(0, ids.ToList().IndexOf(pointer));
        var keep = deferred.GetValueOrDefault(track.Id, []);
        bool mandatoryLeave = ctx.Settings.Rules.Any(r => r.Enabled && r.Kind == RuleKind.Unavailable && r.Severity == Severity.Required);
        bool returnFirst = mandatoryLeave && track.LeaveTurnPolicy == LeaveTurnPolicy.ReturnFirst;
        var chosen = new HashSet<string>(StringComparer.Ordinal);
        var assigned = 0;
        if (returnFirst)
        {
            foreach (var turn in DeferredTurns.Ordered(keep))
            {
                if (assigned >= count) break;
                var w = ctx.Settings.Workers.First(w => w.Id == turn.WorkerId);
                if (!EmploymentPeriod.Contains(w, day.Date) || w.UnavailableDates.Contains(day.Date)) continue;
                var c = new RosterCell(day.Date, w.Id, shift, track.Id, CellState.Shift, CellOrigin.Generated, true);
                if (!EngineContext.CanAdd(cells, c, ctx)) { Blocked.AddRange(new StructuralChecks().Evaluate(new RosterView(cells.Append(c)), ctx)); continue; }
                cells.Add(c); chosen.Add(w.Id); assigned++; keep.Remove(turn);
                Events.Add(new(day.Date, track.Id, w.Id, TurnEventKind.Fulfilled, null));
            }
        }
        for (var scan = 0; scan < ids.Count && assigned < count; scan++)
        {
            int index = (start + scan) % ids.Count; var id = ids[index];
            if (chosen.Contains(id)) continue;
            var worker = ctx.Settings.Workers.First(w => w.Id == id);
            if (!EmploymentPeriod.Contains(worker, day.Date) || worker.Archived) continue;
            if (mandatoryLeave && worker.UnavailableDates.Contains(day.Date))
            {
                if (returnFirst && !keep.Any(t => t.WorkerId == id))
                { keep.Add(new(id, day.Date, index)); Events.Add(new(day.Date, track.Id, id, TurnEventKind.Deferred, "휴가·불가일")); }
                continue;
            }
            var c = new RosterCell(day.Date, id, shift, track.Id, CellState.Shift, CellOrigin.Generated);
            if (!EngineContext.CanAdd(cells, c, ctx))
            { Blocked.AddRange(new StructuralChecks().Evaluate(new RosterView(cells.Append(c)), ctx)); c = c with { WorkerId = null, State = CellState.Unfilled }; }
            cells.Add(c);
            chosen.Add(id); assigned++; pointer = ids[(index + 1) % ids.Count];
        }
        while (assigned++ < count) cells.Add(new(day.Date, null, shift, track.Id, CellState.Unfilled, CellOrigin.Generated));
        next[track.Id] = pointer; deferred[track.Id] = DeferredTurns.Ordered(keep).ToList();
    }
    public StartPositions Finish(StartPositions pattern) => pattern with
    {
        QueueNext = new SortedDictionary<string, string>(next, StringComparer.Ordinal),
        QueueDeferred = new SortedDictionary<string, IReadOnlyList<DeferredTurn>>(deferred.ToDictionary(p => p.Key, p => (IReadOnlyList<DeferredTurn>)DeferredTurns.Ordered(p.Value)), StringComparer.Ordinal)
    };
}
