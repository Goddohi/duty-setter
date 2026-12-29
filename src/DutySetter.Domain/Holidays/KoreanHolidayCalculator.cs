using System.Globalization;

namespace DutySetter.Domain.Holidays;

public static class KoreanHolidayCalculator
{
    // MaxSupportedDateTime is in February of the next Gregorian year.
    private static readonly int FirstYear = new KoreanLunisolarCalendar().MinSupportedDateTime.Year;
    private static readonly int LastYear = new KoreanLunisolarCalendar().MaxSupportedDateTime.Year - 1;
    public static bool Supports(int year) => year >= FirstYear && year <= LastYear;

    private enum Substitute { None, Sunday, Weekend }
    private sealed record Occasion(string Name, string Group, Substitute Rule);

    public static IReadOnlyList<HolidayEntry> Calculate(int year, int month)
    {
        if (month is < 1 or > 12) throw new ArgumentOutOfRangeException(nameof(month));
        return CalculateYear(year).Where(h => h.Date.Month == month).ToArray();
    }

    private static IReadOnlyList<HolidayEntry> CalculateYear(int year)
    {
        if (!Supports(year)) return [];
        var lunar = new KoreanLunisolarCalendar();
        int leap = lunar.GetLeapMonth(year);
        DateOnly Lunar(int m, int day) => DateOnly.FromDateTime(lunar.ToDateTime(year,
            leap != 0 && leap <= m ? m + 1 : m, day, 0, 0, 0, 0));

        var dates = new SortedDictionary<DateOnly,List<Occasion>>();
        void Add(DateOnly date, string name, Substitute rule = Substitute.None, string? group = null)
        {
            if (!dates.TryGetValue(date, out var list)) dates[date] = list = [];
            list.Add(new(name, group ?? name, rule));
        }
        void Festival(DateOnly center, string name)
        {
            for (int offset = -1; offset <= 1; offset++)
                Add(center.AddDays(offset), offset == 0 ? name : name + " 연휴",
                    year >= 2014 ? Substitute.Sunday : Substitute.None, name);
        }
        void National(int m, int d, string name)
        {
            var date = new DateOnly(year,m,d);
            Add(date, name, date >= new DateOnly(2021,8,4) ? Substitute.Weekend : Substitute.None);
        }

        Add(new(year,1,1), "신정");
        National(3,1,"삼일절");
        if (year >= 2026) Add(new(year,5,1), "노동절", Substitute.Weekend);
        Add(new(year,5,5), "어린이날", year >= 2014 ? Substitute.Weekend : Substitute.None);
        Add(new(year,6,6), "현충일");
        if (year >= 2026) National(7,17,"제헌절");
        National(8,15,"광복절");
        National(10,3,"개천절");
        National(10,9,"한글날");
        var religious = year >= 2023 ? Substitute.Weekend : Substitute.None;
        Add(new(year,12,25), "성탄절", religious);
        Festival(Lunar(1,1), "설날");
        Add(Lunar(4,8), "부처님오신날", religious);
        Festival(Lunar(8,15), "추석");

        // Resolve overlaps once per original date, before filtering by Gregorian month.
        foreach (var (date, holidays) in dates.ToArray())
        {
            var names = holidays.Where(h => h.Rule != Substitute.None && (date.DayOfWeek switch
            {
                DayOfWeek.Sunday => true,
                DayOfWeek.Saturday => h.Rule == Substitute.Weekend,
                _ => holidays.Count > 1
            })).Select(h => h.Group).ToArray();
            if (names.Length == 0) continue;
            var next = date.AddDays(1);
            while (dates.ContainsKey(next) || next.DayOfWeek == DayOfWeek.Sunday ||
                   (next.DayOfWeek == DayOfWeek.Saturday && next >= new DateOnly(2021,8,4)))
                next = next.AddDays(1);
            Add(next, $"대체공휴일({string.Join("·",names)})");
        }
        return dates.Select(p =>
            new HolidayEntry(p.Key, p.Value[0].Name, HolidaySource.Statutory,
                p.Value.Skip(1).Select(h => h.Name).ToArray(), false, false)).ToArray();
    }

    public static Settings FillMonth(Settings settings, int year, int month) =>
        AddMissing(settings, Calculate(year, month));

    public static Settings FillYear(Settings settings, int year, IReadOnlySet<int> confirmedMonths) =>
        AddMissing(settings, CalculateYear(year).Where(h => !confirmedMonths.Contains(h.Date.Month)));

    // The built-in catalog may include days (e.g. elections) that cannot be calculated.
    public static IEnumerable<HolidayEntry> DefaultsForYear(int year) =>
        HolidayCatalog.BuiltIn().Where(h => h.Date.Year == year).Concat(CalculateYear(year)).DistinctBy(h => h.Date);

    // Only the explicit year-fill dialog can accept this preview.
    public static Settings RestoreRemovedForYear(Settings settings, int year, IReadOnlySet<int> confirmedMonths)
    {
        if (settings.RemovedHolidayDates is not { Count: > 0 } removed || !Supports(year)) return settings;
        var eligible = removed.Where(d => d.Year == year && !confirmedMonths.Contains(d.Month)).ToHashSet();
        if (eligible.Count == 0) return settings;
        var candidates = DefaultsForYear(year).Where(h => eligible.Contains(h.Date));
        return AddMissing(settings, candidates, restoreRemoved: true);
    }

    private static Settings AddMissing(Settings settings, IEnumerable<HolidayEntry> candidates, bool restoreRemoved = false)
    {
        var occupied = settings.Holidays.Select(h => h.Date)
            .Concat(settings.DateExceptions.Select(e => e.Date)).ToHashSet();
        if (!restoreRemoved) occupied.UnionWith(settings.RemovedHolidayDates ?? []);
        var missing = candidates.Where(h => !occupied.Contains(h.Date)).ToArray();
        if (missing.Length == 0) return settings;
        var removed = settings.RemovedHolidayDates;
        if (restoreRemoved && removed is not null)
            removed = removed.Except(missing.Select(h => h.Date)).ToArray();
        return settings with
        {
            Holidays = settings.Holidays.Concat(missing).OrderBy(h => h.Date).ToArray(),
            RemovedHolidayDates = removed
        };
    }
}
