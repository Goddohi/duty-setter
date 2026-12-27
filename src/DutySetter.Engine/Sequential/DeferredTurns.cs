namespace DutySetter.Engine.Sequential;

public static class DeferredTurns
{
    // Leave and weekday restrictions may postpone a valid debt. Retirement and archiving end it.
    public static IReadOnlyList<DeferredTurn> ForMonth(IEnumerable<DeferredTurn> turns, Settings settings, DateOnly first) =>
        Ordered(turns.Where(turn => settings.Workers.Any(w => w.Id == turn.WorkerId && !w.Archived &&
            (w.EmploymentEnd is null || w.EmploymentEnd >= first))));

    public static IReadOnlyList<DeferredTurn> Ordered(IEnumerable<DeferredTurn> turns) => turns.GroupBy(t => t.WorkerId, StringComparer.Ordinal)
        .Select(g => g.OrderBy(t => t.FirstSkippedDate).ThenBy(t => t.QueueIndexAtSkip).First())
        .OrderBy(t => t.FirstSkippedDate).ThenBy(t => t.QueueIndexAtSkip).ThenBy(t => t.WorkerId, StringComparer.Ordinal).ToArray();
}
