namespace DutySetter.Domain.Rules;

public sealed class StaffingRule(RuleConfig config) : RuleBase(config)
{
    protected override bool IsGlobal => true;
    public override Decision CanAssign(PartialRoster prefix, Candidate cand, EvaluationContext ctx) => new(true, null, null);
    protected override IEnumerable<Violation> EvaluateCore(RosterView roster, EvaluationContext ctx)
    {
        foreach (var day in ctx.Days)
        {
            var demands = day.Tracks.SelectMany(t => t.Demand).ToArray();
            var keys = demands.Select(d => (d.TrackId, d.ShiftTypeId)).Concat(roster.ForDate(day.Date).Select(c => (c.TrackId, c.ShiftTypeId!))).Distinct().ToArray();
            foreach (var (track, shift) in keys)
            {
                var required = demands.Where(d => d.TrackId == track && d.ShiftTypeId == shift).Sum(d => d.Required);
                var cells = roster.ForDate(day.Date).Where(c => c.TrackId == track && c.ShiftTypeId == shift).ToArray();
                if (cells.Length == required || ctx.Settings.Staffing == StaffingMode.Minimum && cells.Length > required) continue;
                var refs = cells.Length < required ? Enumerable.Range(cells.Length, required - cells.Length).Select(i => new CellRef(day.Date, null, shift, i)).ToArray()
                    : cells.Select(c => new CellRef(day.Date, c.WorkerId, c.ShiftTypeId, null)).ToArray();
                yield return new(RuleId, Kind, Config.Severity, [day.Date], cells.Select(c => c.WorkerId!).Distinct().Order(StringComparer.Ordinal).ToArray(), refs,
                    $"[{day.Date}/{track}]: 필요 {required}명, 배정 {cells.Length}명입니다.");
            }
        }
    }
}
