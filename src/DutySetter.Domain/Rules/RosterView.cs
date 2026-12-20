namespace DutySetter.Domain.Rules;

public class RosterView
{
    public IReadOnlyList<RosterCell> Cells { get; }
    public IReadOnlyList<RosterCell> Shifts { get; }
    private readonly ILookup<string?, RosterCell> workers;
    private readonly ILookup<DateOnly, RosterCell> dates;
    public RosterView(IEnumerable<RosterCell> cells)
    {
        Cells = Array.AsReadOnly(cells.OrderBy(c => c.Date).ThenBy(c => c.WorkerId, StringComparer.Ordinal).ThenBy(c => c.ShiftTypeId, StringComparer.Ordinal).ThenBy(c => c.TrackId, StringComparer.Ordinal).ToArray());
        Shifts = Array.AsReadOnly(Cells.Where(c => c.State == CellState.Shift).ToArray());
        workers = Shifts.ToLookup(c => c.WorkerId); dates = Shifts.ToLookup(c => c.Date);
    }
    public IEnumerable<RosterCell> ForWorker(string id) => workers[id];
    public IEnumerable<RosterCell> ForDate(DateOnly date) => dates[date];
    public RosterView Apply(RosterMove move)
    {
        var copy = Cells.ToList();
        foreach (var c in move.Changes)
        {
            if (c.Before is not null && !copy.Remove(c.Before)) throw new ArgumentException("변경 전 칸이 없습니다.", nameof(move));
            if (c.After is not null) copy.Add(c.After);
        }
        return new(copy);
    }
}

public sealed class PartialRoster(IEnumerable<RosterCell> cells, DateOnly? lastAssignedDate = null) : RosterView(cells)
{
    public DateOnly? LastAssignedDate { get; } = lastAssignedDate;
}
