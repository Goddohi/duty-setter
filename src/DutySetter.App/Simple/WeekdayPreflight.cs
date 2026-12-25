using DutySetter.Domain.Calendar;
using DutySetter.Domain.Model;
using DutySetter.Domain.Rules;
using DutySetter.Engine;
using DutySetter.Engine.Ports;
using DutySetter.Engine.Sequential;

namespace DutySetter.App.Simple;

internal static class WeekdayPreflight
{
    public sealed record Notice(string Title,string Detail,string Page,string Action);

    public static IReadOnlyList<Notice> Check(Settings settings,string month,StartPositions opening,CancellationToken token,
        IReadOnlyList<RosterCell>? dateLocks=null)
    {
        var notices=new List<Notice>();
        var s=SimpleSettingsMapper.ForSimpleMode(settings);
        bool shiftLimits=s.Workers.Any(w=>!w.Archived&&w.AvailableShiftTypeIds is not null);
        if(!shiftLimits&&!s.Workers.Any(w=>w.HasAvailabilityLimit)&&!s.Rules.Any(r=>r.Kind==RuleKind.FixedWeekday))return notices;
        var labels=WorkerLabels.For(s.Workers);
        var people=s.Workers.ToDictionary(w=>w.Id);
        var ctx=EngineContext.Create(new GenerateInput(month,s,opening),s,opening,[]);
        foreach(var rule in s.Rules.Where(r=>r.Enabled).Select(r=>r.Params).OfType<WorkRelationParams>().Where(p=>p.SharedSlot))
        {
            if(!people.TryGetValue(rule.WorkerA,out var a)||!people.TryGetValue(rule.WorkerB,out var b))continue;
            var dates=ctx.Days.Where(day=>day.Working&&day.Date>=(rule.From??DateOnly.MinValue)&&day.Date<=(rule.To??DateOnly.MaxValue)).ToArray();
            if(dates.Length==0)continue;
            if(!dates.Any(day=>a.CanWorkOn(day.Date,s.WeekStart)&&b.CanWorkOn(day.Date,s.WeekStart)))
                notices.Add(new("같이 근무할 요일이 없습니다",$"{labels[a.Id]} · {labels[b.Id]}의 가능 요일을 확인해 주세요.","Workers","명단으로 이동"));
            else if(shiftLimits&&(a.AvailableShiftTypeIds is not null||b.AvailableShiftTypeIds is not null)&&
                !dates.Any(day=>a.CanWorkOn(day.Date,s.WeekStart)&&b.CanWorkOn(day.Date,s.WeekStart)&&
                    day.Tracks.SelectMany(track=>track.Demand).Any(demand=>demand.Required>0&&
                    EngineContext.Members(s,new DemandSlot(day.Date,demand.TrackId,demand.ShiftTypeId,0))
                        .Select(worker=>worker.Id).Intersect(new[]{a.Id,b.Id}).Count()==2&&
                    ShiftEligibility.Allows(s,a,demand.ShiftTypeId)&&ShiftEligibility.Allows(s,b,demand.ShiftTypeId))))
                notices.Add(new("같이 근무할 유형이 없습니다",$"{labels[a.Id]} · {labels[b.Id]}의 가능 근무를 확인해 주세요.","Workers","명단으로 이동"));
        }
        var opportunities=(from day in ctx.Days
                      from track in day.Tracks
                      from demand in track.Demand
                      where demand.Required>0
                      let configured=s.Tracks.FirstOrDefault(t=>t.Id==track.TrackId)
                      let supply=configured is null?(SimpleDutyEligibility.Units(s,day.Date,demand.TrackId,demand.ShiftTypeId),demand.Required):
                          SimpleDutyEligibility.RotationUnits(s,day,configured,demand.ShiftTypeId,demand.Required,dateLocks)
                      select (day.Date,Demand:demand,Units:supply.Item1,Seats:supply.Item2)).ToArray();
        var shortages=opportunities.Where(item=>item.Units.Count<item.Seats);
        var activeTypes=shiftLimits?ShiftEligibility.ActiveTypes(s):Array.Empty<ShiftType>();
        string ShiftName(string id)=>ShiftAvailabilityUi.Label(activeTypes,s.ShiftTypes.FirstOrDefault(type=>type.Id==id));
        foreach(var missing in shiftLimits?shortages.DistinctBy(item=>item.Demand.ShiftTypeId):shortages.Take(1))
        {
            var title="근무 가능한 인원이 부족합니다";
            var detail=$"{DisplayNames.Date(missing.Date)} {ShiftName(missing.Demand.ShiftTypeId)} · 필요 {missing.Seats}자리, 가능 {missing.Units.Count}자리";
            if(shiftLimits)
            {
                var members=EngineContext.Members(s,new DemandSlot(missing.Date,missing.Demand.TrackId,missing.Demand.ShiftTypeId,0))
                    .Select(worker=>worker.Id).ToHashSet(StringComparer.Ordinal);
                bool paired=SharedSeats.Active(s,missing.Date).Any(pair=>members.Contains(pair.WorkerA)&&members.Contains(pair.WorkerB));
                title=$"{ShiftName(missing.Demand.ShiftTypeId)} 근무에 {missing.Seats-missing.Units.Count}{(paired?"자리가":"명이")} 더 필요합니다";
                detail=$"{DisplayNames.Date(missing.Date)} · {ShiftName(missing.Demand.ShiftTypeId)} {missing.Seats}자리, 가능 {missing.Units.Count}{(paired?"자리":"명")}";
            }
            notices.Add(new(title,detail,"Workers",shiftLimits?"가능 근무 보기":"명단으로 이동"));
        }
        if(shiftLimits)
            foreach(var group in opportunities.GroupBy(item=>(item.Demand.TrackId,item.Demand.ShiftTypeId)))
            {
                var confined=group.Where(item=>item.Seats==1&&item.Units.Count==1&&item.Units[0].Count==1)
                    .GroupBy(item=>item.Units[0][0]);
                foreach(var person in confined.Where(run=>run.Select(item=>item.Date).Distinct().Count()>1))
                {
                    var start=person.Min(item=>item.Date);
                    var end=person.Max(item=>item.Date);
                    var shift=ShiftName(group.Key.ShiftTypeId);
                    notices.Add(new($"{shift} 근무가 {labels[person.Key]}에게 몰립니다",
                        $"{start:M월 d일}~{end:M월 d일} · {shift} {person.Count()}회는 {labels[person.Key]}만 가능",
                        "Workers","명단 보기"));
                }
            }

        if(s.Tracks.Any(t=>t.Form!=TrackForm.Queue))return notices;
        var first=DayResolver.MonthStart(month);
        var monthEnd=first.AddMonths(1).AddDays(-1);
        DateOnly StartOfWeek(DateOnly date)=>date.AddDays(-((7+(int)date.DayOfWeek-(int)s.WeekStart)%7));
        var weekEnd=StartOfWeek(monthEnd).AddDays(6);
        var nextDays=DayResolver.ResolveMonth(first.AddMonths(1).ToString("yyyy-MM",System.Globalization.CultureInfo.InvariantCulture),s)
            .TakeWhile(day=>day.Date<=weekEnd);
        var trial=SequentialExpander.Expand(ctx with {Days=ctx.Days.Concat(nextDays).ToArray()},token,dateLocks);
        var warned=new HashSet<(string? Track,string? Worker)>();
        if(shiftLimits)
            foreach(var opportunity in opportunities)
                if(opportunity.Demand.TrackId is { } id)
                {
                    var day=ctx.Days.First(item=>item.Date==opportunity.Date);
                    foreach(var fixedTurn in FixedWeekdayRules.ForDay(s,id,day.Date,day.ActualClass))
                    {
                        var partner=SharedSeats.Partner(s,day.Date,fixedTurn.WorkerId);
                        var shift=opportunity.Demand.ShiftTypeId;
                        if(ShiftEligibility.Allows(s,people[fixedTurn.WorkerId],shift)&&
                            (partner is null||ShiftEligibility.Allows(s,people[partner],shift)))continue;
                        if(warned.Add((id,fixedTurn.WorkerId)))
                            notices.Add(new($"{ShiftName(shift)} 고정 담당을 확인하세요.",
                                $"{DisplayNames.Date(day.Date)} · {labels[fixedTurn.WorkerId]} 님 또는 함께 근무하는 사람이 이 근무를 맡을 수 없습니다.",
                                "Workers","고정 담당 확인"));
                    }
                }
        foreach(var fallback in trial.Cells.Where(c=>c.Date<=monthEnd&&!c.IsDateLocked&&c.FixedReplacementFor is not null)
                    .GroupBy(c=>(c.TrackId,c.FixedReplacementFor)).Select(group=>group.First()))
            if(warned.Add((fallback.TrackId,fallback.FixedReplacementFor)))
                notices.Add(new("고정 담당을 순번으로 대체합니다",$"{DisplayNames.Date(fallback.Date)} · {labels[fallback.FixedReplacementFor!]} 님이 근무할 수 없습니다.","Workers","고정 담당 확인"));
        var pending=new Dictionary<(string Track,string Worker),DateOnly>();
        foreach(var (track,turns) in opening.QueueDeferred)
            foreach(var turn in turns.Where(turn=>turn.Reason==DeferredReason.Weekday))pending[(track,turn.WorkerId)]=turn.FirstSkippedDate;
        var crossed=new HashSet<string>(StringComparer.Ordinal);
        foreach(var e in trial.Events.Where(e=>e.DeferredReason==DeferredReason.Weekday))
        {
            var key=(e.TrackId,e.WorkerId);
            if(e.Kind==TurnEventKind.Deferred)
            {
                if(e.Date<=monthEnd)pending.TryAdd(key,e.Date);
                continue;
            }
            if(pending.Remove(key,out var from)&&e.Kind==TurnEventKind.Fulfilled&&StartOfWeek(from)<StartOfWeek(e.Date))crossed.Add(e.WorkerId);
        }
        crossed.UnionWith(pending.Keys.Select(key=>key.Worker));
        if(crossed.Count>0)
            notices.Add(new("다음 주로 이어지는 차례가 있습니다",
                $"{string.Join(" · ",crossed.Order(StringComparer.Ordinal).Select(id=>labels.GetValueOrDefault(id)??"근무자"))} · {first:M월} 순번을 점검한 결과입니다.",
                "Workers","가능 요일 확인"));
        return notices;
    }
}
