namespace DutySetter.Domain.Rules;

public sealed class StructuralChecks : IRule
{
    public string RuleId => "STRUCTURAL";
    public RuleKind Kind => RuleKind.Structural;
    private static Violation Warn(string id, IEnumerable<RosterCell> cells, string message)
    {
        var a = cells.ToArray();
        return new(id, RuleKind.Structural, Severity.Recommended, a.Select(c => c.Date).Distinct().Order().ToArray(),
            a.Select(c => c.WorkerId).OfType<string>().Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray(),
            a.Select(c => new CellRef(c.Date, c.WorkerId, c.ShiftTypeId, null)).ToArray(), message);
    }
    public IEnumerable<Violation> Evaluate(RosterView roster, EvaluationContext ctx)
    {
        foreach (var group in roster.Shifts.GroupBy(c => (c.Date, c.WorkerId, c.ShiftTypeId)).Where(g => g.Count() > 1))
            yield return Warn("DUPLICATE_CELL", group, "동일 날짜/근무자/유형 중복은 입력할 수 없습니다.");
        foreach (var group in roster.Shifts.GroupBy(c => (c.Date, c.WorkerId)).Where(g => g.Count() > (ctx.Settings.AllowMultipleShiftsPerDay ? ctx.Settings.MaxShiftsPerDay : 1)))
            yield return Warn("MAX_SHIFTS_PER_DAY", group, $"[{group.Key.Date}] 하루 근무 상한 초과입니다.");
        var workers = ctx.Settings.Workers.ToDictionary(w => w.Id, StringComparer.Ordinal);
        foreach (var cell in roster.Shifts)
        {
            if (cell.WorkerId is not { } id || !workers.TryGetValue(id, out var worker) || worker.Archived || !EmploymentPeriod.Contains(worker, cell.Date))
                yield return Warn("EMPLOYMENT_PERIOD", [cell], $"[{cell.Date}] 입사·퇴사 기간 밖의 근무입니다.");
            else
            {
                if (!worker.CanWorkOn(cell.Date,ctx.Settings.WeekStart))
                    yield return Warn("UNAVAILABLE_WEEKDAY", [cell], $"[{cell.Date}] 근무할 수 없는 {(worker.CanWorkOn(cell.Date.DayOfWeek)?"주":"요일")}입니다.");
                if (cell.ShiftTypeId is { } shift && !worker.CanWorkShift(shift))
                    yield return Warn("UNAVAILABLE_SHIFT", [cell], $"[{cell.Date}] 이 근무자가 선택한 가능 근무에 해당 유형이 없습니다.");
            }
        }
        foreach (var worker in RuleHistory.Timed(roster, ctx).GroupBy(x => x.Cell.WorkerId))
        {
            var a = worker.ToArray();
            for (var i = 0; i < a.Length; i++) for (var j = i + 1; j < a.Length && a[j].Start < a[i].End; j++)
                if (a[j].End > a[i].Start && roster.Cells.Contains(a[j].Cell))
                {
                    var name = workers.GetValueOrDefault(a[j].Cell.WorkerId!)?.Name ?? a[j].Cell.WorkerId;
                    yield return Warn("TIME_OVERLAP", [a[i].Cell, a[j].Cell], $"[{a[j].Cell.Date}] [{name}]의 [{a[i].Shift.Name}]과 [{a[j].Shift.Name}] 근무 시간이 겹칩니다.");
                }
        }
    }
    public Decision CanAssign(PartialRoster prefix, Candidate cand, EvaluationContext ctx)
    {
        var c = new RosterCell(cand.Date, cand.WorkerId, cand.ShiftTypeId, cand.TrackId, CellState.Shift, CellOrigin.Generated);
        var v = Evaluate(new RosterView(prefix.Cells.Append(c)), ctx).FirstOrDefault(v => v.Cells.Any(x => x.Date == c.Date && x.WorkerId == c.WorkerId && x.ShiftTypeId == c.ShiftTypeId));
        return v is null ? new(true, null, null) : new(false, v.RuleId, v.MessageKo);
    }
    public ViolationDelta CheckMove(RosterView roster, RosterMove move, EvaluationContext ctx)
    {
        var before = Evaluate(roster, ctx).GroupBy(v => v.RuleId).ToDictionary(g => g.Key, g => g.Count());
        var after = Evaluate(roster.Apply(move), ctx).GroupBy(v => v.RuleId).ToDictionary(g => g.Key, g => g.Count());
        return new(before.Keys.Concat(after.Keys).Distinct(StringComparer.Ordinal).ToDictionary(id => id, id => after.GetValueOrDefault(id) - before.GetValueOrDefault(id), StringComparer.Ordinal));
    }
}
