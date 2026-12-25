namespace DutySetter.Domain.Rules;

public sealed class FairnessRule(RuleConfig config) : RuleBase(config)
{
    protected override bool IsGlobal => true;
    public override Decision CanAssign(PartialRoster prefix, Candidate cand, EvaluationContext ctx) => new(true, null, null);
    protected override IEnumerable<Violation> EvaluateCore(RosterView roster, EvaluationContext ctx)
    {
        foreach (var group in ctx.FairnessGroups)
        {
            var metrics = FairnessMetrics.Calculate(roster, ctx, group, ctx.Settings.Carry == CarryMode.Equalize);
            if (metrics.Count < 2) continue;
            var f = ctx.Settings.Fairness;
            var checks = new List<(string Name, decimal Tolerance, decimal[] Values,Func<DateOnly,string,decimal> Weight)>();
            if (f.Total.Enabled) checks.Add(("총 근무 횟수", f.Total.Tolerance, metrics.Select(m => (decimal)m.TotalShifts).ToArray(),(_,_)=>1));
            if (f.WeekendHoliday.Enabled) checks.Add(("주말·공휴일", f.WeekendHoliday.Tolerance, metrics.Select(m => (decimal)m.WeekendHoliday).ToArray(),
                (date,_)=>DayClassifier.Classify(date,ctx.Holidays)==DayClass.Weekday?0:1));
            if (f.Hours.Enabled) checks.Add(("근무 시간", f.Hours.ToleranceMinutes / 60m, metrics.Select(m => m.Hours).ToArray(),
                (_,shift)=>ctx.Settings.ShiftTypes.First(type=>type.Id==shift).Hours));
            if (f.PerShiftType.Enabled) foreach (var id in group.Demand.Select(d => d.ShiftTypeId).Distinct(StringComparer.Ordinal))
                checks.Add(("유형별:" + id, f.PerShiftType.Tolerance, metrics.Select(m => (decimal)m.PerShift.GetValueOrDefault(id)).ToArray(),(_,shift)=>shift==id?1:0));
            var opportunity=ctx.Settings.Workers.Any(worker=>group.MemberWorkerIds.Contains(worker.Id)&&worker.AvailableShiftTypeIds is not null)
                ?new FairnessOpportunity(roster,ctx,group,metrics):null;
            foreach(var check in checks)
            {
                var spread=check.Values.Max()-check.Values.Min();
                if(spread<=check.Tolerance||spread-(opportunity?.MinimumSpread(check.Values,check.Weight)??0)<=check.Tolerance)continue;
                yield return Violation([], $"[{group.GroupId}] {check.Name} 편차 {spread} > {check.Tolerance}.", ctx.Days.Select(d => d.Date), metrics.Select(m => m.WorkerId));
            }
        }
    }
}
