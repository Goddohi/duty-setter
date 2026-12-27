namespace DutySetter.Domain.Calendar;

public static class EmploymentPeriod
{
    public static bool Contains(Worker worker, DateOnly shiftStartDate) =>
        (worker.EmploymentStart is null || worker.EmploymentStart <= shiftStartDate)
        && (worker.EmploymentEnd is null || worker.EmploymentEnd >= shiftStartDate);

    public static bool Overlaps(Worker worker,DateOnly first,DateOnly last) =>
        (worker.EmploymentStart is null||worker.EmploymentStart<=last)&&
        (worker.EmploymentEnd is null||worker.EmploymentEnd>=first);

    // Only employment changes the carried cursor. Leave, weekday and shift restrictions
    // must still reach the daily expander so that it can record and repay deferred turns.
    public static string? QueueStart(Settings settings, PatternTrack track, DateOnly first, string? cursor,
        IReadOnlyList<string>? previousOrder = null)
    {
        var ids = track.QueueWorkerIds;
        if (ids.Count == 0) return null;
        var last = first.AddMonths(1).AddDays(-1);
        var people = settings.Workers.Where(w => !w.Archived && ids.Contains(w.Id) && Overlaps(w, first, last))
            .ToDictionary(w => w.Id, StringComparer.Ordinal);
        if (people.Count == 0) return null;
        if (cursor is not null && !ids.Contains(cursor) && previousOrder is { Count: > 0 })
        {
            int at = previousOrder.ToList().IndexOf(cursor);
            cursor = Enumerable.Range(1, previousOrder.Count)
                .Select(i => previousOrder[(at + i) % previousOrder.Count]).FirstOrDefault(ids.Contains);
        }
        int start = cursor is null ? 0 : Math.Max(0, ids.ToList().IndexOf(cursor));
        var order = ids.Skip(start).Concat(ids.Take(start)).Where(people.ContainsKey).ToArray();
        if (people.Values.All(w => Contains(w, first) && Contains(w, last)) && !SharedSeats.Enabled(settings))
            return order[0];

        var holidays = DayResolver.HolidayDates(settings);
        bool scheduled = false;
        for (var date = first; date <= last; date = date.AddDays(1))
        {
            if (!DayResolver.Resolve(date, settings, holidays).Tracks.Any(t => t.TrackId == track.Id)) continue;
            scheduled = true;
            foreach (var id in order)
            {
                if (!Contains(people[id], date)) continue;
                var partner = SharedSeats.Partner(settings, date, id);
                if (partner is null || people.TryGetValue(partner, out var other) && Contains(other, date)) return id;
            }
        }
        // A month with no demand does not consume a turn.
        return scheduled ? null : order[0];
    }

    public static bool ShowInSummary(Worker worker,DateOnly first,DateOnly last,bool assigned) =>
        assigned||!worker.Archived&&Overlaps(worker,first,last);
}
