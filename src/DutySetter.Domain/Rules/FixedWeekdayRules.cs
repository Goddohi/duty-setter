namespace DutySetter.Domain.Rules;

public static class FixedWeekdayRules
{
    public sealed record Conflict(PatternTrack Track,DayOfWeek Day,DayClass Class,int Capacity,IReadOnlyList<RuleConfig> Rules);

    public static DayClass RegularClass(DayOfWeek day) => day switch
    {
        DayOfWeek.Saturday=>DayClass.Saturday,DayOfWeek.Sunday=>DayClass.Sunday,_=>DayClass.Weekday
    };

    public static IReadOnlyList<FixedWeekdayParams> ForDay(Settings settings,string track,DateOnly date,DayClass dayClass) =>
        Active(settings).Select(rule=>(FixedWeekdayParams)rule.Params)
            .Where(rule=>rule.TrackId==track&&rule.Days.Contains(date.DayOfWeek)&&InClass(rule,dayClass))
            .OrderBy(rule=>settings.Workers.FirstOrDefault(w=>w.Id==rule.WorkerId)?.DisplayOrder??int.MaxValue)
            .ThenBy(rule=>rule.WorkerId,StringComparer.Ordinal).ToArray();

    public static IEnumerable<Conflict> CapacityConflicts(Settings settings)
    {
        var rules=Active(settings).ToLookup(rule=>((FixedWeekdayParams)rule.Params).TrackId);
        if(rules.Count==0)yield break;
        // A fixed pair is one seat only during its shared relationship. Between
        // relationship boundaries a representative occurrence has the same units.
        var boundaries=new SortedSet<int>{0,DateOnly.MaxValue.DayNumber+1};
        foreach(var p in settings.Rules.Where(r=>r.Enabled).Select(r=>r.Params).OfType<WorkRelationParams>()
                    .Where(p=>p.SharedSlot&&p.Relation==RelationKind.Together))
        {
            if(p.From is { } from)boundaries.Add(from.DayNumber);
            if(p.To is { } to)boundaries.Add(to.DayNumber+1);
        }
        var segments=boundaries.Zip(boundaries.Skip(1)).ToArray();
        var holidays=DayResolver.HolidayDates(settings);
        foreach(var track in settings.Tracks.Where(t=>t.Form==TrackForm.Queue&&rules.Contains(t.Id)))
        {
            var relevant=rules[track.Id].ToArray();
            foreach(var day in Enum.GetValues<DayOfWeek>())
            {
                var dates=segments.Select(segment=>
                {
                    var first=DateOnly.FromDayNumber(segment.First);
                    int occurrence=segment.First+(7+(int)day-(int)first.DayOfWeek)%7;
                    return occurrence<segment.Second?(DateOnly?)DateOnly.FromDayNumber(occurrence):null;
                }).OfType<DateOnly>().ToArray();
                foreach(var dayClass in track.DayClasses.Where(c=>c==DayClass.Holiday||c==RegularClass(day)))
                    if(Check(day,dayClass,track.PeoplePerDay,dates) is { } conflict)yield return conflict;
            }
            foreach(var exception in settings.DateExceptions.Where(e=>e.Kind==DateExceptionKind.Work&&e.TrackIds.Contains(track.Id)))
            {
                if(settings.IgnoreStatutoryHolidays&&DayResolver.IsStatutoryCheckboxException(settings,exception))continue;
                var dayClass=DayClassifier.Classify(exception.Date,holidays);
                var demand=exception.Demand.FirstOrDefault(d=>d.TrackId==track.Id&&d.ShiftTypeId==track.QueueShiftTypeId)?.Required??track.PeoplePerDay;
                if(Check(exception.Date.DayOfWeek,dayClass,demand,[exception.Date]) is { } conflict)yield return conflict;
            }

            Conflict? Check(DayOfWeek day,DayClass dayClass,int capacity,IReadOnlyList<DateOnly> dates)
            {
                if(capacity<=0)return null;
                var onDay=relevant.Where(r=>r.Params is FixedWeekdayParams p&&p.Days.Contains(day)&&InClass(p,dayClass)).ToArray();
                if(onDay.Length<=capacity)return null;
                var ids=onDay.Select(r=>((FixedWeekdayParams)r.Params).WorkerId).Distinct(StringComparer.Ordinal).ToArray();
                return dates.Any(date=>SharedSeats.Units(settings,date,ids).Count>capacity)?new(track,day,dayClass,capacity,onDay):null;
            }
        }
    }

    private static IEnumerable<RuleConfig> Active(Settings settings)=>settings.Rules.Where(r=>r.Enabled&&r.Params is FixedWeekdayParams);
    private static bool InClass(FixedWeekdayParams rule,DayClass dayClass)=>rule.DayClasses is null||rule.DayClasses.Contains(dayClass);
}
