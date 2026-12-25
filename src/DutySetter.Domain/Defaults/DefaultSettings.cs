using DutySetter.Domain.Holidays;

namespace DutySetter.Domain.Defaults;

public static class DefaultSettings
{
    public static Settings Create() => new(1, 1, 1, [], [], [], [
        new("DAILY_STAFFING", RuleKind.DailyStaffing, false, Severity.Required, new DailyStaffingParams([])),
        new("FAIRNESS", RuleKind.Fairness, false, Severity.Recommended, new NoParams()),
        new("UNAVAILABLE", RuleKind.Unavailable, false, Severity.Required, new NoParams()),
        new("MAX_CONSECUTIVE_WORK", RuleKind.MaxConsecutiveWork, false, Severity.Recommended, new MaxConsecutiveParams(6)),
        new("PATTERN_ORDER", RuleKind.PatternOrder, true, Severity.Recommended, new NoParams()),
        new("PATTERN_RUN_LENGTH", RuleKind.PatternRunLength, true, Severity.Recommended, new NoParams()),
        new("MIN_REST_HOURS", RuleKind.MinRestHours, false, Severity.Recommended, new MinRestParams(660)),
        new("DAY_BALANCE", RuleKind.DayBalance, true, Severity.Recommended, new DayBalanceParams(1))
    ], ScheduleMode.Sequential, CarryMode.Continue,
        new(new(false, 1), new(false, 1), new(false, 1), new(false, 480)), false, false, false,
        [new(DayClass.Weekday, true), new(DayClass.Saturday, true), new(DayClass.Sunday, false), new(DayClass.Holiday, false)],
        HolidayCatalog.BuiltIn(), [], false, 2, StaffingMode.Exact, DayOfWeek.Sunday,
        new(OutputLayout.Calendar, PaperKind.A4, PageOrientation.Landscape));

    public static Settings SelectMode(Settings settings, ScheduleMode mode)
    {
        if (mode != ScheduleMode.Fairness || settings.FairnessCriteriaInitialized) return settings with { Mode = mode };
        return settings with { Mode = mode, FairnessCriteriaInitialized = true,
            Fairness = new(new(true, 1), new(true, 1), new(true, 1), new(true, (long)((settings.ShiftTypes.Count == 0 ? 8 : settings.ShiftTypes.Max(s => s.Hours)) * 60))),
            Rules = settings.Rules.Select(r => r.Kind == RuleKind.Fairness ? r with { Enabled = true } : r).ToArray() };
    }
}
