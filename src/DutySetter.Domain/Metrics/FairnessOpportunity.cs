namespace DutySetter.Domain.Metrics;

internal sealed class FairnessOpportunity(RosterView roster,EvaluationContext ctx,FairnessGroup group,IReadOnlyList<WorkerMetrics> metrics)
{
    private readonly bool leave=ctx.Settings.Rules.Any(rule=>rule is {Enabled:true,Severity:Severity.Required,Kind:RuleKind.Unavailable});
    private readonly int dailyLimit=ctx.Settings.AllowMultipleShiftsPerDay?ctx.Settings.MaxShiftsPerDay:1;

    private bool InGroup(string? track,string? shift)=>group.Demand.Any(demand=>demand.TrackId==track&&demand.ShiftTypeId==shift);

    public decimal MinimumSpread(decimal[] totals,Func<DateOnly,string,decimal> weight)
    {
        // Shift counts are whole units and shift hours are stored in half-hours.
        static long Units(decimal value)=>(long)(value*2);
        var lower=new long[metrics.Count];var upper=new long[metrics.Count];
        for(int i=0;i<metrics.Count;i++)
        {
            var worker=ctx.Settings.Workers.First(person=>person.Id==metrics[i].WorkerId);
            var worked=roster.ForWorker(worker.Id).ToArray();
            var cells=worked.Where(cell=>InGroup(cell.TrackId,cell.ShiftTypeId)).ToArray();
            var fixedByDate=worked.Where(cell=>cell.CountsAsFixed).ToLookup(cell=>cell.Date);
            var carry=totals[i]-cells.Sum(cell=>weight(cell.Date,cell.ShiftTypeId!));
            var fixedWork=cells.Where(cell=>cell.CountsAsFixed).Sum(cell=>weight(cell.Date,cell.ShiftTypeId!));
            var opportunity=fixedWork+ctx.Days.Sum(day=>
            {
                var reserved=fixedByDate[day.Date];
                int remaining=dailyLimit-reserved.Count();
                if(remaining<=0)return 0;
                return day.Tracks.SelectMany(track=>track.Demand)
                    .Where(demand=>demand.Required>0&&InGroup(demand.TrackId,demand.ShiftTypeId)&&
                        !reserved.Any(cell=>cell.ShiftTypeId==demand.ShiftTypeId)&&
                        FairnessGroupBuilder.EligibleDemand(ctx.Settings,group,worker,day.Date,demand,leave))
                    .Select(demand=>demand.ShiftTypeId).Distinct(StringComparer.Ordinal)
                    .Select(shift=>weight(day.Date,shift)).OrderDescending().Take(remaining).Sum();
            });
            lower[i]=Units(carry+fixedWork);
            upper[i]=Units(Math.Max(totals[i],carry+opportunity));
        }
        long total=totals.Sum(Units);
        long cap=upper.Max();
        // Conserve the actual amount of work while bounding each person's attainable result.
        long leastMaximum=Math.Max(lower.Max(),LeastCeiling(upper,total));
        long greatestMinimum=Math.Min(upper.Min(),cap-LeastCeiling(lower.Select(value=>cap-value).ToArray(),cap*lower.Length-total));
        return Math.Max(0,leastMaximum-greatestMinimum)/2m;
    }

    private static long LeastCeiling(long[] caps,long total)
    {
        long low=0,high=caps.Max();
        while(low<high)
        {
            long mid=low+(high-low)/2;
            if(caps.Sum(cap=>Math.Min(cap,mid))>=total)high=mid;
            else low=mid+1;
        }
        return low;
    }
}
