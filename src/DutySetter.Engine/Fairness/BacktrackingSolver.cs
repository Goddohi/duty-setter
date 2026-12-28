using DutySetter.Engine.Sequential;

namespace DutySetter.Engine.Fairness;

public sealed class BacktrackingSolver : IFairnessSolver
{
    public SolveOutcome Solve(SolveRequest request, CancellationToken cancellationToken) =>
        Solve(request,cancellationToken,null);

    internal SolveOutcome Solve(SolveRequest request,CancellationToken cancellationToken,Action? onFirstNode)
    {
        var settings = EngineContext.ActiveSettings(request.Ctx.Settings, request.ActiveRuleIds);
        var ctx = request.Ctx with { Settings = settings }; long nodes = 0; DateOnly? stalled = null;
        var rejections = new SortedDictionary<string, int>(StringComparer.Ordinal); var best = new List<RosterCell>();
        SolveOutcome Result(SolveKind kind, IReadOnlyList<RosterCell> cells, int moves = 0) => new(kind, cells, new(nodes, moves, stalled, rejections));
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var slots = request.Demand.Slots.OrderBy(s => s.Date).ThenByDescending(request.PinnedAssignments.ContainsKey)
                .ThenBy(s => EngineContext.Members(settings, s).Count(w => EngineContext.Available(settings, w, s))).ThenBy(s => Array.FindIndex(settings.ShiftTypes.ToArray(), t => t.Id == s.ShiftTypeId)).ThenBy(s => s.TrackId, StringComparer.Ordinal).ThenBy(s => s.Index).ToArray();
            var required = settings.Rules.Where(r => r.Enabled && r.Severity == Severity.Required &&
                r.Kind is not (RuleKind.Fairness or RuleKind.DayBalance or RuleKind.DailyStaffing)).ToArray();
            var hardRules = required.Select(RosterEvaluator.CreateRule).ToArray();
            var random = new Prng(request.Seed); var cells = new List<RosterCell>(); bool exhaustedBudget = false;
            var available = slots.Select(slot => EngineContext.Members(settings, slot).Where(w => EngineContext.Available(settings, w, slot, request.ActiveRuleIds)).ToArray()).ToArray();
            var totals = new Dictionary<(string Group, string Worker), int>();
            var types = new Dictionary<(string Group, string Worker, string Shift), int>(); var weekend = new Dictionary<(string Group, string Worker), int>();
            var hours = new Dictionary<(string Group, string Worker), decimal>();
            var starts=request.QueueStarts.ToDictionary(start=>(start.Date,start.TrackId),start=>start.WorkerId);
            var firstOpen=slots.Where(slot=>!request.PinnedAssignments.ContainsKey(slot)).GroupBy(slot=>(slot.Date,slot.TrackId))
                .ToDictionary(group=>group.Key,group=>group.First());
            var pinnedWorkers=request.PinnedAssignments.Values.Select(cell=>(cell.Date,cell.TrackId,cell.WorkerId)).ToHashSet();
            bool dateLocks=request.PinnedAssignments.Values.Any(c=>c.IsDateLocked);
            if (starts.Count==0 && request.PinnedAssignments.Count==0 && request.UsePatternInitial && settings.Tracks.Any(t => t.Form == TrackForm.Pattern) && settings.Rules.Any(r => r.Enabled && r.Severity == Severity.Required && r.Kind is RuleKind.PatternOrder or RuleKind.PatternRunLength))
            {
                var initial = SequentialExpander.Expand(ctx, cancellationToken);
                var evaluated = RosterEvaluator.Evaluate(new RosterView(initial.Cells), ctx);
                bool demandMatch = slots.GroupBy(s => (s.Date, s.TrackId, s.ShiftTypeId)).All(g => initial.Cells.Count(c => c.State == CellState.Shift && c.Date == g.Key.Date && c.TrackId == g.Key.TrackId && c.ShiftTypeId == g.Key.ShiftTypeId) == g.Count());
                if (demandMatch && !evaluated.Violations.Any(v => v.Severity == Severity.Required || v.Kind == RuleKind.Structural))
                { var improved = LocalSearch.Improve(initial.Cells, request, cancellationToken); return Result(SolveKind.Found, improved.Cells, improved.Moves); }
            }
            var rules = hardRules.Prepend(new StructuralChecks()).ToArray();
            // With one assignment per day, overlap and a one-day rest depend only on
            // this worker's shifts today and yesterday. The slot fixes the date and
            // shift. History and settings are constant for this search. Keep the
            // original rule checks on misses and preserve candidate/PRNG order.
            bool local = !settings.AllowMultipleShiftsPerDay && request.PinnedAssignments.Count == 0 &&
                settings.Tracks.All(t => t.Form == TrackForm.Queue) &&
                required.All(r => r.Kind == RuleKind.Unavailable ||
                        r.Kind == RuleKind.ShiftSpecific && r.Params is RestAfterShiftParams { RestDays: 1 });
            if (local && !request.AllowQueueStartChanges && starts.Count > 0)
            {
                // These first assignments are compulsory in the strict pass. No
                // other seat can repair a duplicate day or a next-day rest conflict
                // when the worker already has one shift on that day. Generator can
                // go directly to its usual retry with flexible starts.
                var forced = new RosterView(firstOpen.Values
                    .Where(slot => slot.TrackId is not null && starts.ContainsKey((slot.Date, slot.TrackId)))
                    .Select(slot => EngineContext.Cell(slot, starts[(slot.Date, slot.TrackId!)])));
                var conflict = rules.SelectMany(rule => rule.Evaluate(forced, ctx)).FirstOrDefault();
                if (conflict is not null)
                {
                    rejections[conflict.RuleId] = 1;
                    stalled = conflict.Dates.LastOrDefault();
                    return Result(SolveKind.ProvenInfeasible, []);
                }
            }
            var decisions = new Dictionary<(int, string, string?, string?), string?>();
            string? CheckCandidate(int i, string workerId, RosterCell c, bool dateLocked)
            {
                var slot = slots[i];
                string? yesterday = null, today = null;
                if (local)
                {
                    for (int j = cells.Count - 1; j >= 0; j--)
                    {
                        var prior = cells[j];
                        if (slot.Date.DayNumber - prior.Date.DayNumber > 1) break;
                        if (prior.WorkerId != workerId) continue;
                        if (prior.Date == slot.Date) today = prior.ShiftTypeId;
                        else yesterday = prior.ShiftTypeId;
                    }
                    if (decisions.TryGetValue((i, workerId, yesterday, today), out var decision)) return decision;
                }
                var result = EvaluateCandidate();
                if (local) decisions[(i, workerId, yesterday, today)] = result;
                return result;

                string? EvaluateCandidate()
                {
                    var prefix = new PartialRoster(PatternCompletion.Through(cells, ctx, slot.Date.AddDays(-1)));
                    var fixedPrefix=dateLocked?
                        new PartialRoster(prefix.Cells.Where(cell=>cell.CountsAsFixed||cell.FulfillsDeferredTurn)):null;
                    foreach(var rule in rules)
                    {
                        var evaluated=rule.CanAssign(prefix,new(c.Date,workerId,c.ShiftTypeId!,c.TrackId),ctx);
                        if(evaluated.Allowed)continue;
                        if(fixedPrefix is not null&&!DateLockedSeats.IntroducesConflict(rule,c,fixedPrefix,prefix,ctx))continue;
                        return evaluated.RuleId;
                    }
                    return null;
                }
            }
            bool Fill(int i)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (nodes >= request.Budget.Nodes) { exhaustedBudget = true; return false; }
                nodes++;
                if (nodes == 1 && onFirstNode is not null)
                {
                    onFirstNode();
                    cancellationToken.ThrowIfCancellationRequested();
                }
                if (cells.Count > best.Count) best = cells.ToList();
                if (i == slots.Length) return true;
                var slot = slots[i]; stalled = stalled is null || slot.Date > stalled ? slot.Date : stalled;
                var pin = request.PinnedAssignments.GetValueOrDefault(slot);
                var start=slot.TrackId is { } trackId&&firstOpen.GetValueOrDefault((slot.Date,trackId))==slot
                    ?starts.GetValueOrDefault((slot.Date,trackId)):null;
                var preferred=pin?.WorkerId??(pinnedWorkers.Contains((slot.Date,slot.TrackId,start))?null:start);
                bool locked=pin is not null||preferred is not null&&!request.AllowQueueStartChanges;
                bool isWeekend = DayClassifier.Classify(slot.Date, ctx.Holidays) != DayClass.Weekday;
                var group = ctx.FairnessGroups.FirstOrDefault(g => g.Demand.Any(d => d.TrackId == slot.TrackId && d.ShiftTypeId == slot.ShiftTypeId));
                var groupId = group?.GroupId ?? "";
                var quota = group is not null ? request.Quotas?.ByGroup.GetValueOrDefault(group.GroupId) : null;
                var candidates=pin is {IsDateLocked:true}?settings.Workers.Where(w=>w.Id==pin.WorkerId).ToArray():available[i];
                var tie = candidates.ToDictionary(w => w.Id, _ => random.Next(), StringComparer.Ordinal);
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
                foreach (var worker in candidates.Where(w=>!locked||w.Id==preferred).OrderByDescending(w=>w.Id==preferred)
                             .ThenBy(Cost).ThenBy(w => tie[w.Id]).ThenBy(w => w.DisplayOrder))
                {
                    var c = pin ?? EngineContext.Cell(slot, worker.Id);
                    var rejection=CheckCandidate(i,worker.Id,c,pin?.IsDateLocked==true);
                    if(rejection is not null){rejections[rejection]=rejections.GetValueOrDefault(rejection)+1;continue;}
                    var metricKey = (groupId, worker.Id); var typeKey = (groupId, worker.Id, slot.ShiftTypeId);
                    cells.Add(c); totals[metricKey] = totals.GetValueOrDefault(metricKey) + 1; types[typeKey] = types.GetValueOrDefault(typeKey) + 1;
                    if (isWeekend) weekend[metricKey] = weekend.GetValueOrDefault(metricKey) + 1;
                    var h = settings.ShiftTypes.First(t => t.Id == slot.ShiftTypeId).Hours; hours[metricKey] = hours.GetValueOrDefault(metricKey) + h;
                    bool dayEnd = i + 1 == slots.Length || slots[i + 1].Date != slot.Date;
                    var completed = dayEnd && !local ? new PartialRoster(PatternCompletion.Through(cells, ctx, slot.Date)) : null;
                    var incomplete = dayEnd && !local ? hardRules.Select(r => r.CheckDayComplete(completed!, slot.Date, ctx)).FirstOrDefault(d => !d.Allowed) : null;
                    if (dayEnd && !local && incomplete is null)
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
            var unavoidable=dateLocks?RosterEvaluator.Evaluate(new RosterView(improvement.Cells.Where(c=>c.CountsAsFixed||c.FulfillsDeferredTurn)),ctx)
                .Violations.Where(v=>v.Kind is not (RuleKind.DailyStaffing or RuleKind.Fairness or RuleKind.DayBalance)).ToArray():[];
            bool hasRepairableViolation=result.Violations.Any(v=>(v.Severity==Severity.Required||v.Kind==RuleKind.Structural)&&
                !unavoidable.Any(prior=>prior.RuleId==v.RuleId&&prior.Dates.SequenceEqual(v.Dates)&&prior.WorkerIds.SequenceEqual(v.WorkerIds)&&
                    prior.Cells.SequenceEqual(v.Cells)));
            return Result(hasRepairableViolation ? SolveKind.BudgetExceeded : SolveKind.Found, improvement.Cells, improvement.Moves);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { return Result(SolveKind.Cancelled, []); }
    }
}
