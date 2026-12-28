using DutySetter.Domain.Determinism;
using DutySetter.Domain.Validation;
using DutySetter.Engine.Carry;
using DutySetter.Engine.Diagnosis;
using DutySetter.Engine.Sequential;
using DutySetter.Engine.Fairness;

namespace DutySetter.Engine;

public static class Generator
{
    public static GenerateResult Generate(GenerateInput input, IFairnessSolver? solver = null, CancellationToken cancellationToken = default)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var issues = SettingsValidator.ValidateForGeneration(input.Settings, input.YearMonth);
            if (issues.Count > 0) return new(GenerationStatus.CONFIG_INVALID, null, null, issues, null, null, null);
            var settings = SettingsNormalizer.Normalize(input.Settings);
            var recovery = QueueStateRecovery.Recover(input.YearMonth, settings, input.History ?? []);
            var positions = CanonicalPositions(input.Positions ?? recovery.Suggested);
            if (input.Positions is null && recovery.NeedsConfirmation) return new(GenerationStatus.CONFIG_INVALID, null, null, [], recovery, null, null);
            if(positions.QueueDeferred.Values.Any(turns=>turns.Count>0))positions=QueueExpander.NormalizeOpening(positions,settings);
            issues = SettingsValidator.ValidatePositions(settings, positions, input.YearMonth);
            if (issues.Count > 0) return new(GenerationStatus.CONFIG_INVALID, null, null, issues, recovery, null, null);
            var groups = FairnessGroupBuilder.Build(settings, input.YearMonth);
            var openingLedger = BalanceLedger.Opening(input, groups);
            var ctx = EngineContext.Create(input, settings, positions, openingLedger);
            issues=DateLockedSeats.Validate(ctx,input.DateLocks);
            if(issues.Count>0)return new(GenerationStatus.CONFIG_INVALID,null,null,issues,recovery,null,null);
            var dateLocks=input.DateLocks;
            var demand = EngineContext.Demand(ctx);
            int seed = input.Seed ?? OperationalSeed(input.YearMonth, settings, positions);
            Expansion expansion; SolveTrace? trace = null; InfeasibilityReport? report = null;
            if(SharedSeats.Enabled(settings))
                expansion=SequentialExpander.Expand(ctx,cancellationToken,dateLocks);
            else if (settings.Mode == ScheduleMode.Sequential)
                expansion = Adjuster.Apply(SequentialExpander.Expand(ctx, cancellationToken,dateLocks), ctx, cancellationToken);
            else
            {
                solver ??= new BacktrackingSolver();
                var rotation = dateLocks.Count>0||settings.Workers.Any(w => w.HasAvailabilityLimit||w.AvailableShiftTypeIds is not null) ||
                    settings.Rules.Any(r => r.Enabled && r.Kind == RuleKind.FixedWeekday) ||
                    positions.QueueDeferred.Values.Any(turns => turns.Count>0) ||
                    settings.Tracks.Any(track=>track.Form==TrackForm.Queue&&track.LeaveTurnPolicy==LeaveTurnPolicy.ReturnFirst) &&
                    settings.Rules.Any(rule=>rule.Enabled&&rule.Kind==RuleKind.Unavailable&&rule.Severity==Severity.Required)
                    ? SequentialExpander.Expand(ctx, cancellationToken,dateLocks) : null;
                var pinned = new Dictionary<DemandSlot, RosterCell>();
                if (rotation is not null)
                {
                    foreach (var group in demand.Slots.GroupBy(slot => (slot.Date, slot.TrackId, slot.ShiftTypeId)))
                    {
                        var reservations = rotation.Cells.Where(cell => cell.State == CellState.Shift &&
                            cell.Date == group.Key.Date && cell.TrackId == group.Key.TrackId && cell.ShiftTypeId == group.Key.ShiftTypeId &&
                            (cell.CountsAsFixed || cell.FulfillsDeferredTurn || cell.FixedReplacementFor is not null))
                            .OrderByDescending(cell=>cell.IsDateLocked);
                        foreach (var (slot, reservation) in group.OrderBy(slot => slot.Index).Zip(reservations))
                            pinned.Add(slot, reservation);
                    }
                }
                var required = settings.Rules.Where(r => r.Enabled && r.Severity == Severity.Required).Select(r => r.RuleId).ToHashSet(StringComparer.Ordinal);
                var quotas = BalanceLedger.Allocate(ctx, demand);
                var request = new SolveRequest(ctx, demand, required, quotas, input.Budget ?? new(), seed, input.UsePatternInitial)
                    {QueueStarts=input.QueueStarts, PinnedAssignments=pinned};
                report = Precheck.Check(request, cancellationToken);
                if (report is not null)
                    expansion = rotation ?? new(demand.Slots.Select(slot => EngineContext.Cell(slot, null)).ToArray(), positions, []);
                else
                {
                    var outcome = solver.Solve(request, cancellationToken);
                    if(outcome.Kind is not (SolveKind.Found or SolveKind.Cancelled)&&request.QueueStarts.Count>0)
                    {
                        request=request with {AllowQueueStartChanges=true};
                        outcome=solver.Solve(request,cancellationToken);
                    }
                    trace = outcome.Trace;
                    if (outcome.Kind == SolveKind.Cancelled) return new(GenerationStatus.CANCELLED, null, null, [], null, null, trace);
                    var ending = PatternCompletion.EndPositions(outcome.Cells,ctx);
                    expansion = rotation is not null&&outcome.Kind!=SolveKind.Found ? rotation : new(outcome.Cells,ending,[]);
                    if (outcome.Kind != SolveKind.Found) report = Diagnoser.Explain(request, outcome, solver, cancellationToken);
                }
            }
            cancellationToken.ThrowIfCancellationRequested();
            var turns=QueueExpander.Recalculate(expansion.Cells,ctx,expansion.EndPositions,cancellationToken,
                prioritize:settings.Mode==ScheduleMode.Fairness||settings.AdjustmentEnabled);
            expansion=turns with {Blocked=expansion.Blocked};
            var view = new RosterView(expansion.Cells); var evaluation = RosterEvaluator.Evaluate(view, ctx);
            var notes = evaluation.Notes.Concat((recovery.Notes ?? []).Select(n => new EvaluationNote("QUEUE_MEMBERSHIP_CHANGE", n.MessageKo, null))).ToList();
            if (settings.Mode == ScheduleMode.Fairness && report is null && evaluation.Violations.Any(v => v.Kind is RuleKind.Fairness or RuleKind.DayBalance))
                notes.Add(new("BUDGET", "탐색 한도 안에서 공평 목표를 달성하지 못했습니다. 불가능이 증명된 것은 아닙니다.", null));
            notes.AddRange((expansion.Blocked ?? []).Select(v => new EvaluationNote(v.RuleId, v.MessageKo, v.Dates.FirstOrDefault())));
            var year = DayResolver.MonthStart(input.YearMonth).Year;
            if (!DutySetter.Domain.Holidays.HolidayCatalog.Covers(year))
                notes.Add(new("HOLIDAY_DATA_MISSING", DutySetter.Domain.Holidays.KoreanHolidayCalculator.Supports(year)
                    ? "선거일과 임시공휴일은 휴일 관리에서 직접 추가하세요."
                    : "공휴일 자동 계산 범위 밖입니다. 휴일 관리에서 직접 추가하세요.", null));
            if (settings.Carry == CarryMode.Equalize && (input.History ?? []).Any() && (!openingLedger.Any(l => groups.Any(g => g.GroupId == l.GroupId)) || openingLedger.Any(l => l.LedgerStartMonth == input.YearMonth && groups.Any(g => g.GroupId == l.GroupId)))) notes.Add(new("LEDGER_RESTART", "새 공평 집단 장부를 시작합니다. 이전 장부는 과거 확정본에 보존됩니다.", null));
            evaluation = evaluation with { Notes = notes };
            var baselineDemand = settings.Mode == ScheduleMode.Sequential ? new Demand(view.Shifts.Select((c, i) => new DemandSlot(c.Date, c.TrackId, c.ShiftTypeId!, i)).ToArray()) : demand;
            var baselines = BalanceLedger.Close(ctx, view, baselineDemand);
            var snapshot = new RosterSnapshot(settings, positions, openingLedger, seed, evaluation.History);
            var output = new OutputOptions(settings.Output.Layout, settings.Output.Paper, settings.Output.Orientation, null, new SortedDictionary<string, string>(StringComparer.Ordinal));
            var draft = new DraftRoster(input.YearMonth, view.Cells, snapshot, expansion.EndPositions, baselines, expansion.Events, output);
            var hard = evaluation.Violations.Any(v => v.Severity == Severity.Required);
            var gaps = view.Cells.Any(c => c.State == CellState.Unfilled);
            var status = report is not null ? GenerationStatus.INFEASIBLE : settings.Mode == ScheduleMode.Sequential && (hard || gaps) ? GenerationStatus.PATTERN_CONFLICT
                : settings.Mode == ScheduleMode.Fairness && (hard || gaps && settings.Rules.Any(r => r.Enabled && r.Kind == RuleKind.DailyStaffing && r.Severity == Severity.Required)) ? GenerationStatus.INFEASIBLE
                : evaluation.Violations.Count > 0 || gaps ? GenerationStatus.OK_WITH_WARNINGS : GenerationStatus.OK;
            if (status == GenerationStatus.PATTERN_CONFLICT)
            {
                var blocked = expansion.Blocked ?? [];
                var shortages = view.Cells.Where(c => c.State == CellState.Unfilled).ToArray();
                var firstGap = shortages.FirstOrDefault();
                int? required = firstGap is null ? null : ctx.Days.First(d => d.Date == firstGap.Date).Tracks.SelectMany(t => t.Demand).Where(d => d.TrackId == firstGap.TrackId).Sum(d => d.Required);
                int? possible = firstGap is null ? null : view.ForDate(firstGap.Date).Count(c => c.TrackId == firstGap.TrackId);
                report = new(Confidence.PATTERN_CONFLICT, evaluation.Violations.Where(v => v.Severity == Severity.Required).Concat(blocked).Select(v => v.RuleId).Distinct().Order(StringComparer.Ordinal).ToArray(), evaluation.Violations.SelectMany(v => v.Dates).Concat(shortages.Select(c => c.Date)).Distinct().Order().ToArray(), [], new(required, possible, firstGap is null ? "순번/패턴 전개 결과이며 전체 불가능 증명이 아닙니다." : $"[{firstGap.Date}/{firstGap.TrackId}]: 필요 {required}명, 가능한 사람 {possible}명입니다."), null,
                    $"설정한 순번/패턴을 적용하면 필수 규칙 {evaluation.Violations.Count(v => v.Severity == Severity.Required) + shortages.Length}건이 어긋납니다. 불가능이 증명된 것은 아니며 달력 수정·조정 또는 공정성 자동 배치를 사용할 수 있습니다.");
            }
            return new(status, draft, evaluation, [], null, report, trace);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        { return new(GenerationStatus.CANCELLED, null, null, [], null, null, null); }
    }
    private static StartPositions CanonicalPositions(StartPositions positions) => new(
        new SortedDictionary<string, IReadOnlyDictionary<string, TrackPosition>>(positions.Map.ToDictionary(p => p.Key,
            p => (IReadOnlyDictionary<string, TrackPosition>)new SortedDictionary<string, TrackPosition>(p.Value.ToDictionary(x => x.Key, x => x.Value), StringComparer.Ordinal)), StringComparer.Ordinal),
        new SortedDictionary<string, string>(positions.QueueNext.ToDictionary(p => p.Key, p => p.Value), StringComparer.Ordinal),
        new SortedDictionary<string, IReadOnlyList<DeferredTurn>>(positions.QueueDeferred.ToDictionary(p => p.Key, p => p.Value), StringComparer.Ordinal));

    private static int OperationalSeed(string month, Settings s, StartPositions positions)
    {
        bool leave = s.Rules.Any(r => r.Enabled && r.Kind == RuleKind.Unavailable);
        var f = s.Fairness;
        var functional = new
        {
            Month = month, s.Mode, s.Carry, s.AllowMultipleShiftsPerDay, s.MaxShiftsPerDay, s.Staffing,
            Adjustment = s.Mode == ScheduleMode.Sequential && s.AdjustmentEnabled, s.CorrectLeaveDaysNextMonth,
            Workers = s.Workers.Where(w => !w.Archived).Select(w => new { w.Id, w.DisplayOrder, w.EmploymentStart, w.EmploymentEnd, UnavailableDates = leave ? w.UnavailableDates : [] }),
            Shifts = s.ShiftTypes.Where(t => !t.Archived).Select(t => new { t.Id, Hours = f.Hours.Enabled ? t.Hours : 0, t.Start, t.End }),
            Tracks = s.Tracks.Select(t => new { t.Id, t.DayClasses, t.Form, t.Steps, t.PatternWorkerIds, t.QueueWorkerIds, t.QueueShiftTypeId, t.PeoplePerDay, t.LeaveTurnPolicy }),
            s.DayClasses, Holidays = s.Holidays.Where(h => !h.UserDeleted).Select(h => h.Date), s.DateExceptions,
            Rules = s.Rules.Where(r => r.Enabled),
            Fairness = new { Total = f.Total.Enabled ? f.Total.Tolerance : (int?)null, Weekend = f.WeekendHoliday.Enabled ? f.WeekendHoliday.Tolerance : (int?)null,
                Type = f.PerShiftType.Enabled ? f.PerShiftType.Tolerance : (int?)null, Hours = f.Hours.Enabled ? f.Hours.ToleranceMinutes : (long?)null },
            Positions = s.Mode == ScheduleMode.Sequential ? positions : new StartPositions(
                s.Rules.Any(r => r.Enabled && r.Kind is RuleKind.PatternOrder or RuleKind.PatternRunLength) ? positions.Map : EngineContext.EmptyPositions().Map,
                EngineContext.EmptyPositions().QueueNext, EngineContext.EmptyPositions().QueueDeferred)
        };
        var serialized = System.Text.Json.JsonSerializer.Serialize(functional);
        if (s.IgnoreStatutoryHolidays || s.Workers.Any(w => w.AvailableDays is not null))
            serialized += System.Text.Json.JsonSerializer.Serialize(new
            {
                Holidays = DayResolver.HolidayDates(s).Order(),
                Days = s.Workers.Where(w => !w.Archived && w.AvailableDays is not null).Select(w => new { w.Id, w.AvailableDays })
            });
        if(s.Workers.Any(w=>!w.Archived&&w.BiweeklyStart is not null))
            serialized+=System.Text.Json.JsonSerializer.Serialize(new {s.WeekStart,
                Weeks=s.Workers.Where(w=>!w.Archived&&w.BiweeklyStart is not null).Select(w=>new {w.Id,w.BiweeklyStart})});
        if(s.Workers.Any(w=>!w.Archived&&w.AvailableShiftTypeIds is not null))
            serialized+=System.Text.Json.JsonSerializer.Serialize(s.Workers.Where(w=>!w.Archived&&w.AvailableShiftTypeIds is not null)
                .Select(w=>new {w.Id,w.AvailableShiftTypeIds}));
        return unchecked((int)StableHash.Compute(serialized));
    }
}
