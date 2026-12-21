using DutySetter.Domain.Validation;

namespace DutySetter.Engine;

public static class EngineContext
{
    public static StartPositions EmptyPositions() => new(new SortedDictionary<string, IReadOnlyDictionary<string, TrackPosition>>(StringComparer.Ordinal),
        new SortedDictionary<string, string>(StringComparer.Ordinal), new SortedDictionary<string, IReadOnlyList<DeferredTurn>>(StringComparer.Ordinal));
    public static EvaluationContext Create(GenerateInput input, Settings settings, StartPositions positions, IReadOnlyList<FairnessGroupLedger> ledger) =>
        new(input.YearMonth, settings, DayResolver.HolidayDates(settings),
            DayResolver.ResolveMonth(input.YearMonth, settings), positions, (input.History ?? []).OrderBy(h => h.YearMonth, StringComparer.Ordinal).ToArray(), ledger, FairnessGroupBuilder.Build(settings, input.YearMonth));
    public static Demand Demand(EvaluationContext ctx) => new(ctx.Days.SelectMany(d => d.Tracks.SelectMany(t => t.Demand.SelectMany(q =>
        Enumerable.Range(0, q.Required).Select(i => new DemandSlot(d.Date, q.TrackId, q.ShiftTypeId, i))))).ToArray());
    public static IReadOnlyList<Worker> Members(Settings settings, DemandSlot slot)
    {
        var track = settings.Tracks.FirstOrDefault(t => t.Id == slot.TrackId);
        if (track?.Form == TrackForm.Pattern && track.Steps.All(s => s.ShiftTypeId is null)) return [];
        var ids = track is null ? settings.Workers.Select(w => w.Id) : track.Form == TrackForm.Queue ? track.QueueWorkerIds : track.PatternWorkerIds;
        return settings.Workers.Where(w => ids.Contains(w.Id) && !w.Archived && EmploymentPeriod.Contains(w, slot.Date))
            .OrderBy(w => w.DisplayOrder).ThenBy(w => w.Id, StringComparer.Ordinal).ToArray();
    }
    public static bool EligibleForShift(Settings settings,Worker worker,DateOnly date,string shiftId,IReadOnlySet<string>? active=null,bool ignoreWeekday=false) =>
        !worker.Archived&&EmploymentPeriod.Contains(worker,date)&&(ignoreWeekday||worker.CanWorkOn(date,settings.WeekStart))&&!settings.Rules.Any(rule=>
            rule.Enabled&&rule.Severity==Severity.Required&&(active is null||active.Contains(rule.RuleId))&&
            rule.Params is AllowedWorkersParams list&&list.ShiftTypeId==shiftId&&!list.WorkerIds.Contains(worker.Id));

    public static bool Available(Settings settings, Worker worker, DemandSlot slot, IReadOnlySet<string>? active = null) =>
        EligibleForShift(settings,worker,slot.Date,slot.ShiftTypeId,active)&&
        (!worker.UnavailableDates.Contains(slot.Date)||!settings.Rules.Any(rule=>
            rule.Enabled&&rule.Severity==Severity.Required&&rule.Kind==RuleKind.Unavailable&&(active is null||active.Contains(rule.RuleId))));
    public static Settings ActiveSettings(Settings s, IReadOnlySet<string> active) => s with
    { Rules = s.Rules.Select(r => r with { Enabled = r.Enabled && (r.Severity != Severity.Required || active.Contains(r.RuleId)) }).ToArray() };
    public static RosterCell Cell(DemandSlot slot, string? worker, CellOrigin origin = CellOrigin.Generated) =>
        new(slot.Date, worker, slot.ShiftTypeId, slot.TrackId, worker is null ? CellState.Unfilled : CellState.Shift, origin);
    public static bool CanAdd(IEnumerable<RosterCell> cells, RosterCell candidate, EvaluationContext ctx) =>
        new StructuralChecks().CanAssign(new PartialRoster(cells), new(candidate.Date, candidate.WorkerId!, candidate.ShiftTypeId!, candidate.TrackId), ctx).Allowed;
    public static bool HardSafe(RosterView before, RosterMove move, EvaluationContext ctx) =>
        !new StructuralChecks().CheckMove(before, move, ctx).ByRuleId.Any(p => p.Value > 0) && ctx.Settings.Rules
            .Where(r => r.Enabled && r.Severity == Severity.Required).All(r => RosterEvaluator.CreateRule(r).CheckMove(before, move, ctx).ByRuleId.Values.All(v => v <= 0));
    public static string Month(DateOnly date) => date.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture);
}
