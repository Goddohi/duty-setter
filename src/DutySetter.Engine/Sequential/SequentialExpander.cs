namespace DutySetter.Engine.Sequential;

public sealed record Expansion(IReadOnlyList<RosterCell> Cells, StartPositions EndPositions, IReadOnlyList<TurnEvent> Events, IReadOnlyList<Violation>? Blocked = null);

public static class SequentialExpander
{
    public static Expansion Expand(EvaluationContext ctx, CancellationToken cancellationToken,IReadOnlyList<RosterCell>? dateLocks=null)
    {
        var opening = ctx.StartPositions ?? EngineContext.EmptyPositions();
        var map = opening.Map.ToDictionary(p => p.Key, p => p.Value.ToDictionary(v => v.Key, v => v.Value, StringComparer.Ordinal), StringComparer.Ordinal);
        var heldCells=(dateLocks??[]).Select(cell=>cell with {FulfillsDeferredTurn=false}).ToArray();
        var queues = new QueueExpander(opening,heldCells); var cells = new List<RosterCell>(); var blocked = new List<Violation>();
        var locks=heldCells.ToLookup(cell=>cell.Date);
        var leave = ctx.Settings.Rules.FirstOrDefault(r => r.Enabled && r.Kind == RuleKind.Unavailable);
        foreach (var day in ctx.Days)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var held=locks[day.Date].ToLookup(cell=>cell.TrackId);
            cells.AddRange(locks[day.Date]);
            var fixedSeats = new Dictionary<string, FixedDay>(StringComparer.Ordinal);
            foreach (var resolved in day.Tracks)
                if (ctx.Settings.Tracks.FirstOrDefault(t => t.Id == resolved.TrackId && t.Form == TrackForm.Queue) is { } queue)
                    fixedSeats[queue.Id] = FixedWeekdays.Reserve(queue,day,queue.QueueShiftTypeId!,resolved.Demand.Sum(d=>d.Required),cells,ctx,heldCells);
            foreach (var track in ctx.Settings.Tracks)
            {
                if (track.Form == TrackForm.Queue) queues.Cleanup(track, day.Date, ctx);
                var resolved = day.Tracks.FirstOrDefault(t => t.TrackId == track.Id);
                if (resolved is null) continue;
                if (track.Form == TrackForm.Queue) { queues.Day(track,day,cells,ctx,fixedSeats[track.Id]); continue; }
                foreach (var id in track.PatternWorkerIds.OrderBy(id => ctx.Settings.Workers.First(w => w.Id == id).DisplayOrder).ThenBy(id => id, StringComparer.Ordinal))
                {
                    var worker = ctx.Settings.Workers.First(w => w.Id == id);
                    if (worker.Archived || !EmploymentPeriod.Contains(worker, day.Date)) continue;
                    if (!map.TryGetValue(id, out var positions)) map[id] = positions = new(StringComparer.Ordinal);
                    var p = positions.GetValueOrDefault(track.Id, new(0, 1)); var step = track.Steps[p.StepIndex];
                    var state = step.ShiftTypeId is null ? CellState.PatternOff :
                        !worker.CanWorkOn(day.Date,ctx.Settings.WeekStart) || leave?.Severity == Severity.Required && worker.UnavailableDates.Contains(day.Date)
                            ? CellState.LeaveBlank : CellState.Shift;
                    var c = new RosterCell(day.Date, id, step.ShiftTypeId, track.Id, state, CellOrigin.Generated);
                    if(held[track.Id].Any(cell=>cell.WorkerId==id))
                    {
                        positions[track.Id] = p.DayInStep < step.Days ? p with { DayInStep = p.DayInStep + 1 } : new((p.StepIndex + 1) % track.Steps.Count, 1);
                        continue;
                    }
                    if (state == CellState.Shift && !EngineContext.CanAdd(cells, c, ctx))
                    { blocked.AddRange(new StructuralChecks().Evaluate(new RosterView(cells.Append(c)), ctx)); c = c with { WorkerId = null, State = CellState.Unfilled }; }
                    cells.Add(c);
                    positions[track.Id] = p.DayInStep < step.Days ? p with { DayInStep = p.DayInStep + 1 } : new((p.StepIndex + 1) % track.Steps.Count, 1);
                }
            }
        }
        var end = opening with { Map = new SortedDictionary<string, IReadOnlyDictionary<string, TrackPosition>>(map.ToDictionary(p => p.Key, p => (IReadOnlyDictionary<string, TrackPosition>)new SortedDictionary<string, TrackPosition>(p.Value, StringComparer.Ordinal)), StringComparer.Ordinal) };
        return new(cells, queues.Finish(end), queues.Events, blocked.Concat(queues.Blocked).ToArray());
    }
}
