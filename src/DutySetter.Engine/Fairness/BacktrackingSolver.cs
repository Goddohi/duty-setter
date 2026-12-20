using DutySetter.Engine.Sequential;

namespace DutySetter.Engine.Fairness;

public sealed class BacktrackingSolver : IFairnessSolver
{
    public SolveOutcome Solve(SolveRequest request, CancellationToken cancellationToken)
    {
        var settings = EngineContext.ActiveSettings(request.Ctx.Settings, request.ActiveRuleIds);
        var ctx = request.Ctx with { Settings = settings }; long nodes = 0; DateOnly? stalled = null;
        var rejections = new SortedDictionary<string, int>(StringComparer.Ordinal); var best = new List<RosterCell>();
        SolveOutcome Result(SolveKind kind, IReadOnlyList<RosterCell> cells, int moves = 0) => new(kind, cells, new(nodes, moves, stalled, rejections));
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var slots = request.Demand.Slots.OrderBy(s => s.Date).ThenBy(s => EngineContext.Members(settings, s).Count(w => EngineContext.Available(settings, w, s))).ThenBy(s => Array.FindIndex(settings.ShiftTypes.ToArray(), t => t.Id == s.ShiftTypeId)).ThenBy(s => s.TrackId, StringComparer.Ordinal).ThenBy(s => s.Index).ToArray();
            var hardRules = settings.Rules.Where(r => r.Enabled && r.Severity == Severity.Required && r.Kind is not (RuleKind.Fairness or RuleKind.DayBalance or RuleKind.DailyStaffing)).Select(RosterEvaluator.CreateRule).ToArray();
            var random = new Prng(request.Seed); var cells = new List<RosterCell>(); bool exhaustedBudget = false;
            var available = slots.Select(slot => EngineContext.Members(settings, slot).Where(w => EngineContext.Available(settings, w, slot, request.ActiveRuleIds)).ToArray()).ToArray();
            var totals = new Dictionary<(string Group, string Worker), int>();
            var types = new Dictionary<(string Group, string Worker, string Shift), int>(); var weekend = new Dictionary<(string Group, string Worker), int>();
            var hours = new Dictionary<(string Group, string Worker), decimal>();
            var starts=request.QueueStarts.ToDictionary(start=>(start.Date,start.TrackId),start=>start.WorkerId);
            if (starts.Count==0 && request.UsePatternInitial && settings.Tracks.Any(t => t.Form == TrackForm.Pattern) && settings.Rules.Any(r => r.Enabled && r.Severity == Severity.Required && r.Kind is RuleKind.PatternOrder or RuleKind.PatternRunLength))
            {
                var initial = SequentialExpander.Expand(ctx, cancellationToken);
                var evaluated = RosterEvaluator.Evaluate(new RosterView(initial.Cells), ctx);
                bool demandMatch = slots.GroupBy(s => (s.Date, s.TrackId, s.ShiftTypeId)).All(g => initial.Cells.Count(c => c.State == CellState.Shift && c.Date == g.Key.Date && c.TrackId == g.Key.TrackId && c.ShiftTypeId == g.Key.ShiftTypeId) == g.Count());
                if (demandMatch && !evaluated.Violations.Any(v => v.Severity == Severity.Required || v.Kind == RuleKind.Structural))
                { var improved = LocalSearch.Improve(initial.Cells, request, cancellationToken); return Result(SolveKind.Found, improved.Cells, improved.Moves); }
            }
            bool Fill(int i)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (nodes >= request.Budget.Nodes) { exhaustedBudget = true; return false; }
                nodes++;
                if (cells.Count > best.Count) best = cells.ToList();
                if (i == slots.Length) return true;
                var slot = slots[i]; stalled = stalled is null || slot.Date > stalled ? slot.Date : stalled;
                var preferred=slot.Index==0&&slot.TrackId is { } trackId?starts.GetValueOrDefault((slot.Date,trackId)):null;
                bool locked=preferred is not null&&!request.AllowQueueStartChanges;
                bool isWeekend = DayClassifier.Classify(slot.Date, ctx.Holidays) != DayClass.Weekday;
                var group = ctx.FairnessGroups.FirstOrDefault(g => g.Demand.Any(d => d.TrackId == slot.TrackId && d.ShiftTypeId == slot.ShiftTypeId));
                var groupId = group?.GroupId ?? "";
                var quota = group is not null ? request.Quotas?.ByGroup.GetValueOrDefault(group.GroupId) : null;
                var tie = available[i].ToDictionary(w => w.Id, _ => random.Next(), StringComparer.Ordinal);
                var f = settings.Fairness;
                decimal Cost(Worker w)
                {
                    var key = (groupId, w.Id); var actual = totals.GetValueOrDefault(key);
                    var opening = settings.Carry == CarryMode.Equalize ? ctx.Ledger.FirstOrDefault(l => l.GroupId == groupId)?.Baselines.FirstOrDefault(b => b.WorkerId == w.Id) : null;
                    return (quota is not null && settings.Carry == CarryMode.Equalize ? (actual >= quota.GetValueOrDefault(w.Id) ? 100000 : -1000 * (quota.GetValueOrDefault(w.Id) - actual)) : 0)
                        + (f.Total.Enabled ? (actual + (opening?.TotalShifts ?? 0)) * 50 : 0)
                        + (f.PerShiftType.Enabled ? (types.GetValueOrDefault((groupId, w.Id, slot.ShiftTypeId)) + (opening?.PerShift.GetValueOrDefault(slot.ShiftTypeId) ?? 0)) * 30 : 0)
                        + (f.WeekendHoliday.Enabled && isWeekend ? (weekend.GetValueOrDefault(key) + (opening?.WeekendHoliday ?? 0)) * 100 : 0)
                        + (f.Hours.Enabled ? hours.GetValueOrDefault(key) + (opening?.Hours ?? 0) : 0);
                }
                foreach (var worker in available[i].Where(w=>!locked||w.Id==preferred).OrderByDescending(w=>w.Id==preferred)
                             .ThenBy(Cost).ThenBy(w => tie[w.Id]).ThenBy(w => w.DisplayOrder))
                {
                    var c = EngineContext.Cell(slot, worker.Id);
                    var prefix = new PartialRoster(PatternCompletion.Through(cells, ctx, slot.Date.AddDays(-1)));
                    var structural = new StructuralChecks().CanAssign(prefix, new(c.Date, worker.Id, c.ShiftTypeId!, c.TrackId), ctx);
                    if (!structural.Allowed) { rejections[structural.RuleId!] = rejections.GetValueOrDefault(structural.RuleId!) + 1; continue; }
                    var denied = hardRules.Select(r => r.CanAssign(prefix, new(c.Date, worker.Id, c.ShiftTypeId!, c.TrackId), ctx)).FirstOrDefault(d => !d.Allowed);
                    if (denied is not null) { rejections[denied.RuleId!] = rejections.GetValueOrDefault(denied.RuleId!) + 1; continue; }
                    var metricKey = (groupId, worker.Id); var typeKey = (groupId, worker.Id, slot.ShiftTypeId);
                    cells.Add(c); totals[metricKey] = totals.GetValueOrDefault(metricKey) + 1; types[typeKey] = types.GetValueOrDefault(typeKey) + 1;
                    if (isWeekend) weekend[metricKey] = weekend.GetValueOrDefault(metricKey) + 1;
                    var h = settings.ShiftTypes.First(t => t.Id == slot.ShiftTypeId).Hours; hours[metricKey] = hours.GetValueOrDefault(metricKey) + h;
                    bool dayEnd = i + 1 == slots.Length || slots[i + 1].Date != slot.Date;
                    var completed = dayEnd ? new PartialRoster(PatternCompletion.Through(cells, ctx, slot.Date)) : null;
                    var incomplete = dayEnd ? hardRules.Select(r => r.CheckDayComplete(completed!, slot.Date, ctx)).FirstOrDefault(d => !d.Allowed) : null;
                    if (dayEnd && incomplete is null)
                    {
                        var violation = hardRules.Where(r => r.Kind is RuleKind.PatternOrder or RuleKind.PatternRunLength).SelectMany(r => r.Evaluate(completed!, ctx)).FirstOrDefault();
                        if (violation is not null) incomplete = new(false, violation.RuleId, violation.MessageKo);
                    }
                    if (incomplete is null && Fill(i + 1)) return true;
                    if (incomplete is not null) rejections[incomplete.RuleId!] = rejections.GetValueOrDefault(incomplete.RuleId!) + 1;
                    cells.RemoveAt(cells.Count - 1); totals[metricKey]--; types[typeKey]--; if (isWeekend) weekend[metricKey]--; hours[metricKey] -= h;
                    if (exhaustedBudget) return false;
                }
                bool requiredStaffing = settings.Rules.Any(r => r.Enabled && r.Severity == Severity.Required && r.Kind == RuleKind.DailyStaffing);
                if (!requiredStaffing&&!locked) { cells.Add(EngineContext.Cell(slot, null)); if (Fill(i + 1)) return true; cells.RemoveAt(cells.Count - 1); }
                return false;
            }
            if (!Fill(0))
            {
                var partial = best.Concat(slots.Skip(best.Count).Select(s => EngineContext.Cell(s, null))).ToArray();
                return Result(exhaustedBudget ? SolveKind.BudgetExceeded : SolveKind.Exhausted, partial);
            }
            var full = ctx.Days.Count == 0 ? cells : PatternCompletion.Through(cells, ctx, ctx.Days[^1].Date);
            var improvement = LocalSearch.Improve(full, request, cancellationToken);
            var result = RosterEvaluator.Evaluate(new RosterView(improvement.Cells), ctx);
            return Result(result.Violations.Any(v => v.Severity == Severity.Required || v.Kind == RuleKind.Structural) ? SolveKind.BudgetExceeded : SolveKind.Found, improvement.Cells, improvement.Moves);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { return Result(SolveKind.Cancelled, []); }
    }
}
