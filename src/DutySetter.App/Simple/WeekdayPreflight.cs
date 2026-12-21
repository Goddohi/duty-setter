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
        if(!s.Workers.Any(w=>w.HasAvailabilityLimit)&&!s.Rules.Any(r=>r.Kind==RuleKind.FixedWeekday))return notices;
        var labels=WorkerLabels.For(s.Workers);
        var people=s.Workers.ToDictionary(w=>w.Id);
        var ctx=EngineContext.Create(new GenerateInput(month,s,opening),s,opening,[]);
        foreach(var rule in s.Rules.Where(r=>r.Enabled).Select(r=>r.Params).OfType<WorkRelationParams>().Where(p=>p.SharedSlot))
        {
            if(!people.TryGetValue(rule.WorkerA,out var a)||!people.TryGetValue(rule.WorkerB,out var b))continue;
            var dates=ctx.Days.Where(day=>day.Working&&day.Date>=(rule.From??DateOnly.MinValue)&&day.Date<=(rule.To??DateOnly.MaxValue)).ToArray();
            if(dates.Length==0||dates.Any(day=>a.CanWorkOn(day.Date,s.WeekStart)&&b.CanWorkOn(day.Date,s.WeekStart)))continue;
            notices.Add(new("같이 근무할 요일이 없습니다",$"{labels[a.Id]} · {labels[b.Id]}의 가능 요일을 확인해 주세요.","Workers","명단으로 이동"));
        }
        var shortages=from day in ctx.Days
                      from track in day.Tracks
                      from demand in track.Demand
                      where demand.Required>0
                      let configured=s.Tracks.FirstOrDefault(t=>t.Id==track.TrackId)
                      let supply=configured is null?(SimpleDutyEligibility.Units(s,day.Date,demand.TrackId,demand.ShiftTypeId),demand.Required):
                          SimpleDutyEligibility.RotationUnits(s,day,configured,demand.ShiftTypeId,demand.Required,dateLocks)
                      where supply.Item1.Count<supply.Item2
                      select (day.Date,Demand:demand,Units:supply.Item1.Count,Seats:supply.Item2);
        var firstShortage=shortages.FirstOrDefault();
        if(firstShortage.Demand is { } missing)
            notices.Add(new("근무 가능한 인원이 부족합니다",
                $"{DisplayNames.Date(firstShortage.Date)} {DisplayNames.Shift(s.ShiftTypes.FirstOrDefault(t=>t.Id==missing.ShiftTypeId))} · 필요 {firstShortage.Seats}자리, 가능 {firstShortage.Units}자리",
                "Workers","명단으로 이동"));

        if(s.Tracks.Any(t=>t.Form!=TrackForm.Queue))return notices;
        var first=DayResolver.MonthStart(month);
        var monthEnd=first.AddMonths(1).AddDays(-1);
        DateOnly StartOfWeek(DateOnly date)=>date.AddDays(-((7+(int)date.DayOfWeek-(int)s.WeekStart)%7));
        var weekEnd=StartOfWeek(monthEnd).AddDays(6);
        var nextDays=DayResolver.ResolveMonth(first.AddMonths(1).ToString("yyyy-MM",System.Globalization.CultureInfo.InvariantCulture),s)
            .TakeWhile(day=>day.Date<=weekEnd);
        var trial=SequentialExpander.Expand(ctx with {Days=ctx.Days.Concat(nextDays).ToArray()},token,dateLocks);
        foreach(var fallback in trial.Cells.Where(c=>c.Date<=monthEnd&&!c.IsDateLocked&&c.FixedReplacementFor is not null)
                    .GroupBy(c=>(c.TrackId,c.FixedReplacementFor)).Select(group=>group.First()))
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
