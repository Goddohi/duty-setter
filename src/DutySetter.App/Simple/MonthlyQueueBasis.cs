using DutySetter.Domain.Calendar;
using DutySetter.Domain.Model;
using DutySetter.Domain.Rules;

namespace DutySetter.App.Simple;

internal sealed class MonthlyQueueBasis(Settings settings,string yearMonth,IReadOnlyList<RosterCell>? held=null)
{
    internal sealed record Queue(PatternTrack Track,IReadOnlyList<Worker> Candidates,string? Next,Worker? Skipped,
        DateOnly? FirstAssignment,IReadOnlyDictionary<string,DateOnly> FirstEligible,bool FixedOnly);

    private sealed record Availability(DateOnly? FirstAssignment,IReadOnlyDictionary<string,DateOnly> FirstEligible,bool FixedOnly);

    private readonly DateOnly first=DayResolver.MonthStart(yearMonth);
    private readonly IReadOnlyDictionary<string,Worker> workers=settings.Workers.ToDictionary(worker=>worker.Id);
    private readonly IReadOnlyDictionary<string,string> labels=WorkerLabels.For(settings.Workers);
    private readonly Lazy<Settings> assignmentSettings=new(()=>SimpleSettingsMapper.ForSimpleMode(settings));
    private readonly Dictionary<string,Availability> availability=new(StringComparer.Ordinal);
    private IReadOnlyList<ResolvedDay>? days;
    private DateOnly Last=>first.AddMonths(1).AddDays(-1);

    public Queue Resolve(PatternTrack track,StartPositions opening)
    {
        var people=track.QueueWorkerIds.Where(workers.ContainsKey).Select(id=>workers[id]).ToArray();
        var available=Available(track);
        var candidates=people.Where(person=>available.FirstEligible.ContainsKey(person.Id)).ToArray();
        var current=opening.QueueNext.GetValueOrDefault(track.Id)??people.FirstOrDefault()?.Id;
        if(current is not null&&available.FirstEligible.TryGetValue(current,out var eligibleOn)&&eligibleOn==available.FirstAssignment)
            return new(track,candidates,current,null,available.FirstAssignment,available.FirstEligible,available.FixedOnly);
        var skipped=current is null?null:workers.GetValueOrDefault(current);
        int at=Array.FindIndex(people,person=>person.Id==current);
        var next=people.Skip(at+1).Concat(people.Take(at+1)).FirstOrDefault(person=>
            available.FirstEligible.TryGetValue(person.Id,out var date)&&date==available.FirstAssignment);
        return new(track,candidates,next?.Id,skipped,available.FirstAssignment,available.FirstEligible,available.FixedOnly);
    }

    private Availability Available(PatternTrack track)
    {
        if(availability.TryGetValue(track.Id,out var cached))return cached;
        days??=DayResolver.ResolveMonth(yearMonth,assignmentSettings.Value);
        var firstEligible=new Dictionary<string,DateOnly>(StringComparer.Ordinal);
        DateOnly? firstAssignment=null;
        bool hasFixed=false,hasRotation=false;
        foreach(var day in days)
        {
            var demand=day.Tracks.FirstOrDefault(item=>item.TrackId==track.Id);
            if(demand is null)continue;
            foreach(var shift in demand.Demand.Where(shift=>shift.Required>0))
            {
                var (units,seats)=SimpleDutyEligibility.RotationUnits(assignmentSettings.Value,day,track,shift.ShiftTypeId,shift.Required,held);
                hasFixed|=seats<shift.Required;
                hasRotation|=seats>0;
                if(units.Count==0)continue;
                firstAssignment??=day.Date;
                foreach(var person in units.SelectMany(unit=>unit))firstEligible.TryAdd(person,day.Date);
            }
        }
        return availability[track.Id]=new(firstAssignment,firstEligible,hasFixed&&!hasRotation);
    }

    internal static string NoCandidate(Queue queue)=>queue.FixedOnly?
        "고정 배정으로 이 달에 순번 자리가 없습니다.":"이 달에 근무할 사람이 없습니다.";

