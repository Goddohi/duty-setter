namespace DutySetter.Engine.Sequential;

public static class DeferredTurns
{
    public static IReadOnlyList<DeferredTurn> Ordered(IEnumerable<DeferredTurn> turns) => turns.GroupBy(t => t.WorkerId, StringComparer.Ordinal)
        .Select(g => g.OrderBy(t => t.FirstSkippedDate).ThenBy(t => t.QueueIndexAtSkip).First())
        .OrderBy(t => t.FirstSkippedDate).ThenBy(t => t.QueueIndexAtSkip).ThenBy(t => t.WorkerId, StringComparer.Ordinal).ToArray();
}
