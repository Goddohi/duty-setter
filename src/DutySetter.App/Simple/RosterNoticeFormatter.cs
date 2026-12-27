using System.Globalization;
using System.Text.RegularExpressions;
using DutySetter.Domain.Calendar;
using DutySetter.Domain.Metrics;
using DutySetter.Domain.Model;
using DutySetter.Domain.Rules;
namespace DutySetter.App.Simple;

public static class RosterNoticeFormatter
{
    public static string Clean(string message,Settings settings)
    {
        foreach(var worker in settings.Workers)message=message.Replace(worker.Id,worker.Name,StringComparison.OrdinalIgnoreCase);
        foreach(var shift in settings.ShiftTypes)message=message.Replace(shift.Id,DisplayNames.Shift(shift),StringComparison.OrdinalIgnoreCase);
        foreach(var track in settings.Tracks)message=message.Replace(track.Id,DisplayNames.Strip(track.Name),StringComparison.OrdinalIgnoreCase);
        message=Regex.Replace(message,@"\[[0-9a-f]{16}\]|[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}","",RegexOptions.IgnoreCase);
        message=Regex.Replace(message,@"\[(\d{4}-\d{2}-\d{2})\]",m=>DateOnly.TryParseExact(m.Groups[1].Value,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date)?DisplayNames.Date(date):m.Groups[1].Value);
        message=Regex.Replace(message,@"편차 ([\d.]+) > ([\d.]+)","차이 $1 (기준 $2)");
        return message.Replace("같이/따로 조건","같이 근무 조건",StringComparison.Ordinal).Replace(">=","이상",StringComparison.Ordinal).Replace("<=","이하",StringComparison.Ordinal).Replace(">","초과",StringComparison.Ordinal).Replace("<","미만",StringComparison.Ordinal).Trim();
    }
    public static string GroupKey(RuleKind kind)=>kind is RuleKind.Fairness or RuleKind.DayBalance?"Fairness":kind.ToString();
    public static string GroupName(RuleKind kind)=>kind switch {
        RuleKind.Fairness or RuleKind.DayBalance=>"근무 횟수",RuleKind.DailyStaffing=>"채우지 못한 자리",
        RuleKind.WorkRelation=>"같이 근무",RuleKind.Unavailable=>"근무 가능일",RuleKind.ShiftSpecific or RuleKind.MinRestHours or RuleKind.MaxConsecutiveWork=>"휴식과 근무 시간",
        RuleKind.PatternOrder or RuleKind.PatternRunLength=>"이어갈 차례",_=>"근무 조건"};
    public static string Message(DraftRoster draft,Violation violation)
    {
        if(violation.Kind is RuleKind.Fairness or RuleKind.DayBalance && Fairness(draft,violation) is { } fairness)return fairness;
        var message=Clean(violation.MessageKo,draft.Snapshot.Settings);
        if(violation.RuleId=="TIME_OVERLAP"&&violation.Dates.Count>1)
            message=string.Join(" · ",violation.Dates.Select(DisplayNames.Date))+" 근무가 이어집니다. "+message;
        if(violation.Kind==RuleKind.DailyStaffing)message=Regex.Replace(message,@"(\d+)명","$1자리");
        var names=violation.WorkerIds.Select(id=>draft.Snapshot.Settings.Workers.FirstOrDefault(w=>w.Id==id)?.Name).OfType<string>().Where(name=>!message.Contains(name,StringComparison.Ordinal)).Take(2).ToArray();
        return names.Length==0?message:string.Join(" · ",names)+": "+message;
    }
    private static string? Fairness(DraftRoster draft,Violation violation)
    {
        var s=draft.Snapshot.Settings;var groups=FairnessGroupBuilder.Build(s,draft.YearMonth);
        var raw=violation.MessageKo;int end=raw.IndexOf(']');var groupId=raw.StartsWith('[')&&end>0?raw[1..end]:null;
        var group=groups.FirstOrDefault(g=>g.GroupId==groupId)??groups.FirstOrDefault(g=>violation.WorkerIds.All(g.MemberWorkerIds.Contains));if(group is null)return null;
        string? type=s.ShiftTypes.FirstOrDefault(t=>raw.Contains("유형별:"+t.Id,StringComparison.Ordinal))?.Id;
        var trackNames=group.Demand.Where(d=>type is null||d.ShiftTypeId==type)
            .Select(d=>s.Tracks.FirstOrDefault(t=>t.Id==d.TrackId)?.Name).OfType<string>().Distinct().ToArray();
        string scope=string.Join(" · ",trackNames);
        if(violation.Kind==RuleKind.DayBalance)
            return (scope.Length>0?scope+" · ":"")+Clean(raw,s);
        var ctx=new EvaluationContext(draft.YearMonth,s,DayResolver.HolidayDates(s),DayResolver.ResolveMonth(draft.YearMonth,s),draft.Snapshot.OpeningPositions,[],draft.Snapshot.OpeningBaselines,groups);
        var metrics=FairnessMetrics.Calculate(new RosterView(draft.Cells),ctx,group,s.Carry==CarryMode.Equalize);if(metrics.Count<2)return null;
        bool hours=raw.Contains("근무 시간",StringComparison.Ordinal),weekend=raw.Contains("주말·공휴일",StringComparison.Ordinal);
        decimal Value(WorkerMetrics m)=>type is not null?m.PerShift.GetValueOrDefault(type):hours?m.Hours:weekend?m.WeekendHoliday:m.TotalShifts;
        var ordered=metrics.OrderByDescending(Value).ThenBy(m=>s.Workers.First(w=>w.Id==m.WorkerId).DisplayOrder).ToArray();var high=ordered[0];var low=ordered[^1];
        string Number(decimal n)=>n.ToString("0.##",CultureInfo.GetCultureInfo("ko-KR"));string Name(string id)=>s.Workers.First(w=>w.Id==id).Name;
        var caption=type is not null?DisplayNames.Shift(s.ShiftTypes.First(t=>t.Id==type))+" 근무 횟수":hours?"근무 시간":weekend?"휴일 근무 횟수":"근무 횟수";
        if(scope.Length>0)
        {
            if(type is not null && trackNames.All(n=>n.EndsWith(DisplayNames.Shift(s.ShiftTypes.First(t=>t.Id==type)),StringComparison.Ordinal)))
                caption="근무 횟수";
            caption=scope+" "+caption;
        }
        bool cumulative=s.Carry==CarryMode.Equalize&&ctx.Ledger.Any(l=>l.GroupId==group.GroupId&&l.Baselines.Count>0);
        caption=(cumulative?"누적 · ":"이번 달 · ")+caption;
        string unit=hours?"시간":"회";
        return $"{caption} 차이 {Number(Value(high)-Value(low))}{unit}: {Name(high.WorkerId)} {Number(Value(high))}{unit} · {Name(low.WorkerId)} {Number(Value(low))}{unit}";
    }
    public static string Confirmation(DraftRoster draft,IReadOnlyList<Violation> violations, IReadOnlyList<string>? impact = null)
    {
        var shortages=RosterGuidance.Missing(draft);var messages=shortages.Select(s=>s.Message).Concat(violations.Where(v=>!(shortages.Count>0&&v.Kind==RuleKind.DailyStaffing&&v.Cells.Any(c=>c.WorkerId is null))).Select(v=>Message(draft,v))).Distinct(StringComparer.Ordinal).ToArray();
        var following = impact is { Count: > 0 } ? string.Join("\n\n",impact) + "\n\n" : "";
        return following+$"확정 전 확인할 항목 {messages.Length}개입니다.\n"+string.Join("\n",messages.Take(10))+(messages.Length>10?"\n나머지 항목은 확인할 목록에서 볼 수 있습니다.":"")+"\n이 내용으로 확정할까요?";
    }
}
