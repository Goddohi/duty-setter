namespace DutySetter.Domain.Metrics;

public sealed record WorkerMetrics(string WorkerId, int TotalShifts, int WorkDays, int WeekendHoliday, IReadOnlyDictionary<string, int> PerShift, decimal Hours);

public static class FairnessMetrics
{
    public static IReadOnlyList<WorkerMetrics> Calculate(RosterView roster, EvaluationContext ctx, FairnessGroup group, bool cumulative = false) =>
        FairnessGroupBuilder.ComparableMembers(group, ctx).Select(id =>
        {
            var cells = roster.ForWorker(id).Where(c => group.Demand.Any(d => d.TrackId == c.TrackId && d.ShiftTypeId == c.ShiftTypeId)).ToArray();
            var baseline = cumulative ? ctx.Ledger.FirstOrDefault(l => l.GroupId == group.GroupId)?.Baselines.FirstOrDefault(b => b.WorkerId == id) : null;
            var perShift = ctx.Settings.ShiftTypes.ToDictionary(t => t.Id, t => cells.Count(c => c.ShiftTypeId == t.Id) + (baseline?.PerShift.GetValueOrDefault(t.Id) ?? 0), StringComparer.Ordinal);
            return new WorkerMetrics(id, cells.Length + (baseline?.TotalShifts ?? 0), cells.Select(c => c.Date).Distinct().Count() + (baseline?.WorkDays ?? 0),
                cells.Count(c => DayClassifier.Classify(c.Date, ctx.Holidays) != DayClass.Weekday) + (baseline?.WeekendHoliday ?? 0), perShift,
                cells.Sum(c => ctx.Settings.ShiftTypes.First(t => t.Id == c.ShiftTypeId).Hours) + (baseline?.Hours ?? 0));
        }).ToArray();
}
