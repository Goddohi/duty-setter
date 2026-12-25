using DutySetter.Domain.Model;
using DutySetter.Domain.Calendar;
using DutySetter.Domain.Rules;
using DutySetter.Engine;
using DutySetter.Engine.Sequential;
namespace DutySetter.App.Simple;

/// <summary>Static eligibility only. This is an opportunity bound, not a complete roster solver.</summary>
internal static class SimpleDutyEligibility
{
    public static IReadOnlyList<IReadOnlyList<string>> Units(Settings s,DateOnly date,string? trackId,string shiftId)
    {
        var track=s.Tracks.FirstOrDefault(t=>t.Id==trackId);
        var members=track is null?s.Workers.OrderBy(w=>w.DisplayOrder).ThenBy(w=>w.Id,StringComparer.Ordinal).Select(w=>w.Id):track.Form==TrackForm.Queue?track.QueueWorkerIds:track.PatternWorkerIds;
        var slot=new DutySetter.Engine.Ports.DemandSlot(date,trackId,shiftId,0);
        var ids=members.Where(id=>s.Workers.FirstOrDefault(w=>w.Id==id) is { } worker&&EngineContext.Available(s,worker,slot)).ToArray();
        if(!SharedSeats.Enabled(s))return ids.Select(id=>(IReadOnlyList<string>)new[]{id}).ToArray();
        var eligible=ids.ToHashSet(StringComparer.Ordinal);
        return SharedSeats.Units(s,date,ids).Where(unit=>unit.All(eligible.Contains)).ToArray();
    }
    public static string Key(IReadOnlyList<string> unit)=>string.Join("|",unit.Order(StringComparer.Ordinal));

    public static (IReadOnlyList<IReadOnlyList<string>> Units,int Seats) RotationUnits(Settings settings, ResolvedDay day,
        PatternTrack track, string shift, int seats,IReadOnlyList<RosterCell>? held=null)
    {
        return FixedWeekdays.RotationSeats(settings,day,track,shift,seats,held??[]);
    }
}
