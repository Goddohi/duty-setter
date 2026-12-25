namespace DutySetter.Engine.Fairness;

public static class LocalSearch
{
    public static (IReadOnlyList<RosterCell> Cells, int Moves) Improve(IReadOnlyList<RosterCell> cells, SolveRequest request, CancellationToken ct)
    {
        var settings = EngineContext.ActiveSettings(request.Ctx.Settings, request.ActiveRuleIds);
        var ctx = request.Ctx with { Settings = settings }; var prng = new Prng(request.Seed ^ 0x51633);
        var state = new ObjectiveState(new RosterView(cells), ctx); int attempts = 0, stagnant = 0;
        var protectedPattern = settings.Rules.Any(r => r.Enabled && r.Severity == Severity.Required && r.Kind is RuleKind.PatternOrder or RuleKind.PatternRunLength);
        var hardRules = settings.Rules.Where(r => r.Enabled && r.Severity == Severity.Required && r.Kind is not (RuleKind.DailyStaffing or RuleKind.Fairness or RuleKind.DayBalance)).Select(RosterEvaluator.CreateRule).ToArray();
        var rejectedMoves = new HashSet<string>(StringComparer.Ordinal);
        var startingAssignments=request.QueueStarts.Select(start=>(start.Date,Track:(string?)start.TrackId,Worker:(string?)start.WorkerId)).ToHashSet();
        while (attempts < request.Budget.LocalMoves && state.Roster.Shifts.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            if (state.Value.Required == 0 && state.Value.Fairness == 0 && state.Value.Recommended == 0) break;
            attempts++;
            var list = state.Roster.Shifts; var a = list[prng.Next(list.Count)];
            RosterMove move;
            if (protectedPattern)
            {
                // Only exchange complete work segments between people when pattern rules are hard.
                var group = list.Where(c => c.WorkerId == a.WorkerId && c.TrackId == a.TrackId && c.ShiftTypeId == a.ShiftTypeId).OrderBy(c => c.Date).ToArray();
                var index = Array.IndexOf(group, a); int first = index, last = index;
                while (first > 0 && group[first - 1].Date.DayNumber + 1 == group[first].Date.DayNumber) first--;
                while (last + 1 < group.Length && group[last].Date.DayNumber + 1 == group[last + 1].Date.DayNumber) last++;
                var other = settings.Workers[prng.Next(settings.Workers.Count)].Id;
                var segment = group.Skip(first).Take(last - first + 1).ToArray();
                var partners = list.Where(c => c.WorkerId == other && c.TrackId == a.TrackId && c.Date >= segment[0].Date && c.Date <= segment[^1].Date).ToArray();
                if (partners.Length != segment.Length) continue;
                move = new(segment.Select(c => new CellChange(c, c with { WorkerId = other })).Concat(partners.Select(c => new CellChange(c, c with { WorkerId = a.WorkerId }))).ToArray());
            }
            else if (attempts % 2 == 0)
            {
                var b = list[prng.Next(list.Count)];
                if (a.WorkerId == b.WorkerId || a.TrackId != b.TrackId || (a.Date != b.Date && a.ShiftTypeId != b.ShiftTypeId)) continue;
                move = new([new(a, a with { WorkerId = b.WorkerId }), new(b, b with { WorkerId = a.WorkerId })]);
            }
            else
            {
                var candidates = EngineContext.Members(settings, new(a.Date, a.TrackId, a.ShiftTypeId!, 0));
                if (candidates.Count == 0) continue;
                var id = candidates[prng.Next(candidates.Count)].Id;
                if (id == a.WorkerId) continue;
                move = new([new(a, a with { WorkerId = id })]);
            }
            move = PatternCompletion.CompleteMove(state.Roster, move, ctx);
            if (move.Changes.Any(change => change.Before is { CountsAsFixed: true } or { FulfillsDeferredTurn: true } or { FixedReplacementFor: not null })) continue;
            if(startingAssignments.Count>0&&move.Changes.Any(change=>change.Before is { } before&&
                startingAssignments.Contains((before.Date,before.TrackId,before.WorkerId))))continue;
            var moveKey = string.Join(';', move.Changes.Select(c => $"{c.Before?.Date.DayNumber}:{c.Before?.WorkerId}:{c.Before?.ShiftTypeId}:{c.Before?.TrackId}>{c.After?.WorkerId}"));
            if (rejectedMoves.Contains(moveKey)) continue;
            if (move.Changes.Any(c => c.After is { State: CellState.Shift, WorkerId: { } id } after && (!EngineContext.Members(settings, new(after.Date, after.TrackId, after.ShiftTypeId!, 0)).Any(w => w.Id == id) || !EngineContext.Available(settings, settings.Workers.First(w => w.Id == id), new(after.Date, after.TrackId, after.ShiftTypeId!, 0))))) { rejectedMoves.Add(moveKey); continue; }
            // Once the equalization quotas are attained, optimize type/time/weekend distribution without undoing them.
            if (settings.Carry == CarryMode.Equalize && request.Quotas is { } quotas && ctx.FairnessGroups.Any(g =>
            {
                bool InGroup(RosterCell c) => c.State == CellState.Shift && g.Demand.Any(d => d.TrackId == c.TrackId && d.ShiftTypeId == c.ShiftTypeId);
                var target = quotas.ByGroup.GetValueOrDefault(g.GroupId);
                if (target is null || !target.All(p => state.Roster.ForWorker(p.Key).Count(InGroup) == p.Value)) return false;
                return move.Changes.SelectMany(c => new[] { c.Before?.WorkerId, c.After?.WorkerId }).OfType<string>().Distinct().Any(id =>
                    move.Changes.Sum(c => (c.After is { } a && a.WorkerId == id && InGroup(a) ? 1 : 0) - (c.Before is { } b && b.WorkerId == id && InGroup(b) ? 1 : 0)) != 0);
            })) continue;
            if (new StructuralChecks().CheckMove(state.Roster, move, ctx).ByRuleId.Values.Any(v => v > 0) || hardRules.Any(r => r.CheckMove(state.Roster, move, ctx).ByRuleId.Values.Any(v => v > 0))) { rejectedMoves.Add(moveKey); continue; }
            var old = state.Value; state.Apply(move);
            int compare = state.Value.CompareTo(old);
            if (compare > 0) { state.Apply(new(move.Changes.Select(c => new CellChange(c.After, c.Before)).ToArray())); rejectedMoves.Add(moveKey); }
            else rejectedMoves.Clear();
            if (compare < 0) stagnant = 0; else stagnant++;
            if (stagnant > Math.Max(1000, list.Count * 30)) break;
        }
        return (state.Roster.Cells, attempts);
    }
}
