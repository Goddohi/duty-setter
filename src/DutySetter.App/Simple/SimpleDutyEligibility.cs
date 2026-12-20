using DutySetter.Domain.Model;
using DutySetter.Domain.Calendar;
using DutySetter.Domain.Rules;
namespace DutySetter.App.Simple;

/// <summary>Static eligibility only. This is an opportunity bound, not a complete roster solver.</summary>
internal static class SimpleDutyEligibility
{
    public static IReadOnlyList<IReadOnlyList<string>> Units(Settings s,DateOnly date,string? trackId,string shiftId)
    {
        var track=s.Tracks.FirstOrDefault(t=>t.Id==trackId);
        var members=track is null?s.Workers.OrderBy(w=>w.DisplayOrder).ThenBy(w=>w.Id,StringComparer.Ordinal).Select(w=>w.Id):track.Form==TrackForm.Queue?track.QueueWorkerIds:track.PatternWorkerIds;
        var hard=s.Rules.Where(r=>r.Enabled&&r.Severity==Severity.Required).ToArray();
        bool leave=hard.Any(r=>r.Kind==RuleKind.Unavailable);
        var allowed=hard.Select(r=>r.Params).OfType<AllowedWorkersParams>().Where(p=>p.ShiftTypeId==shiftId).ToArray();
        var ids=members.Where(id=>s.Workers.FirstOrDefault(w=>w.Id==id) is {Archived:false} worker&&EmploymentPeriod.Contains(worker,date)&&(!leave||!worker.UnavailableDates.Contains(date))&&allowed.All(p=>p.WorkerIds.Contains(id))).ToArray();
        if(!SharedSeats.Enabled(s))return ids.Select(id=>(IReadOnlyList<string>)new[]{id}).ToArray();
        var eligible=ids.ToHashSet(StringComparer.Ordinal);
        return SharedSeats.Units(s,date,ids).Where(unit=>unit.All(eligible.Contains)).ToArray();
    }
    public static string Key(IReadOnlyList<string> unit)=>string.Join("|",unit.Order(StringComparer.Ordinal));
}
