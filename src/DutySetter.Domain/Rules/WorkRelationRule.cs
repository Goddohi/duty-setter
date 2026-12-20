namespace DutySetter.Domain.Rules;

public sealed class WorkRelationRule(RuleConfig config) : RuleBase(config)
{
    protected override bool IsGlobal => true;
    private WorkRelationParams Relation => (WorkRelationParams)Config.Params;
    private bool Applies(DateOnly date) => (Relation.From is null || date >= Relation.From) && (Relation.To is null || date <= Relation.To);
    protected override IEnumerable<Violation> EvaluateCore(RosterView roster, EvaluationContext ctx)
    {
        var p = Relation;
        foreach (var date in roster.Shifts.Select(c => c.Date).Distinct().Where(Applies))
        {
            var cells = roster.ForDate(date).Where(c => c.WorkerId == p.WorkerA || c.WorkerId == p.WorkerB).ToArray();
            var a = cells.Any(c => c.WorkerId == p.WorkerA); var b = cells.Any(c => c.WorkerId == p.WorkerB);
            bool split=p.SharedSlot&&cells.GroupBy(c=>(c.TrackId,c.ShiftTypeId)).Any(g=>!g.Any(c=>c.WorkerId==p.WorkerA)||!g.Any(c=>c.WorkerId==p.WorkerB));
            if (p.Relation == RelationKind.Together ? a != b||split : a && b)
            {
                string Name(string id) => ctx.Settings.Workers.First(w => w.Id == id).Name;
                var message = p.Relation == RelationKind.Together
                    ? $"[{date}]: {Name(p.WorkerA)}와 {Name(p.WorkerB)}의 같이 근무 조건이 어긋납니다. {Name(p.WorkerA)} {(a ? "근무" : "휴무")}, {Name(p.WorkerB)} {(b ? "근무" : "휴무")}."
                    : $"[{date}]: {Name(p.WorkerA)}와 {Name(p.WorkerB)}가 같은 날 배정되어 분리 근무 조건에 어긋납니다.";
                yield return Violation(cells, message, workers: [p.WorkerA, p.WorkerB]);
            }
        }
    }
    public override Decision CanAssign(PartialRoster prefix, Candidate cand, EvaluationContext ctx)
    {
        if (!Config.Enabled || !Applies(cand.Date) || (cand.WorkerId != Relation.WorkerA && cand.WorkerId != Relation.WorkerB)) return new(true, null, null);
        var other = cand.WorkerId == Relation.WorkerA ? Relation.WorkerB : Relation.WorkerA;
        if (Relation.Relation == RelationKind.Separate)
            return prefix.ForDate(cand.Date).Any(c => c.WorkerId == other) ? new(false, RuleId, "분리 근무 조건에 어긋납니다.") : new(true, null, null);
        var worker = ctx.Settings.Workers.First(w => w.Id == other);
        var requiredLeave = ctx.Settings.Rules.Any(r => r.Enabled && r.Kind == RuleKind.Unavailable && r.Severity == Severity.Required);
        return !EmploymentPeriod.Contains(worker, cand.Date) || requiredLeave && worker.UnavailableDates.Contains(cand.Date)
            ? new(false, RuleId, "같이 근무 상대가 기간 밖 또는 필수 불가일입니다.") : new(true, null, null);
    }
    public override Decision CheckDayComplete(PartialRoster prefix, DateOnly date, EvaluationContext ctx)
    {
        var violation = Evaluate(prefix, ctx).FirstOrDefault(v => v.Dates.Contains(date));
        return violation is null ? new(true, null, null) : new(false, RuleId, violation.MessageKo);
    }
}
