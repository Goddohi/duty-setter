namespace DutySetter.Engine.Diagnosis;

public static class Diagnoser
{
    public static InfeasibilityReport Explain(SolveRequest request, SolveOutcome outcome, IFairnessSolver solver, CancellationToken ct)
    {
        var relaxation = new List<string>();
        if (outcome.Kind == SolveKind.Exhausted)
        {
            foreach (var rule in request.Ctx.Settings.Rules.Where(r => r.Enabled && r.Severity == Severity.Required && r.Kind is not (RuleKind.Unavailable or RuleKind.DailyStaffing)).OrderBy(r => r.RuleId, StringComparer.Ordinal))
            {
                ct.ThrowIfCancellationRequested();
                var ids = request.ActiveRuleIds.Where(id => id != rule.RuleId).ToHashSet(StringComparer.Ordinal);
                var probe = request with { ActiveRuleIds = ids, Budget = request.Budget with { Nodes = request.Budget.DiagnosisNodes, LocalMoves = 0 } };
                if (solver.Solve(probe, ct).Kind == SolveKind.Found) relaxation.Add(rule.RuleId);
            }
        }
        var fairnessRequired = request.Ctx.Settings.Rules.Any(r => r.Enabled && r.Severity == Severity.Required && r.Kind == RuleKind.Fairness);
        var confidence = outcome.Kind == SolveKind.ProvenInfeasible ? Confidence.PROVEN : outcome.Kind == SolveKind.Exhausted && !fairnessRequired ? Confidence.EXHAUSTED : Confidence.BUDGET;
        var idsToShow = relaxation.Count > 0 ? relaxation : outcome.Trace.Rejections.OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal).Take(5).Select(p => p.Key).ToList();
        var evidence = relaxation.Count > 0 ? "이 규칙을 권장으로 바꾸거나 값을 조정하면 해결됩니다." : "탐색 제외 사유와 한도를 확인해 주세요.";
        var workers = new HashSet<string>(StringComparer.Ordinal);
        if (fairnessRequired)
        {
            var details = new List<string>(); var ctx = request.Ctx; var f = ctx.Settings.Fairness;
            foreach (var g in ctx.FairnessGroups)
            {
                var metrics = FairnessMetrics.Calculate(new RosterView(outcome.Cells), ctx, g, ctx.Settings.Carry == CarryMode.Equalize);
                void Describe(string name, decimal tolerance, Func<WorkerMetrics, decimal> metric)
                {
                    if (metrics.Count < 2) return;
                    var low = metrics.OrderBy(metric).ThenBy(m => m.WorkerId, StringComparer.Ordinal).First();
                    var high = metrics.OrderByDescending(metric).ThenBy(m => m.WorkerId, StringComparer.Ordinal).First();
                    if (metric(high) - metric(low) <= tolerance) return;
                    workers.Add(low.WorkerId); workers.Add(high.WorkerId);
                    string Name(string id) => ctx.Settings.Workers.First(w => w.Id == id).Name;
                    details.Add($"FAIRNESS [{name}]: 최대 {Name(high.WorkerId)} {metric(high)}, 최소 {Name(low.WorkerId)} {metric(low)}, 허용 {tolerance}.");
                }
                if (f.Total.Enabled) Describe("총 횟수", f.Total.Tolerance, m => m.TotalShifts);
                if (f.WeekendHoliday.Enabled) Describe("주말·공휴일", f.WeekendHoliday.Tolerance, m => m.WeekendHoliday);
                if (f.Hours.Enabled) Describe("근무 시간", f.Hours.ToleranceMinutes / 60m, m => m.Hours);
                if (f.PerShiftType.Enabled) foreach (var type in g.Demand.Select(d => d.ShiftTypeId).Distinct(StringComparer.Ordinal)) Describe("유형:" + type, f.PerShiftType.Tolerance, m => m.PerShift.GetValueOrDefault(type));
            }
            if (details.Count > 0) { evidence = string.Join(' ', details); idsToShow = idsToShow.Append("FAIRNESS").Distinct(StringComparer.Ordinal).ToList(); }
        }
        return new(confidence, idsToShow.Order(StringComparer.Ordinal).ToArray(), request.Ctx.Days.Select(d => d.Date).ToArray(), workers.Order(StringComparer.Ordinal).ToArray(), new(null, null, evidence), outcome.Trace.StalledDate,
            confidence switch { Confidence.PROVEN => "이 설정으로는 불가능합니다.", Confidence.EXHAUSTED => "가능한 배치가 없습니다.", _ => "탐색 한도 안에서 찾지 못했습니다. 불가능이 증명된 것은 아닙니다." });
    }
}