    public StartPositions Resolve(StartPositions opening,bool preserveLeaveTurns=false)
    {
        Dictionary<string,string>? changed=null;
        foreach(var track in settings.Tracks.Where(track=>track.Form==TrackForm.Queue))
        {
            var turn=Resolve(track,opening);
            if(turn.Next is not { } next||opening.QueueNext.GetValueOrDefault(track.Id)==next)continue;
            // Let the expander pass over unavailable turns when it needs to record leave debt.
            if(preserveLeaveTurns&&opening.QueueNext.TryGetValue(track.Id,out var cursor)&&track.QueueWorkerIds.Contains(cursor)&&
                (track.QueueWorkerIds.Any(id=>workers.GetValueOrDefault(id)?.HasAvailabilityLimit==true) ||
                 track.LeaveTurnPolicy==LeaveTurnPolicy.ReturnFirst&&
                 settings.Rules.Any(rule=>rule.Enabled&&rule.Kind==RuleKind.Unavailable&&rule.Severity==Severity.Required)))continue;
            changed??=opening.QueueNext.ToDictionary(pair=>pair.Key,pair=>pair.Value,StringComparer.Ordinal);
            changed[track.Id]=next;
        }
        return changed is null?opening:opening with {QueueNext=changed};
    }

    public string Label(string id)=>labels.GetValueOrDefault(id)??"미정";
    public string Caption(PatternTrack track)=>settings.ScheduleGrouping==ScheduleGrouping.AllTogether
        ?DisplayNames.Shift(settings.ShiftTypes.FirstOrDefault(type=>type.Id==track.QueueShiftTypeId)):track.Name;

    public string CandidateLabel(Queue queue,Worker person)
    {
        string? from=person.EmploymentStart is { } start&&start>=first?$"{start:M월 d일}":null;
        string? to=person.EmploymentEnd is { } end&&end<=Last?$"{end:M월 d일}":null;
        string period=(from,to) switch
        {
            ({ } a,{ } b)=>$" · {a}~{b}",
            ({ } a,null)=>$" · {a}부터",
            (null,{ } b)=>$" · {b}까지",
            _=>""
        };
        string delayed=queue.FirstEligible[person.Id]!=queue.FirstAssignment
            ?$" · 첫 배정 가능 {queue.FirstEligible[person.Id]:M월 d일}":"";
        return Label(person.Id)+WeekdayHint(queue,person)+period+delayed;
    }

    public string WeekdayHint(Queue queue, Worker person)
    {
        var date=queue.FirstEligible[person.Id];
        var partner=SharedSeats.Partner(assignmentSettings.Value,date,person.Id);
        var other=partner is null?null:workers.GetValueOrDefault(partner);
        if(!person.HasAvailabilityLimit&&other?.HasAvailabilityLimit!=true)return "";
        var days=WeekdayText.Days.Where(day=>person.CanWorkOn(day)&&(other?.CanWorkOn(day)??true));
        string cycle=person.BiweeklyStart is not null||other?.BiweeklyStart is not null?"격주 ":"";
        return $" · {cycle}{WeekdayText.Label(days)}만 가능";
    }

    public string? SkipMessage(Queue queue)
    {
        if(queue.Next is not { } next||queue.Skipped is not { } skipped)return null;
        string reason=skipped.EmploymentEnd<first?"퇴사":skipped.EmploymentStart>Last?"입사 전":
            queue.FirstEligible.ContainsKey(skipped.Id)?"첫 근무일 배정 불가":"이 교대에 배정 불가";
        return $"{Label(skipped.Id)}({reason})를 건너뛰고 {Label(next)}부터";
    }

    public (string? Text,bool FromSavedOrder) SkipNote(Queue current,Queue saved)
    {
        var currentReason=SkipMessage(current);
        var savedReason=SkipMessage(saved);
        return savedReason is not null&&savedReason!=currentReason
            ?($"저장한 순번은 {savedReason}입니다.",true)
            :(currentReason,false);
    }

    public string? DeferredMessage(Queue queue,StartPositions opening)
    {
        var turns=opening.QueueDeferred.GetValueOrDefault(queue.Track.Id)??[];
        if(turns.Count==0)return null;
        var deferred=turns.OrderBy(turn=>turn.FirstSkippedDate).ThenBy(turn=>turn.QueueIndexAtSkip).Select(turn=>
            $"{Label(turn.WorkerId)} ({turn.FirstSkippedDate:yyyy-MM-dd}, "+
            (turn.Reason==DeferredReason.Weekday?"근무 불가 요일)":queue.Candidates.Any(person=>person.Id==turn.WorkerId)?"휴가·근무 불가)":"이번 달 근무 기간 없음)"));
        string suffix=queue.Track.LeaveTurnPolicy==LeaveTurnPolicy.LoseTurn&&turns.All(turn=>turn.Reason==DeferredReason.Leave)?" — 차례를 넘깁니다.":
            turns.Any(turn=>queue.Candidates.Any(person=>person.Id==turn.WorkerId))?" — 근무할 수 있는 날 먼저 배정합니다.":
            " — 이 달 배정에는 포함하지 않습니다.";
        return $"지난달 빠진 차례 {turns.Count}건: "+string.Join(", ",deferred)+suffix;
    }
}
