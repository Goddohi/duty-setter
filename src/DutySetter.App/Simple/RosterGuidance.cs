using DutySetter.Domain.Calendar;
using DutySetter.Domain.Model;
using DutySetter.Domain.Rules;
namespace DutySetter.App.Simple;

public static class RosterGuidance
{
    private sealed record Guidance(IReadOnlyList<Shortage> Missing,string? Hint);
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<DraftRoster,Guidance> Cache=new();
    private static Guidance For(DraftRoster draft)=>Cache.GetValue(draft,d=>{var missing=CalculateMissing(d);return new(missing,CalculateHint(d,missing));});
    public static void Prepare(DraftRoster draft)=>For(draft);
    public static IReadOnlyList<Shortage> Missing(DraftRoster draft)=>For(draft).Missing;
    public static string? Hint(DraftRoster draft,IReadOnlyList<Shortage> missing)=>For(draft).Hint;
    public sealed record Shortage(string Shift,DateOnly Date,string? TrackId,string ShiftId,int Seats,int Days)
    {
        internal IReadOnlyList<(DateOnly Date,string Track,string Shift)> Locations { get; init; } = [];
        public string Message=>$"{Shift} {Seats}자리를 채우지 못했습니다({Days}일)";
    }
    private static IReadOnlyList<Shortage> CalculateMissing(DraftRoster draft)
    {
        var s=draft.Snapshot.Settings;
        var assigned=new Dictionary<(DateOnly Date,string Track,string Shift),int>();
        foreach(var unit in SharedSeats.Group(draft.Cells.Where(c=>c.State==CellState.Shift),s))
        {var c=unit[0];var key=(c.Date,c.TrackId??"",c.ShiftTypeId??"");assigned[key]=assigned.GetValueOrDefault(key)+1;}
        var expected=new Dictionary<(DateOnly Date,string Track,string Shift),int>();
        foreach(var day in DayResolver.ResolveMonth(draft.YearMonth,s))foreach(var track in day.Tracks)foreach(var demand in track.Demand)
        {var key=(day.Date,demand.TrackId??track.TrackId,demand.ShiftTypeId);expected[key]=expected.GetValueOrDefault(key)+demand.Required;}
        var groups=new Dictionary<string,(Shortage First,List<(DateOnly Date,string Track,string Shift)> Locations)>();
        foreach(var pair in expected)
        {
            int missing=pair.Value-assigned.GetValueOrDefault(pair.Key);if(missing<=0)continue;
            var name=DisplayNames.Shift(s.ShiftTypes.FirstOrDefault(t=>t.Id==pair.Key.Shift));
            if(!groups.TryGetValue(name,out var group))group=(new(name,pair.Key.Date,pair.Key.Track,pair.Key.Shift,0,0),[]);
            group.Locations.Add(pair.Key);group.First=group.First with {Seats=group.First.Seats+missing};groups[name]=group;
        }
        return groups.Values.Select(group=>group.First with
        {
            Days=group.Locations.Select(l=>l.Date).Distinct().Count(),Locations=group.Locations
        }).ToArray();
    }
    private static string? CalculateHint(DraftRoster draft,IReadOnlyList<Shortage> missing)
    {
        if(missing.Count==0)return null;var s=draft.Snapshot.Settings;var date=missing.Min(v=>v.Date);
        var days=DayResolver.ResolveMonth(draft.YearMonth,s);var day=days.First(d=>d.Date==date);
        if(StartLimitCause(draft,day,days) is { } cause)return cause;
        if(s.AllowMultipleShiftsPerDay)return null;
        int demand=day.Tracks.Sum(t=>t.Demand.Sum(d=>d.Required));
        var slots=new List<string[]>();var all=new HashSet<string>(StringComparer.Ordinal);
        foreach(var track in day.Tracks)foreach(var item in track.Demand.Where(d=>d.Required>0))
        {
            var keys=SimpleDutyEligibility.Units(s,date,item.TrackId??track.TrackId,item.ShiftTypeId).Select(SimpleDutyEligibility.Key).ToArray();
            all.UnionWith(keys);for(int i=0;i<item.Required;i++)slots.Add(keys);
        }
        // A bipartite matching prevents a type-specific bottleneck from being hidden by
        // counting workers who can fill other roles only. Each shared unit has capacity one.
        var owners=new Dictionary<string,int>(StringComparer.Ordinal);
        bool Match(int slot,HashSet<string> seen)
        {foreach(var key in slots[slot])if(seen.Add(key)&&(!owners.TryGetValue(key,out int previous)||Match(previous,seen))){owners[key]=slot;return true;}return false;}
        int capacity=0;for(int i=0;i<slots.Count;i++)if(Match(i,new(StringComparer.Ordinal)))capacity++;
        if(capacity<demand)return $"{date:M월 d일}: 참여 순번·유형별 가능자 기준으로 하루 {demand}자리 중 최대 {capacity}자리만 채울 수 있습니다";
        return demand==all.Count?$"{date:M월 d일}: 하루 {demand}자리에 근무 가능 {all.Count}단위 — 쉬는 여유가 없습니다":null;
    }
    private static string? StartLimitCause(DraftRoster draft,ResolvedDay day,IReadOnlyList<ResolvedDay> days)
    {
        var s=draft.Snapshot.Settings;var date=day.Date;
        if(s.Mode!=ScheduleMode.Sequential||s.AdjustmentEnabled)return null;
        var required=s.Rules.Where(r=>r.Enabled&&r.Severity==Severity.Required).ToArray();
        // Snapshot metadata does not contain previous months' cells. Do not infer a cause
        // across an unavailable history boundary or a global hard fairness condition.
        if(required.Any(r=>r.Kind is RuleKind.Fairness or RuleKind.DayBalance))return null;
        if(draft.Snapshot.History.ConsultedMonths.Count>0&&required.Any(r=>r.Params switch {
            RestAfterShiftParams p=>date.Day<=p.RestDays,MaxConsecutiveParams p=>date.Day<=p.Days,
            ShiftMaxConsecutiveParams p=>date.Day<=p.Days,MinRestParams p=>date.Day<=Math.Ceiling(p.Minutes/1440d),ForbiddenNextParams=>date.Day==1,_=>false}))return null;
        var actual=draft.Cells.Where(c=>c.State==CellState.Shift&&c.Date==date).ToArray();int limit=s.AllowMultipleShiftsPerDay?s.MaxShiftsPerDay:1;
        var tracks=s.Tracks.Where(t=>t.Form==TrackForm.Queue&&day.Tracks.Any(d=>d.TrackId==t.Id)).ToArray();
        for(int index=0;index<tracks.Length;index++)
        {
            var target=tracks[index];var shift=target.QueueShiftTypeId!;
            int needed=day.Tracks.Single(t=>t.TrackId==target.Id).Demand.Where(d=>d.ShiftTypeId==shift).Sum(d=>d.Required);
            var filled=actual.Where(c=>c.TrackId==target.Id&&c.ShiftTypeId==shift).ToArray();
            if(SharedSeats.Group(filled,s).Count>=needed||draft.Snapshot.OpeningPositions.QueueDeferred.GetValueOrDefault(target.Id)?.Count>0)continue;
            // The snapshot certifies a starting pointer only until this queue has had demand.
            // A saved draft doesn't carry the pointer used by every individual turn.
            if(days.Any(d=>d.Date<date&&d.Tracks.Any(t=>t.TrackId==target.Id&&t.Demand.Any(item=>item.Required>0))))continue;
            if(draft.Cells.Any(c=>c.Date==date&&c.TrackId==target.Id&&c.ShiftTypeId==shift&&c.Origin==CellOrigin.Manual))continue;
            var unit=SimpleDutyEligibility.Units(s,date,target.Id,shift).FirstOrDefault(u=>u.Contains(draft.Snapshot.OpeningPositions.QueueNext.GetValueOrDefault(target.Id)??""));
            if(unit is null||filled.Any(c=>unit.Contains(c.WorkerId!))||unit.Any(id=>actual.Count(c=>c.WorkerId==id)<limit))continue;
            bool consumed=false;
            for(int before=0;before<index&&!consumed;before++)
            {
                var earlier=tracks[before];var other=SimpleDutyEligibility.Units(s,date,earlier.Id,earlier.QueueShiftTypeId!).FirstOrDefault(u=>u.Contains(draft.Snapshot.OpeningPositions.QueueNext.GetValueOrDefault(earlier.Id)??""));
                consumed=other is not null&&SimpleDutyEligibility.Key(other)==SimpleDutyEligibility.Key(unit)&&unit.All(id=>actual.Any(c=>c.TrackId==earlier.Id&&c.ShiftTypeId==earlier.QueueShiftTypeId&&c.WorkerId==id));
            }
            if(!consumed)continue;
            var prefix=draft.Cells.Where(c=>c.State==CellState.Shift&&c.Date<=date&&!(c.Date==date&&unit.Contains(c.WorkerId!))).ToArray();
            var additions=unit.Select(id=>new RosterCell(date,id,shift,target.Id,CellState.Shift,CellOrigin.Generated)).ToArray();
            var ctx=new EvaluationContext(draft.YearMonth,s,DayResolver.HolidayDates(s),days,draft.Snapshot.OpeningPositions,[],draft.Snapshot.OpeningBaselines,[]);
            var rules=required.Select(RosterEvaluator.CreateRule).ToArray();
            bool permitted=additions.All(cell=>{
                var partial=new PartialRoster(prefix.Concat(additions.Where(other=>other.WorkerId!=cell.WorkerId)));
                var candidate=new Candidate(date,cell.WorkerId!,shift,target.Id);
                return new StructuralChecks().CanAssign(partial,candidate,ctx).Allowed&&rules.All(r=>r.CanAssign(partial,candidate,ctx).Allowed);
            });
            if(permitted)return $"{date:M월 d일}: {DisplayNames.Shift(s.ShiftTypes.FirstOrDefault(t=>t.Id==shift))} 시작 차례가 앞 교대에서 하루 근무 상한을 썼습니다";
        }
        return null;
    }
    public static string Summary(DraftRoster draft,IReadOnlyList<Violation> violations)
    {
        var missing=Missing(draft);
        int required=violations.Count(v=>v.Severity==Severity.Required);
        if(missing.Count>0)
        {
            var seats=string.Join(" · ",missing.Select(v=>v.Message));
            return required>0?$"필수 위반 {required}건 · {seats}":seats;
        }
        return required>0?$"필수 위반 {required}건이 있습니다. 아래 목록에서 날짜와 담당자를 확인해 주세요.":"근무표를 만들고 초안을 저장했습니다.";
    }
}
