using DutySetter.Engine.Carry;

namespace DutySetter.Engine.Sequential;

public static class Adjuster
{
    public static Expansion Apply(Expansion expansion, EvaluationContext ctx, CancellationToken ct)
    {
        if (!ctx.Settings.AdjustmentEnabled) return expansion;
        var view = new RosterView(expansion.Cells);
        var staffing = ctx.Settings.Rules.Any(r => r.Enabled && r.Kind == RuleKind.DailyStaffing);
        foreach (var blank in view.Cells.Where(c => c.State == CellState.LeaveBlank && c.ShiftTypeId is not null).ToArray())
        {
            ct.ThrowIfCancellationRequested();
            var candidates = view.Cells.Where(c => c.State == CellState.PatternOff && c.Date == blank.Date && c.TrackId == blank.TrackId)
                .OrderBy(c => view.ForWorker(c.WorkerId!).Count()).ThenBy(c => ctx.Settings.Workers.First(w => w.Id == c.WorkerId).DisplayOrder).ToArray();
            var repaired = false;
            foreach (var off in candidates)
            {
                var replacement = blank with { WorkerId = off.WorkerId, State = CellState.Shift, Origin = CellOrigin.Adjusted };
                var move = new RosterMove([new(off, replacement)]);
                if (!EngineContext.HardSafe(view, move, ctx)) continue;
                view = view.Apply(move); repaired = true; break;
            }
            if (!repaired && staffing) view = view.Apply(new([new(blank, blank with { WorkerId = null, State = CellState.Unfilled })]));
        }
        if (ctx.Settings.Carry == CarryMode.Equalize && ctx.Ledger.Count > 0)
        {
            var demand = new Demand(view.Shifts.Select((c, i) => new DemandSlot(c.Date, c.TrackId, c.ShiftTypeId!, i)).ToArray());
            var quotas = BalanceLedger.Allocate(ctx, demand);
            foreach (var group in ctx.FairnessGroups)
            {
                var target = quotas.ByGroup[group.GroupId];
                foreach (var cell in view.Shifts.OrderByDescending(c => c.Date).ThenBy(c => c.WorkerId, StringComparer.Ordinal).ToArray())
                {
                    ct.ThrowIfCancellationRequested();
                    if (cell.CountsAsFixed || cell.FixedReplacementFor is not null || cell.FulfillsDeferredTurn || !group.Demand.Any(d => d.TrackId == cell.TrackId && d.ShiftTypeId == cell.ShiftTypeId)) continue;
                    int Count(string id) => view.ForWorker(id).Count(c => group.Demand.Any(d => d.TrackId == c.TrackId && d.ShiftTypeId == c.ShiftTypeId));
                    if (Count(cell.WorkerId!) <= target.GetValueOrDefault(cell.WorkerId!)) continue;
                    var track = ctx.Settings.Tracks.FirstOrDefault(t => t.Id == cell.TrackId);
                    foreach (var id in group.MemberWorkerIds.Where(id => Count(id) < target.GetValueOrDefault(id)).OrderBy(Count).ThenBy(id => ctx.Settings.Workers.First(w => w.Id == id).DisplayOrder))
                    {
                        if (track?.Form == TrackForm.Queue && !track.QueueWorkerIds.Contains(id)) continue;
                        if (!EngineContext.EligibleForShift(ctx.Settings, ctx.Settings.Workers.First(w => w.Id == id), cell.Date, cell.ShiftTypeId!)) continue;
                        var off = view.Cells.FirstOrDefault(c => c.Date == cell.Date && c.WorkerId == id && c.TrackId == cell.TrackId && c.State == CellState.PatternOff);
                        if (track?.Form == TrackForm.Pattern && off is null || view.ForDate(cell.Date).Any(c => c.WorkerId == id)) continue;
                        var changes = new List<CellChange> { new(cell, cell with { WorkerId = id, Origin = CellOrigin.Adjusted }) };
                        if (off is not null) changes.Add(new(off, off with { WorkerId = cell.WorkerId, Origin = CellOrigin.Adjusted }));
                        var move = new RosterMove(changes);
                        if (EngineContext.HardSafe(view, move, ctx)) { view = view.Apply(move); break; }
                    }
                }
            }
        }
        return expansion with { Cells = view.Cells };
    }
}
