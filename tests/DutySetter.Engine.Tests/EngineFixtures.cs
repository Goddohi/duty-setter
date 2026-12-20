namespace DutySetter.Engine.Tests;

internal static class EngineFixtures
{
    public static StartPositions OwnPositions => EmptyPositions with { QueueNext = new Dictionary<string, string> { [I("week")] = I("A"), [I("sat")] = I("D") } };
    public static ConfirmedRoster Confirm(DraftRoster d, IReadOnlyList<Violation>? violations = null) => new(d.YearMonth, d.Cells, d.Snapshot, d.EndPositions, d.Baselines, d.TurnEvents, violations ?? [], d.Output);
    public static string Names(DraftRoster d, int day, string? track = null) => string.Join('/', d.Cells.Where(c => c.Date.Day == day && c.State == CellState.Shift && (track is null || c.TrackId == I(track))).OrderBy(c => c.FulfillsDeferredTurn ? 0 : 1).ThenBy(c => c.WorkerId, StringComparer.Ordinal).Select(c => d.Snapshot.Settings.Workers.First(w => w.Id == c.WorkerId).Name).Order(StringComparer.Ordinal));
    public static int[] Counts(DraftRoster d, params string[] names) => names.Select(n => d.Cells.Count(c => c.WorkerId == I(n) && c.State == CellState.Shift)).ToArray();
    public static Settings January(Settings s) => s with { Holidays = [new(new(2027, 1, 1), "신정", HolidaySource.Statutory, [], false, false)] };
    public static Settings OnlyWeek(Settings s, string[]? names = null, int people = 1, string next = "A") => s with
    {
        Workers = (names ?? ["A", "B", "C", "D", "E"]).Select((n, i) => Worker(n) with { DisplayOrder = i }).ToArray(),
        Tracks = [s.Tracks[0] with { QueueWorkerIds = (names ?? ["A", "B", "C", "D", "E"]).Select(I).ToArray(), PeoplePerDay = people }],
        DayClasses = s.DayClasses.Select(d => d with { Working = d.Class == DayClass.Weekday }).ToArray()
    };
    public static Settings AllDays(Settings s) => s with { DayClasses = Enum.GetValues<DayClass>().Select(d => new DayClassConfig(d, true)).ToArray() };
    public static Settings Fair(Settings s) => s with { Mode = ScheduleMode.Fairness, Rules = s.Rules.Where(r => r.Kind != RuleKind.Fairness).Append(Rule(RuleKind.Fairness)).ToArray(), Fairness = new(new(true, 1), new(true, 1), new(true, 1), new(true, (long)(s.ShiftTypes.Max(t => t.Hours) * 60))) };
    public static Settings Staffing(Settings s, params (string Shift, int Count)[] needs) => s with
    { Rules = s.Rules.Where(r => r.Kind != RuleKind.DailyStaffing).Append(Rule(RuleKind.DailyStaffing, new DailyStaffingParams(Enum.GetValues<DayClass>().SelectMany(c => needs.Select(n => new StaffingDemand(c, null, I(n.Shift), n.Count))).ToArray()), Severity.Required)).ToArray() };
    public static Settings RestFixture() => Fair(Staffing(AllDays(Basic(3) with { Rules = [Rule(RuleKind.ShiftSpecific, new RestAfterShiftParams(I("night"), 2), Severity.Required, id: I("rest-after")), Rule(RuleKind.ShiftSpecific, new ShiftMaxConsecutiveParams(I("night"), 1), Severity.Required, id: I("night-max"))] }), ("morning", 1), ("night", 1)));
    public static Settings LargeFixture(int count, bool tight)
    {
        var workers = Enumerable.Range(0, count).Select(i => Worker("W" + i) with { DisplayOrder = i,
            UnavailableDates = tight ? Enumerable.Range(1, 31).Where(d => (d - 1 + i / 3 * 2) % 8 >= 6).Select(D).ToArray() : new[] { D(i % 31 + 1), D((i + 7) % 31 + 1) } }).ToArray();
        var s = Fair(AllDays(Basic(0) with { Workers = workers, ShiftTypes = [Shift("morning"), Shift("mid", 8, "14:00", "22:00"), Shift("night", 10, "22:00", "06:00")],
            Rules = [Rule(RuleKind.Unavailable, severity: Severity.Required), Rule(RuleKind.MaxConsecutiveWork, new MaxConsecutiveParams(6), Severity.Required), Rule(RuleKind.ShiftSpecific, new RestAfterShiftParams(I("night"), tight ? 2 : 1), Severity.Required)] }));
        var demands = Enum.GetValues<DayClass>().SelectMany(c => new[] { new StaffingDemand(c, null, I("morning"), tight ? 3 : c == DayClass.Weekday ? 8 : 4), new(c, null, I("mid"), tight ? 3 : c == DayClass.Weekday ? 6 : 3), new(c, null, I("night"), tight ? 3 : c == DayClass.Weekday ? 4 : 3) }).ToArray();
        return s with { Rules = s.Rules.Append(Rule(RuleKind.DailyStaffing, new DailyStaffingParams(demands), Severity.Required)).ToArray() };
    }
    public static (Settings Settings, StartPositions Positions) HardFixture()
    {
        var s = Pattern(); var workers = Enumerable.Range(0, 12).Select(i => Worker("H" + i) with { DisplayOrder = i }).ToArray(); var t = s.Tracks[0] with { PatternWorkerIds = workers.Select(w => w.Id).ToArray() };
        s = Fair(s with { Workers = workers, Tracks = [t], Rules = [Rule(RuleKind.PatternOrder, severity: Severity.Required), Rule(RuleKind.PatternRunLength, severity: Severity.Required), Rule(RuleKind.MaxConsecutiveWork, new MaxConsecutiveParams(6), Severity.Required), Rule(RuleKind.ShiftSpecific, new RestAfterShiftParams(I("night"), 2), Severity.Required),
            Rule(RuleKind.DailyStaffing, new DailyStaffingParams(Enum.GetValues<DayClass>().SelectMany(c => s.ShiftTypes.Select(type => new StaffingDemand(c, t.Id, type.Id, 3))).ToArray()), Severity.Required)] });
        var positions = EmptyPositions with { Map = workers.Select((w, i) => (w, i)).ToDictionary(p => p.w.Id, p => (IReadOnlyDictionary<string, TrackPosition>)new Dictionary<string, TrackPosition> { [t.Id] = new(p.i / 3, 1) }) };
        return (s, positions);
    }
}
