using DutySetter.Domain.Determinism;

namespace DutySetter.Domain.Metrics;

public record FairnessGroup(string GroupId, IReadOnlyList<string> MemberWorkerIds, IReadOnlyList<DayDemand> Demand);

public static class FairnessGroupBuilder
{
    public static IReadOnlyList<FairnessGroup> Build(Settings settings, string yearMonth)
    {
        var demands = DayResolver.ResolveMonth(yearMonth, settings).SelectMany(d => d.Tracks).SelectMany(t => t.Demand)
            .Where(d => d.Required > 0).Distinct().OrderBy(d => d.TrackId, StringComparer.Ordinal).ThenBy(d => d.ShiftTypeId, StringComparer.Ordinal);
        var partitions = new Dictionary<string, (string[] Members, List<DayDemand> Demands)>(StringComparer.Ordinal);
        foreach (var d in demands)
        {
            var track = settings.Tracks.FirstOrDefault(t => t.Id == d.TrackId);
            IEnumerable<string> members = track is null ? settings.Workers.Where(w => !w.Archived).Select(w => w.Id)
                : track.Form == TrackForm.Queue ? track.QueueWorkerIds : track.PatternWorkerIds;
            var ids = members.Where(id => settings.Workers.Any(w => w.Id == id && !w.Archived&&ShiftEligibility.Allows(settings,w,d.ShiftTypeId)))
                .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
            var key = string.Join('|', ids);
            if (!partitions.TryGetValue(key, out var group)) group = (ids, []);
            group.Demands.Add(d); partitions[key] = group;
        }
        return partitions.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => new FairnessGroup(StableHash.Hex(p.Key), p.Value.Members, p.Value.Demands.Distinct().ToArray())).ToArray();
    }
    public static IReadOnlyList<string> ComparableMembers(FairnessGroup group, EvaluationContext ctx)
    {
        var settings=ctx.Settings;
        bool restricted=settings.Workers.Any(w=>!w.Archived&&w.AvailableShiftTypeIds is not null);
        bool leave=restricted&&settings.Rules.Any(rule=>rule is {Enabled:true,Severity:Severity.Required,Kind:RuleKind.Unavailable});
        bool Available(Worker worker,DateOnly date)=>!worker.Archived&&EmploymentPeriod.Contains(worker,date)&&
            worker.CanWorkOn(date,settings.WeekStart)&&(!leave||!worker.UnavailableDates.Contains(date));
        return group.MemberWorkerIds.Where(id=>
        {
            var worker=settings.Workers.First(w=>w.Id==id);
            return ctx.Days.Any(day=>Available(worker,day.Date)&&day.Tracks.SelectMany(track=>track.Demand)
                .Any(demand=>demand.Required>0&&group.Demand.Any(member=>member.TrackId==demand.TrackId&&member.ShiftTypeId==demand.ShiftTypeId)&&
                    (!restricted||EligibleDemand(settings,group,worker,day.Date,demand,leave))));
        }).ToArray();
    }

    internal static bool EligibleDemand(Settings settings,FairnessGroup group,Worker worker,DateOnly date,DayDemand demand,bool applyLeave)
    {
        bool Allows(Worker person)=>group.MemberWorkerIds.Contains(person.Id)&&!person.Archived&&
            EmploymentPeriod.Contains(person,date)&&person.CanWorkOn(date,settings.WeekStart)&&
            (!applyLeave||!person.UnavailableDates.Contains(date))&&ShiftEligibility.Allows(settings,person,demand.ShiftTypeId);
        var track=settings.Tracks.FirstOrDefault(item=>item.Id==demand.TrackId);
        bool IsMember(string id)=>track is null||(track.Form==TrackForm.Queue?track.QueueWorkerIds:track.PatternWorkerIds).Contains(id);
        if(!IsMember(worker.Id)||!Allows(worker))return false;
        var partner=SharedSeats.Partner(settings,date,worker.Id);
        return partner is null||IsMember(partner)&&settings.Workers.Any(other=>other.Id==partner&&Allows(other));
    }
}
