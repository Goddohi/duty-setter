namespace DutySetter.Domain.Rules;

public sealed class PatternOrderRule(RuleConfig config) : RuleBase(config)
{
    public override Decision CanAssign(PartialRoster prefix, Candidate cand, EvaluationContext ctx) => PatternEvaluation.CanAssign(this, prefix, cand, ctx);
    protected override IEnumerable<Violation> EvaluateCore(RosterView roster, EvaluationContext ctx) => PatternEvaluation.Evaluate(roster, ctx, Config, false);
}

internal static class PatternEvaluation
{
    internal sealed record Run(string Shift, IReadOnlyList<RosterCell> Cells, int Length, bool OpenStart, bool OpenEnd);

    public static IEnumerable<Violation> Evaluate(RosterView roster, EvaluationContext ctx, RuleConfig config, bool length)
    {
        foreach (var track in ctx.Settings.Tracks.Where(t => t.Form == TrackForm.Pattern && t.Steps.Count > 0))
        {
            if (length && track.Steps.Count == 1) continue;
            foreach (var worker in track.PatternWorkerIds)
            {
                // A confirmed new pattern version starts from the explicitly confirmed opening phase.
                // Older versions remain available to time/rest rules, but are not reinterpreted as the new cycle.
                var patternContext = ctx with { History = ctx.History.Where(h => h.Snapshot.Settings.PatternVersion == ctx.Settings.PatternVersion).ToArray() };
                var cells = RuleHistory.Cells(roster, patternContext).Select(x => x.Cell).Where(c => c.WorkerId == worker && c.TrackId == track.Id).OrderBy(c => c.Date).ToArray();
                if (ctx.Settings.Mode == ScheduleMode.Sequential && !length && ctx.StartPositions?.Map.TryGetValue(worker, out var map) == true && map.TryGetValue(track.Id, out var position))
                {
                    int phase = track.Steps.Take(position.StepIndex).Sum(s => s.Days) + position.DayInStep - 1;
                    var cycle = track.Steps.SelectMany(s => Enumerable.Repeat(s.ShiftTypeId, s.Days)).ToArray();
                    var person = ctx.Settings.Workers.First(w => w.Id == worker);
                    foreach (var day in ctx.Days.Where(d => d.Tracks.Any(t => t.TrackId == track.Id) && EmploymentPeriod.Contains(person, d.Date)))
                    {
                        var expected = cycle[phase % cycle.Length]; phase++;
                        foreach (var cell in cells.Where(c => c.Date == day.Date && c.Origin != CellOrigin.Adjusted && c.State is CellState.Shift or CellState.PatternOff))
                            if ((cell.State == CellState.Shift ? cell.ShiftTypeId : null) != expected)
                                yield return Make(config, [cell], $"[{day.Date}] 패턴 순서와 다른 근무입니다.");
                    }
                    continue;
                }
                if (!cells.Any(c => c.Date < DayResolver.MonthStart(ctx.YearMonth)))
                    cells = VirtualOpening(track, worker, ctx).Concat(cells).ToArray();
                var runs = BuildRuns(cells, roster, ctx);
                var steps = track.Steps.Where(s => s.ShiftTypeId is not null).ToArray();
                if (steps.Length == 0) continue;
                // Dynamic path retains repeated non-adjacent occurrences instead of selecting the first matching step.
                var paths = steps.Select((s, i) => (Index: i, Cost: 0, Path: new List<int>())).ToArray();
                for (int r = 0; r < runs.Count; r++)
                {
                    var run = runs[r];
                    paths = steps.Select((s, index) => paths.Select(prior =>
                    {
                        var orderBad = r > 0 && index != (prior.Index + 1) % steps.Length;
                        var cost = prior.Cost + (s.ShiftTypeId == run.Shift ? 0 : 100) + (orderBad ? 1 : 0) + (LengthValid(run, s.Days) ? 0 : 1);
                        return (Index: index, Cost: cost, Path: prior.Path.Append(index).ToList());
                    }).OrderBy(x => x.Cost).ThenBy(x => string.Join(',', x.Path), StringComparer.Ordinal).First()).ToArray();
                }
                var best = paths.OrderBy(x => x.Cost).ThenBy(x => string.Join(',', x.Path), StringComparer.Ordinal).First();
                for (int r = 0; r < runs.Count; r++)
                {
                    var run = runs[r]; var index = best.Path[r];
                    bool bad = length ? !LengthValid(run, steps[index].Days) : steps[index].ShiftTypeId != run.Shift || r > 0 && index != (best.Path[r - 1] + 1) % steps.Length;
                    if (bad && run.Cells.Any(roster.Cells.Contains)) yield return Make(config, run.Cells.Where(roster.Cells.Contains).ToArray(), length ? "패턴 근무 구간 길이가 다릅니다." : "패턴 근무 구간 순서가 다릅니다.");
                }
            }
        }
    }
    private static bool LengthValid(Run run, int days) => run.Length == days || (run.OpenStart || run.OpenEnd) && run.Length < days;
    private static List<Run> BuildRuns(RosterCell[] cells, RosterView roster, EvaluationContext ctx)
    {
        var runs = new List<Run>(); var current = new List<RosterCell>();
        void Flush(bool openEnd)
        {
            if (current.Count == 0) return;
            var openStart = runs.Count == 0 && current[0].Date == cells.FirstOrDefault(c => c.State is CellState.Shift or CellState.PatternOff)?.Date
                && !cells.Any(c => c.Date < DayResolver.MonthStart(ctx.YearMonth));
            runs.Add(new(current[0].ShiftTypeId!, current.ToArray(), current.Count, openStart, openEnd)); current.Clear();
        }
        foreach (var c in cells)
        {
            if (c.State == CellState.LeaveBlank || c.Origin == CellOrigin.Adjusted || c.State == CellState.Unfilled) continue;
            if (c.State == CellState.PatternOff) { Flush(false); continue; }
            if (current.Count > 0 && current[^1].ShiftTypeId != c.ShiftTypeId) Flush(false);
            current.Add(c);
        }
        Flush(true); return runs;
    }
    private static IEnumerable<RosterCell> VirtualOpening(PatternTrack track, string workerId, EvaluationContext ctx)
    {
        if (ctx.StartPositions is not { } opening || !opening.Map.TryGetValue(workerId, out var map) || !map.TryGetValue(track.Id, out var position)) return [];
        var worker = ctx.Settings.Workers.First(w => w.Id == workerId);
        var first = ctx.Days.FirstOrDefault(d => EmploymentPeriod.Contains(worker, d.Date) && d.Tracks.Any(t => t.TrackId == track.Id));
        if (first is null) return [];
        var cycle = track.Steps.SelectMany(s => Enumerable.Repeat(s.ShiftTypeId, s.Days)).ToArray();
        int phase = track.Steps.Take(position.StepIndex).Sum(s => s.Days) + position.DayInStep - 1;
        var dates = new List<DateOnly>(); var date = first.Date;
        // Virtual input is used only by pattern evaluation, never metrics or real history.
        while (dates.Count < cycle.Length + phase && date.DayNumber > 0)
        {
            date = date.AddDays(-1);
            if (DayResolver.Resolve(date, ctx.Settings).Tracks.Any(t => t.TrackId == track.Id)) dates.Add(date);
        }
        dates.Reverse();
        return dates.Select((d, i) => new RosterCell(d, workerId, cycle[i % cycle.Length], track.Id,
            cycle[i % cycle.Length] is null ? CellState.PatternOff : CellState.Shift, CellOrigin.Generated)).ToArray();
    }
    internal static Decision CanAssign(IRule rule, PartialRoster prefix, Candidate cand, EvaluationContext ctx)
    {
        var cell = new RosterCell(cand.Date, cand.WorkerId, cand.ShiftTypeId, cand.TrackId, CellState.Shift, CellOrigin.Generated);
        var before = rule.Evaluate(prefix, ctx).Count();
        var after = rule.Evaluate(new RosterView(prefix.Cells.Append(cell)), ctx).ToArray();
        return after.Length > before ? new(false, rule.RuleId, after.Last().MessageKo) : new(true, null, null);
    }
    private static Violation Make(RuleConfig config, IReadOnlyList<RosterCell> cells, string message) => new(config.RuleId, config.Kind, config.Severity,
        cells.Select(c => c.Date).Distinct().Order().ToArray(), cells.Select(c => c.WorkerId!).Distinct().Order(StringComparer.Ordinal).ToArray(),
        cells.Select(c => new CellRef(c.Date, c.WorkerId, c.ShiftTypeId, null)).ToArray(), message);
}
