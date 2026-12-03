namespace DutySetter.Domain.Rules;

internal sealed record TimedCell(RosterCell Cell, ShiftType Shift, DateTime Start, DateTime End);

internal static class RuleHistory
{
    public static IEnumerable<(RosterCell Cell, Settings Settings)> Cells(RosterView roster, EvaluationContext ctx)
    {
        var first = DayResolver.MonthStart(ctx.YearMonth);
        foreach (var month in ctx.History.OrderBy(h => h.YearMonth, StringComparer.Ordinal))
            foreach (var cell in month.Cells.Where(c => c.Date < first)) yield return (cell, month.Snapshot.Settings);
        foreach (var cell in roster.Cells) yield return (cell, ctx.Settings);
    }
    public static IReadOnlyList<TimedCell> Timed(RosterView roster, EvaluationContext ctx, string? workerId = null) =>
        Cells(roster, ctx).Where(x => x.Cell.State == CellState.Shift && (workerId is null || x.Cell.WorkerId == workerId))
            .Select(x => (x.Cell, Shift: x.Settings.ShiftTypes.FirstOrDefault(s => s.Id == x.Cell.ShiftTypeId)))
            .Where(x => x.Shift is not null && ShiftTimes.Interval(x.Shift, x.Cell.Date) is not null)
            .Select(x => { var interval = ShiftTimes.Interval(x.Shift!, x.Cell.Date)!.Value; return new TimedCell(x.Cell, x.Shift!, interval.Start, interval.End); })
            .OrderBy(x => x.Start).ThenBy(x => x.Cell.ShiftTypeId, StringComparer.Ordinal).ToArray();

    public static IEnumerable<IReadOnlyList<DateOnly>> Runs(IEnumerable<DateOnly> dates)
    {
        var run = new List<DateOnly>();
        foreach (var date in dates.Distinct().Order())
        {
            if (run.Count > 0 && date.DayNumber != run[^1].DayNumber + 1) { yield return run.ToArray(); run.Clear(); }
            run.Add(date);
        }
        if (run.Count > 0) yield return run;
    }
}
