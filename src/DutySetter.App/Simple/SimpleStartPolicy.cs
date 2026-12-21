using DutySetter.Domain.Calendar;
using DutySetter.Domain.Model;
using DutySetter.Domain.Rules;
namespace DutySetter.App.Simple;

/// <summary>Queue correspondence compares roles and membership, not display order or names.</summary>
public static class SimpleStartPolicy
{
    private sealed record QueuePlan(PatternTrack Track,IReadOnlyList<IReadOnlyList<string>> Units,int Needed,HashSet<DateOnly> Dates);
    public static bool Corresponds(Settings before,Settings after,PatternTrack track)
    {
        var old=before.Tracks.FirstOrDefault(t=>t.Id==track.Id&&t.Form==TrackForm.Queue);
        if(old is null||old.QueueShiftTypeId!=track.QueueShiftTypeId||old.PeoplePerDay!=track.PeoplePerDay||!old.DayClasses.ToHashSet().SetEquals(track.DayClasses)||!old.QueueWorkerIds.ToHashSet().SetEquals(track.QueueWorkerIds))return false;
        var a=before.ShiftTypes.FirstOrDefault(t=>t.Id==old.QueueShiftTypeId);var b=after.ShiftTypes.FirstOrDefault(t=>t.Id==track.QueueShiftTypeId);
        if(a is null||b is null||a.Start!=b.Start||a.End!=b.End||a.Hours!=b.Hours)return false;
        foreach(var id in track.QueueWorkerIds){var x=before.Workers.FirstOrDefault(w=>w.Id==id);var y=after.Workers.FirstOrDefault(w=>w.Id==id);if(x is null||y is null||x.Archived!=y.Archived||x.EmploymentStart!=y.EmploymentStart||x.EmploymentEnd!=y.EmploymentEnd)return false;}
        string[] Pairs(Settings s)=>s.Rules.Where(r=>r.Enabled).Select(r=>r.Params).OfType<WorkRelationParams>().Where(p=>p.Relation==RelationKind.Together&&(track.QueueWorkerIds.Contains(p.WorkerA)||track.QueueWorkerIds.Contains(p.WorkerB))).Select(p=>string.Join("|",new[]{p.WorkerA,p.WorkerB}.Order(StringComparer.Ordinal))+"|"+p.From+"|"+p.To+"|"+p.SharedSlot).Order(StringComparer.Ordinal).ToArray();
        return Pairs(before).SequenceEqual(Pairs(after));
    }
    public static StartPositions Recommend(Settings settings,string month,StartPositions opening,IReadOnlySet<string>? changed=null,
        IReadOnlyList<RosterCell>? dateLocks=null)
    {
        settings=SimpleSettingsMapper.ForSimpleMode(settings);
        var next=opening.QueueNext.ToDictionary(p=>p.Key,p=>p.Value);
        var days=DayResolver.ResolveMonth(month,settings);
        var plans=new List<QueuePlan>();
        foreach(var track in settings.Tracks.Where(t=>t.Form==TrackForm.Queue))
        {
            var active=days.Where(day=>day.Tracks.Any(t=>t.TrackId==track.Id&&t.Demand.Any(demand=>demand.Required>0))).ToArray();
            foreach(var day in active)
            {
                int needed=day.Tracks.Single(t=>t.TrackId==track.Id).Demand.Sum(demand=>demand.Required);
                var (units,seats)=SimpleDutyEligibility.RotationUnits(settings,day,track,track.QueueShiftTypeId!,needed,dateLocks);
                if(units.Count==0)continue;
                plans.Add(new(track,units,seats,active.Select(item=>item.Date).ToHashSet()));
                break;
            }
        }
        var used=new List<(QueuePlan Plan,IReadOnlyList<string> Unit)>();
        void Reserve(QueuePlan plan,int start){for(int i=0;i<Math.Min(plan.Needed,plan.Units.Count);i++)used.Add((plan,plan.Units[(start+i)%plan.Units.Count]));}
        // Reserve preserved queues first, including ones displayed after a changed queue.
        foreach(var plan in plans.Where(p=>changed is not null&&!changed.Contains(p.Track.Id)))
        {int at=plan.Units.ToList().FindIndex(u=>u.Contains(next.GetValueOrDefault(plan.Track.Id)??""));if(at>=0)Reserve(plan,at);}
        foreach(var plan in plans.Where(p=>changed is null||changed.Contains(p.Track.Id)))
        {
            int selected=0;
            for(int start=0;start<plan.Units.Count;start++)
            {
                bool blocked=false;for(int i=0;i<Math.Min(plan.Needed,plan.Units.Count)&&!blocked;i++)
                {var unit=plan.Units[(start+i)%plan.Units.Count];blocked=used.Any(p=>p.Plan.Dates.Overlaps(plan.Dates)&&p.Unit.Intersect(unit).Any());}
                if(!blocked){selected=start;break;}
            }
            next[plan.Track.Id]=plan.Units[selected][0];Reserve(plan,selected);
        }
        return opening with {QueueNext=next};
    }
}
