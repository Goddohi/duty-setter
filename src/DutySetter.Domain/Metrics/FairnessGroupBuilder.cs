using DutySetter.Domain.Determinism;

namespace DutySetter.Domain.Metrics;

public record FairnessGroup(string GroupId, IReadOnlyList<string> MemberWorkerIds, IReadOnlyList<DayDemand> Demand);

public static class FairnessGroupBuilder
{
    public static IReadOnlyList<FairnessGroup> Build(Settings settings, string yearMonth)
    {
        var demands = DayResolver.ResolveMonth(yearMonth, settings).SelectMany(d => d.Tracks).SelectMany(t => t.Demand)
            .Where(d => d.Required > 0).Distinct().OrderBy(d => d.TrackId, StringComparer.Ordinal).ThenBy(d => d.ShiftTypeId, StringComparer.Ordinal);
        var partitions = new Dictionary<string, (string[] Members, List<DayDemand> Demands)>(StringComparer.Ordinal);
        foreach (var d in demands)
        {
            var track = settings.Tracks.FirstOrDefault(t => t.Id == d.TrackId);
            IEnumerable<string> members = track is null ? settings.Workers.Where(w => !w.Archived).Select(w => w.Id)
                : track.Form == TrackForm.Queue ? track.QueueWorkerIds : track.PatternWorkerIds;
            foreach (var restriction in settings.Rules.Where(r => r.Enabled && r.Severity == Severity.Required).Select(r => r.Params).OfType<AllowedWorkersParams>().Where(p => p.ShiftTypeId == d.ShiftTypeId))
                members = members.Intersect(restriction.WorkerIds, StringComparer.Ordinal);
            var ids = members.Where(id => settings.Workers.Any(w => w.Id == id && !w.Archived)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
            var key = string.Join('|', ids);
            if (!partitions.TryGetValue(key, out var group)) group = (ids, []);
            group.Demands.Add(d); partitions[key] = group;
        }
        return partitions.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => new FairnessGroup(StableHash.Hex(p.Key), p.Value.Members, p.Value.Demands.Distinct().ToArray())).ToArray();
    }
    public static IReadOnlyList<string> ComparableMembers(FairnessGroup group, EvaluationContext ctx) => group.MemberWorkerIds.Where(id =>
    {
        var worker = ctx.Settings.Workers.First(w => w.Id == id);
        return ctx.Days.Any(day => EmploymentPeriod.Contains(worker, day.Date) && worker.CanWorkOn(day.Date,ctx.Settings.WeekStart) &&
            day.Tracks.SelectMany(t => t.Demand).Any(d => d.Required > 0 && group.Demand.Any(x => x.TrackId == d.TrackId && x.ShiftTypeId == d.ShiftTypeId)));
    }).ToArray();
}
