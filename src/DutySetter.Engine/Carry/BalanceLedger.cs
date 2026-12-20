namespace DutySetter.Engine.Carry;

public static class BalanceLedger
{
    public static IReadOnlyList<FairnessGroupLedger> Opening(GenerateInput input, IReadOnlyList<FairnessGroup> groups)
    {
        if (input.Settings.Carry != CarryMode.Equalize) return [];
        var previousMonth = EngineContext.Month(DayResolver.MonthStart(input.YearMonth).AddMonths(-1));
        var previous = input.History?.FirstOrDefault(h => h.YearMonth == previousMonth);
        if (previous?.Snapshot.Settings.Carry != CarryMode.Equalize) return [];
        var ledgers = previous.Baselines.ToList();
        var previousGroups = FairnessGroupBuilder.Build(previous.Snapshot.Settings, previous.YearMonth);
        foreach (var g in groups.Where(g => !ledgers.Any(l => l.GroupId == g.GroupId)))
        {
            // Follow the demand that changed membership, never an unrelated group sharing a person.
            // When demands join, each predecessor ledger contributes once; enumeration order is irrelevant.
            var sourceIds = previousGroups.Where(p => p.Demand.Any(d => g.Demand.Any(n => n.TrackId == d.TrackId && n.ShiftTypeId == d.ShiftTypeId)))
                .Select(p => p.GroupId).ToHashSet(StringComparer.Ordinal);
            var old = previous.Baselines.Where(l => sourceIds.Contains(l.GroupId)).SelectMany(l => l.Baselines)
                .Where(b => g.MemberWorkerIds.Contains(b.WorkerId)).GroupBy(b => b.WorkerId, StringComparer.Ordinal)
                .Select(b => new FairnessBaseline(b.Key, b.Sum(x => x.TotalShifts), b.Sum(x => x.WorkDays), b.Sum(x => x.WeekendHoliday),
                    input.Settings.ShiftTypes.ToDictionary(t => t.Id, t => b.Sum(x => x.PerShift.GetValueOrDefault(t.Id)), StringComparer.Ordinal), b.Sum(x => x.Hours), b.Sum(x => x.LeaveCredit)))
                .OrderBy(b => b.WorkerId, StringComparer.Ordinal).ToArray();
            FairnessBaseline Minimum(string id) => new(id, old.Select(b => b.TotalShifts).DefaultIfEmpty(0).Min(), old.Select(b => b.WorkDays).DefaultIfEmpty(0).Min(), old.Select(b => b.WeekendHoliday).DefaultIfEmpty(0).Min(),
                input.Settings.ShiftTypes.ToDictionary(t => t.Id, t => old.Select(b => b.PerShift.GetValueOrDefault(t.Id)).DefaultIfEmpty(0).Min(), StringComparer.Ordinal), old.Select(b => b.Hours).DefaultIfEmpty(0).Min(), 0);
            ledgers.Add(new(g.GroupId, g.MemberWorkerIds, input.YearMonth, g.MemberWorkerIds.Select(id => old.FirstOrDefault(b => b.WorkerId == id) ?? Minimum(id)).ToArray()));
        }
        // A future hire can already belong to the structural group while having no earlier monthly opportunity.
        // Close omits non-comparable people; initialize them when they first become comparable, without back debt.
        var current = EngineContext.Create(input, input.Settings, input.Positions ?? EngineContext.EmptyPositions(), ledgers);
        foreach (var group in groups)
        {
            int index = ledgers.FindIndex(l => l.GroupId == group.GroupId); var ledger = ledgers[index];
            var missing = FairnessGroupBuilder.ComparableMembers(group, current).Where(id => !ledger.Baselines.Any(b => b.WorkerId == id)).ToArray();
            if (missing.Length == 0) continue;
            var old = ledger.Baselines;
            var added = missing.Select(id => new FairnessBaseline(id, old.Select(b => b.TotalShifts).DefaultIfEmpty(0).Min(), old.Select(b => b.WorkDays).DefaultIfEmpty(0).Min(), old.Select(b => b.WeekendHoliday).DefaultIfEmpty(0).Min(),
                input.Settings.ShiftTypes.ToDictionary(t => t.Id, t => old.Select(b => b.PerShift.GetValueOrDefault(t.Id)).DefaultIfEmpty(0).Min(), StringComparer.Ordinal), old.Select(b => b.Hours).DefaultIfEmpty(0).Min(), 0));
            ledgers[index] = ledger with { Baselines = old.Concat(added).OrderBy(b => b.WorkerId, StringComparer.Ordinal).ToArray() };
        }
        return ledgers;
    }
    public static Quotas Allocate(EvaluationContext ctx, Demand demand, bool capAvailability = true)
    {
        var result = new SortedDictionary<string, IReadOnlyDictionary<string, int>>(StringComparer.Ordinal);
        foreach (var group in ctx.FairnessGroups)
        {
            var members = FairnessGroupBuilder.ComparableMembers(group, ctx);
            var slots = demand.Slots.Where(s => group.Demand.Any(d => d.TrackId == s.TrackId && d.ShiftTypeId == s.ShiftTypeId)).ToArray();
            var opening = ctx.Ledger.FirstOrDefault(l => l.GroupId == group.GroupId);
            var counts = members.ToDictionary(id => id, id => opening?.Baselines.FirstOrDefault(b => b.WorkerId == id) is { } b ? b.TotalShifts + (ctx.Settings.CorrectLeaveDaysNextMonth ? 0 : b.LeaveCredit) : 0, StringComparer.Ordinal);
            var caps = members.ToDictionary(id => id, id => Capacity(ctx, slots, id, capAvailability), StringComparer.Ordinal);
            var quotas = members.ToDictionary(id => id, _ => 0, StringComparer.Ordinal); var remaining = members.ToList(); int left = slots.Length;
            while (remaining.Count > 0)
            {
                var total = remaining.Sum(id => counts[id]) + left; int floor = total / remaining.Count; int extra = total % remaining.Count;
                var order = remaining.OrderBy(id => counts[id]).ThenBy(id => ctx.Settings.Workers.First(w => w.Id == id).DisplayOrder).ThenBy(id => id, StringComparer.Ordinal).ToArray();
                var proposed = order.Select((id, i) => (id, q: floor + (i < extra ? 1 : 0) - counts[id])).ToArray();
                var bounded = proposed.Where(p => p.q < 0 || p.q > caps[p.id]).ToArray();
                if (bounded.Length == 0) { foreach (var p in proposed) quotas[p.id] = p.q; break; }
                foreach (var p in bounded) { var q = Math.Clamp(p.q, 0, caps[p.id]); quotas[p.id] = q; left -= q; remaining.Remove(p.id); }
            }
            result[group.GroupId] = new SortedDictionary<string, int>(quotas, StringComparer.Ordinal);
        }
        return new(result);
    }
    private static int Capacity(EvaluationContext ctx, DemandSlot[] slots, string id, bool availability)
    {
        var worker = ctx.Settings.Workers.First(w => w.Id == id);
        return slots.GroupBy(s => s.Date).Sum(day => Math.Min(ctx.Settings.AllowMultipleShiftsPerDay ? ctx.Settings.MaxShiftsPerDay : 1,
            day.Where(s => EngineContext.Members(ctx.Settings, s).Any(w => w.Id == id) && (availability ? EngineContext.Available(ctx.Settings, worker, s) : EmploymentPeriod.Contains(worker, s.Date)))
            .Select(s => s.ShiftTypeId).Distinct(StringComparer.Ordinal).Count()));
    }
    public static IReadOnlyList<FairnessGroupLedger> Close(EvaluationContext ctx, RosterView roster, Demand demand)
    {
        if (ctx.Settings.Carry != CarryMode.Equalize) return [];
        var quotas = Allocate(ctx, demand, false);
        var ledgers = ctx.Ledger.Where(l => !ctx.FairnessGroups.Any(g => g.GroupId == l.GroupId)).ToList();
        foreach (var group in ctx.FairnessGroups)
        {
            var prior = ctx.Ledger.FirstOrDefault(l => l.GroupId == group.GroupId);
            var current = FairnessMetrics.Calculate(roster, ctx, group);
            var baselines = new List<FairnessBaseline>();
            foreach (var m in current)
            {
                var old = prior?.Baselines.FirstOrDefault(b => b.WorkerId == m.WorkerId);
                var worker = ctx.Settings.Workers.First(w => w.Id == m.WorkerId);
                var holidaySlots = demand.Slots.Where(s => worker.UnavailableDates.Contains(s.Date) && EmploymentPeriod.Contains(worker, s.Date) && group.Demand.Any(d => d.TrackId == s.TrackId && d.ShiftTypeId == s.ShiftTypeId)).ToArray();
                var upper = Capacity(ctx, holidaySlots, m.WorkerId, false);
                var credit = ctx.Settings.CorrectLeaveDaysNextMonth || !ctx.Settings.Rules.Any(r => r.Enabled && r.Kind == RuleKind.Unavailable && r.Severity == Severity.Required) ? 0 : Math.Min(upper, Math.Max(0, quotas.ByGroup[group.GroupId].GetValueOrDefault(m.WorkerId) - m.TotalShifts));
                baselines.Add(new(m.WorkerId, (old?.TotalShifts ?? 0) + m.TotalShifts, (old?.WorkDays ?? 0) + m.WorkDays, (old?.WeekendHoliday ?? 0) + m.WeekendHoliday,
                    new SortedDictionary<string, int>(ctx.Settings.ShiftTypes.ToDictionary(t => t.Id, t => (old?.PerShift.GetValueOrDefault(t.Id) ?? 0) + m.PerShift.GetValueOrDefault(t.Id)), StringComparer.Ordinal),
                    (old?.Hours ?? 0) + m.Hours, (old?.LeaveCredit ?? 0) + credit));
            }
            ledgers.Add(new(group.GroupId, group.MemberWorkerIds, prior?.LedgerStartMonth ?? ctx.YearMonth, baselines.OrderBy(b => b.WorkerId, StringComparer.Ordinal).ToArray()));
        }
        return ledgers.OrderBy(l => l.GroupId, StringComparer.Ordinal).ToArray();
    }
}
