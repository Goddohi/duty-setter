using System.Security.Cryptography;
using System.Text;
using DutySetter.Domain.Calendar;
using DutySetter.Domain.Defaults;
using DutySetter.Domain.Metrics;
using DutySetter.Domain.Model;
using DutySetter.Domain.Rules;

namespace DutySetter.TestFixtures;

// These builders construct explicit test inputs, never invoke a production generator.
public static class RosterFixtures
{
    public static string I(string value) => new Guid(MD5.HashData(Encoding.UTF8.GetBytes(value))).ToString();
    public static DateOnly D(int day) => new(2026, 12, day);
    public static Worker Worker(string name) => new(I(name), name, name[0], false, [], null, null);
    public static ShiftType Shift(string name, decimal hours = 8, string? start = "06:00", string? end = "14:00") =>
        new(I(name), name, name[..Math.Min(2, name.Length)], hours, start is null ? null : TimeOnly.Parse(start), end is null ? null : TimeOnly.Parse(end), "#55AAFF", false);
    public static RosterCell Cell(int day, string worker = "A", string shift = "morning", string? track = null, CellState state = CellState.Shift, CellOrigin origin = CellOrigin.Generated) =>
        new(D(day), state == CellState.Unfilled ? null : I(worker), state == CellState.PatternOff ? null : I(shift), track is null ? null : I(track), state, origin);
    public static StartPositions EmptyPositions => new(new Dictionary<string, IReadOnlyDictionary<string, TrackPosition>>(), new Dictionary<string, string>(), new Dictionary<string, IReadOnlyList<DeferredTurn>>());
    public static Settings Basic(int workers = 3) => DefaultSettings.Create() with
    {
        Workers = Enumerable.Range(0, workers).Select(i => Worker(((char)('A' + i)).ToString()) with { DisplayOrder = i }).ToArray(),
        ShiftTypes = [Shift("morning"), Shift("night", 10, "22:00", "06:00")],
        Holidays = [new(D(25), "성탄절", HolidaySource.Statutory, [], false, false)]
    };
    public static Settings WithRules(Settings settings, params RuleConfig[] rules) => settings with { Rules = rules };
    public static RuleConfig Rule(RuleKind kind, RuleParams? parameters = null, Severity severity = Severity.Recommended, bool enabled = true, string? id = null) =>
        new(id ?? kind switch
        {
            RuleKind.DailyStaffing => "DAILY_STAFFING", RuleKind.Fairness => "FAIRNESS", RuleKind.Unavailable => "UNAVAILABLE",
            RuleKind.MaxConsecutiveWork => "MAX_CONSECUTIVE_WORK", RuleKind.PatternOrder => "PATTERN_ORDER", RuleKind.PatternRunLength => "PATTERN_RUN_LENGTH",
            RuleKind.MinRestHours => "MIN_REST_HOURS", RuleKind.DayBalance => "DAY_BALANCE", _ => I(kind.ToString())
        }, kind, enabled, severity, parameters ?? new NoParams());
    public static Settings Own()
    {
        var s = Basic(5) with { ShiftTypes = [Shift("weekday", 8, "09:00", "17:00"), Shift("saturday", 8, "09:00", "17:00")] };
        var ids = s.Workers.Select(w => w.Id).ToArray();
        return s with { Tracks = [new(I("week"), "평일", [DayClass.Weekday], TrackForm.Queue, [], [], ids, I("weekday"), 1, LeaveTurnPolicy.LoseTurn),
            new(I("sat"), "토요일", [DayClass.Saturday], TrackForm.Queue, [], [], ids, I("saturday"), 1, LeaveTurnPolicy.LoseTurn)] };
    }
    public static Settings Pattern()
    {
        var s = Basic(4) with { ShiftTypes = [Shift("morning"), Shift("mid", 8, "14:00", "22:00"), Shift("night", 10, "22:00", "06:00")], DayClasses = Enum.GetValues<DayClass>().Select(c => new DayClassConfig(c, true)).ToArray() };
        return s with { Tracks = [new(I("pattern"), "교대", Enum.GetValues<DayClass>(), TrackForm.Pattern,
            [new(I("morning"), 2), new(I("mid"), 2), new(I("night"), 2), new(null, 2)], s.Workers.Select(w => w.Id).ToArray(), [], null, 1, LeaveTurnPolicy.LoseTurn)] };
    }
    public static StartPositions PatternPositions => new(new Dictionary<string, IReadOnlyDictionary<string, TrackPosition>>
    {
        [I("A")] = new Dictionary<string, TrackPosition> { [I("pattern")] = new(0, 1) },
        [I("B")] = new Dictionary<string, TrackPosition> { [I("pattern")] = new(1, 1) },
        [I("C")] = new Dictionary<string, TrackPosition> { [I("pattern")] = new(2, 1) },
        [I("D")] = new Dictionary<string, TrackPosition> { [I("pattern")] = new(3, 1) }
    }, new Dictionary<string, string>(), new Dictionary<string, IReadOnlyList<DeferredTurn>>());
    public static RosterView PatternCells()
    {
        // F-4 contract: A/B/C/D start at phases 0/2/4/6 of M2,D2,N2,off2.
        string?[] cycle = ["morning", "morning", "mid", "mid", "night", "night", null, null];
        return new(Enumerable.Range(0, 4).SelectMany(w => Enumerable.Range(1, 31).Select(day =>
        {
            var shift = cycle[(day - 1 + w * 2) % 8];
            return Cell(day, ((char)('A' + w)).ToString(), shift ?? "morning", "pattern", shift is null ? CellState.PatternOff : CellState.Shift);
        })));
    }
    public static RosterView NightMorning(string month = "2026-12", bool morningFirst = false)
    {
        var first = DayResolver.MonthStart(month);
        return new(Enumerable.Range(1, DateTime.DaysInMonth(first.Year, first.Month)).Select(d =>
            Cell(1, "A", (d % 2 == 0) != morningFirst ? "morning" : "night") with { Date = first.AddDays(d - 1) }));
    }
    public static EvaluationContext Context(Settings s, string month = "2026-12", StartPositions? positions = null, IReadOnlyList<ConfirmedRoster>? history = null, IReadOnlyList<FairnessGroupLedger>? ledger = null) =>
        new(month, s, s.Holidays.Where(h => !h.UserDeleted).Select(h => h.Date).ToHashSet(), DayResolver.ResolveMonth(month, s), positions, history ?? [], ledger ?? [], FairnessGroupBuilder.Build(s, month));
    public static (Settings Settings, RosterView Roster) F6()
    {
        var s = Basic(0) with { Mode = ScheduleMode.Fairness, Workers = Enumerable.Range(1,6).Select(i => Worker("W"+i) with { DisplayOrder = i }).ToArray(),
            ShiftTypes = [Shift("open",8,"06:00","14:00"),Shift("close",6,"14:00","20:00")], DayClasses = Enum.GetValues<DayClass>().Select(c => new DayClassConfig(c,true)).ToArray(),
            Rules = [Rule(RuleKind.DailyStaffing,new DailyStaffingParams(Enum.GetValues<DayClass>().SelectMany(c => new[]{new StaffingDemand(c,null,I("open"),1),new(c,null,I("close"),1)}).ToArray()),Severity.Required),Rule(RuleKind.Fairness)],
            Fairness = new(new(true,1),new(true,1),new(true,1),new(true,480)) };
        // A fixed valid F-6 input for metrics, not a solver invocation.
        int[] open = [5,6,4,4,3,2,2,1,3,5,3,5,4,6,1,5,2,5,1,1,6,4,6,2,3,6,4,3,1,1,2];
        int[] close = [3,2,6,2,6,5,5,2,1,1,4,4,1,4,3,4,1,2,6,2,1,6,5,5,5,3,2,6,3,4,3];
        return (s,new RosterView(Enumerable.Range(1,31).SelectMany(d => new[]{Cell(d,"W"+open[d-1],"open"),Cell(d,"W"+close[d-1],"close")})));
    }
    public static ConfirmedRoster Confirm(Settings s, RosterView roster, string month = "2026-12") =>
        new(month, roster.Cells, new(s, EmptyPositions, [], 42, new([], [])), EmptyPositions, [], [], [], new(OutputLayout.Calendar, PaperKind.A4, PageOrientation.Landscape, null, new Dictionary<string, string>()));
}
