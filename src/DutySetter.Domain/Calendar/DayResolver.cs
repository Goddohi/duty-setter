namespace DutySetter.Domain.Calendar;

public static class DayResolver
{
    public static IReadOnlySet<DateOnly> HolidayDates(Settings settings) => settings.Holidays
        .Where(h => !h.UserDeleted && (!settings.IgnoreStatutoryHolidays || h.Source != HolidaySource.Statutory))
        .Select(h => h.Date).ToHashSet();

    public static DateOnly MonthStart(string yearMonth) => DateOnly.ParseExact(yearMonth + "-01", "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    public static IReadOnlyList<ResolvedDay> ResolveMonth(string yearMonth, Settings settings)
    {
        var first = MonthStart(yearMonth);
        var holidays = HolidayDates(settings);
        return Enumerable.Range(0, DateTime.DaysInMonth(first.Year, first.Month)).Select(i => Resolve(first.AddDays(i), settings, holidays)).ToArray();
    }

    public static ResolvedDay Resolve(DateOnly date, Settings settings)
    {
        return Resolve(date, settings, HolidayDates(settings));
    }

    public static ResolvedDay Resolve(DateOnly date, Settings settings, IReadOnlySet<DateOnly> holidays)
    {
        var actual = DayClassifier.Classify(date, holidays);
        var exception = settings.DateExceptions.SingleOrDefault(e => e.Date == date);
        if(settings.IgnoreStatutoryHolidays&&exception is not null&&IsStatutoryCheckboxException(settings,exception))
            exception=null;
        if (exception?.Kind == DateExceptionKind.Off)
            return new(date, actual, false, [], exception);
        var working = exception?.Kind == DateExceptionKind.Work || settings.DayClasses.Any(c => c.Class == actual && c.Working);
        if (!working) return new(date, actual, false, [], exception);
        var tracks = exception is null ? settings.Tracks.Where(t => t.DayClasses.Contains(actual))
            : settings.Tracks.Where(t => exception.TrackIds.Contains(t.Id));
        var result = new List<ResolvedTrackDay>();
        foreach (var track in tracks)
        {
            var demand = DefaultsFor(track, actual, settings).ToArray();
            var overrides = exception?.Demand.Where(d => d.TrackId == track.Id).ToArray() ?? [];
            demand = demand.Where(d => !overrides.Any(o => o.ShiftTypeId == d.ShiftTypeId)).Concat(overrides).ToArray();
            // A zero-demand track is stopped: no assignments and no pointer advancement.
            if (demand.Any(d => d.Required > 0)) result.Add(new(track.Id, demand));
        }
        if (settings.Tracks.Count == 0)
        {
            var demand = DefaultsFor(null, actual, settings).ToArray();
            var overrides = exception?.Demand.Where(d => d.TrackId is null).ToArray() ?? [];
            demand = demand.Where(d => !overrides.Any(o => o.ShiftTypeId == d.ShiftTypeId)).Concat(overrides).ToArray();
            if (demand.Any(d => d.Required > 0)) result.Add(new(string.Empty, demand));
        }
        return new(date, actual, true, result, exception);
    }

    public static bool IsStatutoryCheckboxException(Settings settings,DateException exception)
    {
        if(exception.Kind!=DateExceptionKind.Work||exception.Demand.Count!=0||
            !settings.Holidays.Any(h=>h.Date==exception.Date&&h.Source==HolidaySource.Statutory))return false;
        if(exception.FromHolidayCheckbox)return true;
        // Older checkbox edits had no origin field. They always selected every
        // weekday track, carried no demand and accompanied a disabled holiday.
        return settings.Holidays.Any(h=>h.Date==exception.Date&&h.UserDeleted&&h.UserModified)&&
            settings.Tracks.Where(t=>t.DayClasses.Contains(DayClass.Weekday)).Select(t=>t.Id).ToHashSet().SetEquals(exception.TrackIds);
    }

    private static IEnumerable<DayDemand> DefaultsFor(PatternTrack? track, DayClass dayClass, Settings settings)
    {
        if (track?.Form == TrackForm.Queue)
            return track.QueueShiftTypeId is null ? [] : [new(track.Id, track.QueueShiftTypeId, track.PeoplePerDay)];
        var staffing = settings.Rules.FirstOrDefault(r => r.Enabled && r.Kind == RuleKind.DailyStaffing)?.Params as DailyStaffingParams;
        if (staffing is not null)
            return staffing.Demands.Where(d => d.Class == dayClass && d.TrackId == track?.Id).Select(d => new DayDemand(d.TrackId, d.ShiftTypeId, d.Required));
        var ids = track is null ? settings.ShiftTypes.Where(s => !s.Archived).Select(s => s.Id)
            : track.Steps.Where(s => s.ShiftTypeId is not null).Select(s => s.ShiftTypeId!).Distinct(StringComparer.Ordinal);
        return ids.Select(id => new DayDemand(track?.Id, id, 1));
    }
}

public record ResolvedTrackDay(string TrackId, IReadOnlyList<DayDemand> Demand);

public record ResolvedDay(DateOnly Date, DayClass ActualClass, bool Working,
                   IReadOnlyList<ResolvedTrackDay> Tracks, DateException? Exception);
