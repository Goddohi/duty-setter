namespace DutySetter.Engine;

/// <summary>Protect the next confirmed month without moving its assignments or retrying the solver.</summary>
public static class FollowingBoundary
{
    static string Key(Violation v) => $"{v.RuleId}|{string.Join(',',v.WorkerIds)}|{string.Join(',',v.Dates)}|{v.MessageKo}";

    private static Func<IReadOnlyList<RosterCell>,Violation[]> BoundaryCheck(DraftRoster draft, ConfirmedRoster following,
        IReadOnlyList<ConfirmedRoster> prior)
    {
        var next = following.Snapshot;
        var rules = next.Settings.Rules.Where(r => r.Enabled && r.Kind is
            RuleKind.ShiftSpecific or RuleKind.MinRestHours or RuleKind.MaxConsecutiveWork)
            .Select(RosterEvaluator.CreateRule).Prepend(new StructuralChecks()).ToArray();
        var nextView = new RosterView(following.Cells);
        var nextCtx = EngineContext.Create(new(following.YearMonth, next.Settings, History: prior),
            next.Settings, next.OpeningPositions, next.OpeningBaselines);
        var month = new ConfirmedRoster(draft.YearMonth, draft.Cells, draft.Snapshot, draft.EndPositions,
            draft.Baselines, draft.TurnEvents, [], draft.Output);
        var existing = rules.SelectMany(r => r.Evaluate(nextView, nextCtx)).Select(Key).ToHashSet();
        Violation[] Conflicts(IReadOnlyList<RosterCell> cells)
        {
            var context = nextCtx with { History = [..prior, month with { Cells = cells }] };
            return rules.SelectMany(r => r.Evaluate(nextView, context)).Where(v => !existing.Contains(Key(v))).ToArray();
        }
        return Conflicts;
    }

    // Adjusted also covers balancing. Only explain a boundary adjustment if putting the
    // requested person back would actually introduce a conflict in the following roster.
    public static Violation? AdjustmentReason(DraftRoster draft, RosterCell actual, string selected,
        ConfirmedRoster following, IReadOnlyList<ConfirmedRoster> prior)
    {
        if (actual.Origin != CellOrigin.Adjusted || SharedSeats.Enabled(draft.Snapshot.Settings)) return null;
        var check = BoundaryCheck(draft, following, prior);
        var existing = check(draft.Cells).Select(Key).ToHashSet();
        var requested = draft.Cells.Select(c => c == actual ? c with { WorkerId = selected } : c).ToArray();
        return check(requested).FirstOrDefault(v => v.WorkerIds.Contains(selected) && !existing.Contains(Key(v)));
    }

    public static GenerateResult Protect(GenerateResult result, ConfirmedRoster following,
        IReadOnlyList<ConfirmedRoster> prior, CancellationToken ct)
    {
        if (result.Draft is not { } draft || result.Report is not null ||
            EngineContext.Month(DayResolver.MonthStart(draft.YearMonth).AddMonths(1)) != following.YearMonth)
            return result;
        var s = draft.Snapshot.Settings;
        if (SharedSeats.Enabled(s)) return result;

        var conflictsFor = BoundaryCheck(draft, following, prior);
        var conflicts = conflictsFor(draft.Cells);
        if (conflicts.Length == 0) return result;

        var ctx = EngineContext.Create(new(draft.YearMonth, s, History: prior), s,
            draft.Snapshot.OpeningPositions, draft.Snapshot.OpeningBaselines);
        var view = new RosterView(draft.Cells);
        bool changed = false;
        foreach (var cell in view.Shifts.OrderByDescending(c => c.Date))
        {
            ct.ThrowIfCancellationRequested();
            if (conflicts.Length == 0) break;
            if (cell.CountsAsFixed || cell.FulfillsDeferredTurn || cell.FixedReplacementFor is not null ||
                cell.Origin == CellOrigin.Manual || !conflicts.Any(v => v.WorkerIds.Contains(cell.WorkerId!))) continue;
            var track = s.Tracks.FirstOrDefault(t => t.Id == cell.TrackId && t.Form == TrackForm.Queue);
            if (track is null) continue;
            var ids = track.QueueWorkerIds;
            int start = ids.ToList().IndexOf(cell.WorkerId!) + 1;
            var slot = new DemandSlot(cell.Date, cell.TrackId, cell.ShiftTypeId!, 0);
            foreach (var id in ids.Skip(start).Concat(ids.Take(start)))
            {
                ct.ThrowIfCancellationRequested();
                if (id == cell.WorkerId || view.ForDate(cell.Date).Any(c => c.WorkerId == id) ||
                    !EngineContext.Available(s, s.Workers.First(w => w.Id == id), slot)) continue;
                var replacement = cell with { WorkerId = id, Origin = CellOrigin.Adjusted };
                var move = new RosterMove([new(cell, replacement)]);
                var trial = view.Apply(move);
                var remaining = conflictsFor(trial.Cells);
                if (remaining.Length >= conflicts.Length || remaining.Select(Key).Except(conflicts.Select(Key)).Any() ||
                    !EngineContext.HardSafe(view, move, ctx)) continue;
                view = trial;
                conflicts = remaining;
                changed = true;
                break;
            }
        }
        if (!changed) return result;
        var replay = RosterReview.RecalculateTurns(draft with { Cells = view.Cells }, prior, ct);
        var reviewed = RosterReview.Evaluate(replay, prior);
        var evaluation = reviewed.Evaluation with { Notes = result.Evaluation?.Notes ?? reviewed.Evaluation.Notes };
        return result with { Draft = reviewed.Draft, Evaluation = evaluation,
            Status = result.Status == GenerationStatus.OK && evaluation.Violations.Count != 0
                ? GenerationStatus.OK_WITH_WARNINGS : result.Status };
    }
}
