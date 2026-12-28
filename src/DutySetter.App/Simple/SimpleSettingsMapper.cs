using System.Globalization;
using DutySetter.Domain.Holidays;
using DutySetter.Domain.Model;
using DutySetter.Domain.Rules;
using DutySetter.Domain.Validation;
using DutySetter.App.ViewModels;

namespace DutySetter.App.Simple;

public enum SimpleDay { Weekday, Saturday, Holiday }
public enum ShiftPreset { None, Duty, Two, Three }
public record SimpleShift(string Name, string Label, TimeOnly Start, TimeOnly End, int Count, string Color);
public record SimpleCard(SimpleDay Day, ShiftPreset Preset, IReadOnlyList<SimpleShift> Shifts)
{
    public IReadOnlyList<SimpleDay> Days {get;init;}=[];
}
public record SimpleRules(bool NightRest, bool TotalBalance, bool HolidayBalance);

/// <summary>Only an adapter: all persisted data remains the existing Settings/RosterSnapshot schema.</summary>
public static class SimpleSettingsMapper
{
    public static Settings ForSimpleMode(Settings s)=>!s.Rules.Any(r=>r.Params is WorkRelationParams {Relation:RelationKind.Together,SharedSlot:false})?s:s with {Rules=s.Rules.Select(r=>r.Params is WorkRelationParams {Relation:RelationKind.Together} p?r with {Severity=Severity.Required,Params=p with {SharedSlot=true}}:r).ToArray()};

    public static Settings ForSave(Settings settings) => OrderQueues(ForSimpleMode(settings));

    private static Settings OrderQueues(Settings settings)
    {
        var rank = settings.Workers.Where(w => !w.Archived).OrderBy(w => w.DisplayOrder)
            .Select((worker, index) => (worker.Id, index)).ToDictionary(entry => entry.Id, entry => entry.index);
        var tracks = settings.Tracks.Select(track =>
        {
            if (track.Form != TrackForm.Queue) return track;
            var ordered = track.QueueWorkerIds.OrderBy(id => rank.GetValueOrDefault(id, int.MaxValue)).ToArray();
            return track.QueueWorkerIds.SequenceEqual(ordered) ? track : track with { QueueWorkerIds = ordered };
        }).ToArray();
        return settings with { Tracks = tracks };
    }
    private static string LocalName(SimpleDay day,string name)
    {
        return DutySetter.Domain.Rules.DisplayNames.Strip(name);
    }
    private static string StoredShiftName(SimpleCard card,string localName,ShiftType? previous)
    {
        if(previous is not null&&LocalName(card.Day,previous.Name)==localName)
        {
            // Preserve saved names across grouping edits, while cleaning up legacy repeated prefixes.
            int prefixLength=previous.Name.IndexOf(' ')+1;
            var tail=previous.Name[prefixLength..];
            return prefixLength>0&&tail!=localName&&LocalName(card.Day,tail)==localName
                ?previous.Name[..prefixLength]+localName
                :previous.Name;
        }
        var caption=Caption(card)+" "+localName;
        return SettingsNormalizer.TextLength(caption)<=SettingsValidator.MaxShiftNameLength?caption:localName;
    }

    private static string VariantShiftName(SimpleCard card,string localName,IEnumerable<ShiftType> existing)
    {
        var used=existing.Select(type=>SettingsNormalizer.Text(type.Name)).ToHashSet(StringComparer.Ordinal);
        var prefix=Caption(card)+" ";
        var name=new StringInfo(localName);
        for(int number=1;;number++)
        {
            string suffix=number==1?"":$" ({number.ToString(CultureInfo.InvariantCulture)})";
            int budget=SettingsValidator.MaxShiftNameLength-SettingsNormalizer.TextLength(prefix+"x"+suffix)+1;
            string candidate=prefix+name.SubstringByTextElements(0,Math.Min(name.LengthInTextElements,budget)).TrimEnd()+suffix;
            if(!used.Contains(candidate))return candidate;
        }
    }

    private static IEnumerable<(ShiftType Type,int Required)> UnqueuedShifts(Settings settings,SimpleDay day)
    {
        var demands=(settings.Rules.FirstOrDefault(rule=>rule.Kind==RuleKind.DailyStaffing)?.Params as DailyStaffingParams)?.Demands??[];
        var prefix=string.Join("·",DayGroups(settings.ScheduleGrouping).Single(group=>group.Contains(day)).Select(Caption))+" ";
        foreach(var type in settings.ShiftTypes.Where(type=>!type.Archived))
        {
            var demand=demands.FirstOrDefault(value=>value.ShiftTypeId==type.Id&&value.TrackId is null&&Classes(day).Contains(value.Class));
            if(demand is not null||type.Name.StartsWith(prefix,StringComparison.Ordinal))
                yield return(type,demand?.Required??1);
        }
    }
    public static IReadOnlyList<SimpleDay[]> DayGroups(ScheduleGrouping mode)=>mode switch {ScheduleGrouping.WeekendTogether=>[new[]{SimpleDay.Weekday},new[]{SimpleDay.Saturday,SimpleDay.Holiday}],ScheduleGrouping.WeekdaySaturdayTogether=>[new[]{SimpleDay.Weekday,SimpleDay.Saturday},new[]{SimpleDay.Holiday}],ScheduleGrouping.AllTogether=>[new[]{SimpleDay.Weekday,SimpleDay.Saturday,SimpleDay.Holiday}],_=>[new[]{SimpleDay.Weekday},new[]{SimpleDay.Saturday},new[]{SimpleDay.Holiday}]};
    public static IReadOnlyList<SimpleDay> Days(SimpleCard card)=>card.Days.Count==0?[card.Day]:card.Days;
    public static DayClass[] Classes(SimpleCard card)=>Days(card).SelectMany(Classes).Distinct().ToArray();
    public static string Caption(SimpleCard card)=>string.Join("·",Days(card).Select(Caption));
    public static SimpleCard[] GroupCards(IReadOnlyList<SimpleCard> cards,ScheduleGrouping mode)=>DayGroups(mode).Select(days=>(cards.FirstOrDefault(c=>Days(c).Contains(days[0]))??Preset(days[0],ShiftPreset.None)) with {Day=days[0],Days=days}).ToArray();
    public static string ShiftId(SimpleDay day,int index)=>new Guid(0x51a00000+(int)day*16+index,0,0,new byte[8]).ToString();
    public static bool IsSimple(string id)=>id.StartsWith("51a000",StringComparison.Ordinal);
    public static DayClass[] Classes(SimpleDay day) => day switch { SimpleDay.Weekday => [DayClass.Weekday], SimpleDay.Saturday => [DayClass.Saturday], _ => [DayClass.Sunday, DayClass.Holiday] };
    public static string Caption(SimpleDay day) => day switch { SimpleDay.Weekday => "평일", SimpleDay.Saturday => "토요일", _ => "휴일" };
    public static SimpleCard Preset(SimpleDay day, ShiftPreset preset) => new(day, preset, preset switch {
        ShiftPreset.Three => [new("주간", "주", new(7,0), new(15,0), 1, "#FFF1D6"), new("저녁", "저", new(15,0), new(23,0), 1, "#E9E3FB"), new("야간", "야", new(23,0), new(7,0), 1, "#DDE6F5")],
        ShiftPreset.Two => [new("주간", "주", new(8,0), new(20,0), 1, "#FFF1D6"), new("야간", "야", new(20,0), new(8,0), 1, "#DDE6F5")],
        ShiftPreset.Duty => [new("당직", "당", new(9,0), new(9,0), 1, "#E3EEFF")], _ => [] });
    public static SimpleCard[] Read(Settings settings) => Enum.GetValues<SimpleDay>().Select(day => {
        var tracks = settings.Tracks.Where(t => t.DayClasses.Intersect(Classes(day)).Any()).ToArray();
        var shifts = tracks.Where(t => t.Form == TrackForm.Queue).Select(t => settings.ShiftTypes.FirstOrDefault(s => s.Id == t.QueueShiftTypeId) is { } s
            ? new SimpleShift(LocalName(day,s.Name), s.ShortLabel, s.Start ?? new(9,0), s.End ?? new(17,0), t.PeoplePerDay, s.Color) : null).OfType<SimpleShift>().ToArray();
        if(tracks.Length==0)shifts=UnqueuedShifts(settings,day).Select(item=>new SimpleShift(LocalName(day,item.Type.Name),item.Type.ShortLabel,item.Type.Start??new(9,0),item.Type.End??new(17,0),item.Required,item.Type.Color)).ToArray();
        if (shifts.Length == 0 && tracks.Length > 0) shifts = settings.ShiftTypes.Where(s => !s.Archived).Take(3).Select(s => new SimpleShift(s.Name, s.ShortLabel, s.Start ?? new(9,0), s.End ?? new(17,0), 1, s.Color)).ToArray();
        return new SimpleCard(day, shifts.Length switch { 0 => ShiftPreset.None, 1 => ShiftPreset.Duty, 2 => ShiftPreset.Two, _ => ShiftPreset.Three }, shifts);
    }).ToArray();
    public static SimpleRules ReadRules(Settings s) => new(s.Rules.Any(r => r.Enabled && r.Params is RestAfterShiftParams), s.Rules.Any(r=>r.Enabled&&r.Kind==RuleKind.Fairness)&&s.Fairness.Total.Enabled, s.Rules.Any(r=>r.Enabled&&r.Kind==RuleKind.Fairness)&&s.Fairness.WeekendHoliday.Enabled);
    public static (Settings Settings, StartPositions Positions) Write(Settings source, StartPositions opening, IReadOnlyList<SimpleCard> cards, SimpleRules rules, bool automaticAdjustment = false,ScheduleGrouping? grouping=null)
    {
        var mode=grouping??source.ScheduleGrouping;cards=GroupCards(cards,mode);
        var workers = source.Workers.Where(w=>!w.Archived).OrderBy(w=>w.DisplayOrder).Select(w=>w.Id).ToArray();
        var types = new List<ShiftType>(); var tracks = new List<PatternTrack>(); var next = new Dictionary<string,string>();
        var usedTracks=new HashSet<string>();var demands=new List<StaffingDemand>();
        var splitTypes=new Dictionary<(string TrackId,string OldTypeId),string>();
        var typeSources=new List<(string OldId,string NewId)>();
        var reservedIds=source.ShiftTypes.Select(t=>t.Id).Concat(source.Tracks.Select(t=>t.Id)).ToHashSet();
        string Allocate(SimpleDay day,int index)
        {
            string id;do{id=ShiftId(day,index++);}while(reservedIds.Contains(id));
            reservedIds.Add(id);return id;
        }
        foreach (var card in cards)
        {
            int offset = 0;
            foreach (var (shift, index) in card.Shifts.Select((s,i)=>(s,i)))
            {
                if(shift.Count is <1 or >30) throw new ArgumentException("필요 인원은 1–30명으로 입력하세요.");
                var candidates=source.Tracks.Where(t=>t.Form==TrackForm.Queue&&t.DayClasses.Intersect(Classes(card)).Any()).ToArray();
                PatternTrack? Match(IEnumerable<PatternTrack> items)=>items.FirstOrDefault(t=>source.ShiftTypes.FirstOrDefault(x=>x.Id==t.QueueShiftTypeId) is { } type&&LocalName(card.Day,type.Name)==LocalName(card.Day,shift.Name))
                    ??items.FirstOrDefault(t=>source.ShiftTypes.FirstOrDefault(x=>x.Id==t.QueueShiftTypeId)?.ShortLabel==shift.Label);
                var reusable=Match(candidates.Where(t=>!usedTracks.Contains(t.Id)));
                // The first day on the card supplies both participants and next turn,
                // even if another card already reused that track's identity.
                var inherited=Match(candidates.Where(t=>t.DayClasses.Intersect(Classes(card.Day)).Any()))??reusable;
                // Reserve every old identity before assigning a new role: evening must never consume night.
                // With no queues (first run), reuse the already stored preset types by role as well.
                var localName=LocalName(card.Day,shift.Name);
                var stored=reusable is not null
                    ?source.ShiftTypes.FirstOrDefault(t=>t.Id==reusable.QueueShiftTypeId)
                    :UnqueuedShifts(source,card.Day).Select(item=>item.Type).FirstOrDefault(t=>!types.Any(v=>v.Id==t.Id)&&LocalName(card.Day,t.Name)==localName);
                string id=reusable?.QueueShiftTypeId??stored?.Id??Allocate(card.Day,index);
                string trackId=reusable?.Id??id;
                int minutes = (int)(shift.End.ToTimeSpan()-shift.Start.ToTimeSpan()).TotalMinutes; if(minutes<=0)minutes+=1440;
                var type=new ShiftType(id,StoredShiftName(card,localName,stored),shift.Label,Math.Max(.5m,Math.Round(minutes/60m*2,0,MidpointRounding.AwayFromZero)/2),shift.Start,shift.End,shift.Color,false);
                bool changedSharedType=mode==source.ScheduleGrouping&&reusable is not null&&stored is not null&&
                    source.Tracks.Count(t=>t.QueueShiftTypeId==stored.Id)>1&&
                    (stored.Start!=type.Start||stored.End!=type.End||stored.ShortLabel!=type.ShortLabel||stored.Color!=type.Color);
                if(changedSharedType)
                {
                    id=Allocate(card.Day,index);
                    type=type with {Id=id,Name=VariantShiftName(card,localName,source.ShiftTypes.Concat(types))};
                }
                var sameType=types.FirstOrDefault(existing=>existing==type with {Id=existing.Id});
                if(sameType is null)
                {
                    if(types.Any(existing=>existing.Id==id))
                    {
                        id=Allocate(card.Day,index);
                        type=type with {Id=id};
                    }
                    if(types.Any(existing=>SettingsNormalizer.Text(existing.Name)==SettingsNormalizer.Text(type.Name)))
                        type=type with {Name=VariantShiftName(card,localName,source.ShiftTypes.Concat(types))};
                    types.Add(type);
                }
                else id=sameType.Id;
                foreach(var prior in new[]{inherited?.QueueShiftTypeId,reusable?.QueueShiftTypeId,stored?.Id}.OfType<string>().Distinct())
                    typeSources.Add((prior,id));
                if(reusable?.QueueShiftTypeId is { } previousType&&previousType!=id)splitTypes[(trackId,previousType)]=id;
                demands.AddRange(Classes(card).Select(c=>new StaffingDemand(c,null,id,shift.Count)));
                if(workers.Length>0)
                {
                    var members=inherited is null?workers:workers.Where(inherited.QueueWorkerIds.Contains).ToArray();
                    if(members.Length==0)throw new ArgumentException("이 순번에 참여하는 근무자가 없습니다.");
                    tracks.Add(new(trackId,Caption(card)+" "+LocalName(card.Day,shift.Name),Classes(card),TrackForm.Queue,[],[],members,id,shift.Count,inherited?.LeaveTurnPolicy??LeaveTurnPolicy.LoseTurn));usedTracks.Add(trackId);
                    next[trackId]=inherited is not null&&opening.QueueNext.TryGetValue(inherited.Id,out var pointer)&&members.Contains(pointer)
                        ?pointer:members[offset%members.Length];
                    offset+=shift.Count;
                }
            }
        }
        var fixedRules = new List<RuleConfig> {
            new("DAILY_STAFFING",RuleKind.DailyStaffing,true,Severity.Required,new DailyStaffingParams(workers.Length==0?demands:[])),
            new("FAIRNESS",RuleKind.Fairness,rules.TotalBalance||rules.HolidayBalance||automaticAdjustment,Severity.Recommended,new NoParams()),
            new("UNAVAILABLE",RuleKind.Unavailable,true,Severity.Required,new NoParams()) };
        fixedRules.AddRange(ForSimpleMode(source).Rules.Where(r=>r.Kind==RuleKind.WorkRelation));
        fixedRules.AddRange(RemapFixedWeekdays(source,tracks,types,mode!=source.ScheduleGrouping));
        var activeTypeIds=types.Select(type=>type.Id).ToHashSet(StringComparer.Ordinal);
        var remappedTypes=typeSources.ToLookup(pair=>pair.OldId,pair=>pair.NewId,StringComparer.Ordinal);
        IEnumerable<string> PreserveType(string previous)=>remappedTypes[previous]
            .Concat(activeTypeIds.Contains(previous)?[previous]:Array.Empty<string>()).Distinct(StringComparer.Ordinal);
        foreach(var rule in source.Rules.Where(rule=>rule.Params is AllowedWorkersParams))
        {
            var allowed=(AllowedWorkersParams)rule.Params;
            fixedRules.AddRange(PreserveType(allowed.ShiftTypeId).Select(id=>rule with
            {
                RuleId=id==allowed.ShiftTypeId?rule.RuleId:rule.RuleId+"-shift-"+id,
                Params=allowed with {ShiftTypeId=id}
            }));
        }
        foreach(var shift in types.Where(t=>t.ShortLabel=="야"||t.Name.Contains("야간"))) fixedRules.Add(new("simple-rest-"+shift.Id,RuleKind.ShiftSpecific,rules.NightRest,Severity.Required,new RestAfterShiftParams(shift.Id,1)));
        var candidate = source with { Tracks=tracks,ShiftTypes=types,Rules=fixedRules,
            Workers=source.Workers.Select(worker=>worker.Archived||worker.AvailableShiftTypeIds is null?worker:worker with
                {AvailableShiftTypeIds=worker.AvailableShiftTypeIds.SelectMany(PreserveType).Distinct(StringComparer.Ordinal).ToArray()}).ToArray(),
            Mode=automaticAdjustment?ScheduleMode.Fairness:ScheduleMode.Sequential,
            Carry=rules.TotalBalance||rules.HolidayBalance?CarryMode.Equalize:CarryMode.Continue,AdjustmentEnabled=automaticAdjustment,CorrectLeaveDaysNextMonth=false,
            Fairness=new(new(rules.TotalBalance,1),new(rules.HolidayBalance,1),new(automaticAdjustment,1),new(false,480)),FairnessCriteriaInitialized=true,
            Staffing=StaffingMode.Exact,
            DayClasses=Enum.GetValues<DayClass>().Select(c=>new DayClassConfig(c,cards.Any(card=>Classes(card).Contains(c)&&card.Shifts.Count>0))).ToArray(),
            ScheduleGrouping=mode,PatternVersion=source.PatternVersion+1 };
        if(mode!=source.ScheduleGrouping)candidate=candidate with {DateExceptions=RemapGroupedExceptions(source,candidate)};
        else if(splitTypes.Count>0)candidate=candidate with {DateExceptions=source.DateExceptions.Select(exception=>exception with
        {
            Demand=exception.Demand.Select(demand=>demand.TrackId is { } trackId&&splitTypes.TryGetValue((trackId,demand.ShiftTypeId),out var replacement)
                ?demand with {ShiftTypeId=replacement}:demand).ToArray()
        }).ToArray()};
        // An unrelated setting must never reinterpret an existing exception or its explicit zero demand.
        if(candidate.DateExceptions.Any(e=>e.TrackIds.Any(id=>tracks.All(t=>t.Id!=id))||e.Demand.Any(d=>types.All(t=>t.Id!=d.ShiftTypeId)||d.TrackId is { } tid&&tracks.Any(t=>t.Id==tid&&t.QueueShiftTypeId!=d.ShiftTypeId))))
            throw new ArgumentException("기존 날짜 예외가 사용하는 순번·근무 유형을 보존할 수 없습니다. 해당 예외를 정리한 뒤 근무 방식을 바꿔 주세요. 기존 저장본은 유지됩니다.");

        return (candidate,new(new Dictionary<string,IReadOnlyDictionary<string,TrackPosition>>(),next,tracks.ToDictionary(t=>t.Id,t=>(IReadOnlyList<DeferredTurn>)
            (opening.QueueDeferred.GetValueOrDefault(t.Id)?.Where(d=>t.QueueWorkerIds.Contains(d.WorkerId)).ToArray()??[]))));
    }

    private static IEnumerable<RuleConfig> RemapFixedWeekdays(Settings source,IReadOnlyList<PatternTrack> tracks,IReadOnlyList<ShiftType> types,bool regrouping)
    {
        var rules=source.Rules.Where(r=>r.Params is FixedWeekdayParams);
        if(!regrouping)return rules;
        var result=new List<(RuleConfig Rule,PatternTrack Before,string Worker)>();
        foreach(var rule in rules)
        {
            var fix=(FixedWeekdayParams)rule.Params;
            var old=source.Tracks.Single(t=>t.Id==fix.TrackId);
            var shift=source.ShiftTypes.Single(t=>t.Id==old.QueueShiftTypeId);
            var worker=source.Workers.Single(w=>w.Id==fix.WorkerId).Name;
            PatternTrack Target(DayOfWeek day,DayClass applied)
            {
                var choices=tracks.Where(t=>t.DayClasses.Contains(applied))
                    .Select(t=>(Track:t,Shift:types.Single(s=>s.Id==t.QueueShiftTypeId))).ToArray();
                var matches=choices.Where(t=>LocalName(SimpleDay.Weekday,t.Shift.Name)==LocalName(SimpleDay.Weekday,shift.Name)).ToArray();
                if(matches.Length==0)matches=choices.Where(t=>t.Shift.ShortLabel==shift.ShortLabel).ToArray();
                if(matches.Length==1&&matches[0].Track.QueueWorkerIds.Contains(fix.WorkerId))return matches[0].Track;
                throw new ArgumentException($"{worker} 님 · {WeekdayText.Short(day)}요일 · 기존 {old.Name}의 고정 담당을 연결할 수 없습니다. 명단에서 이 고정을 확인한 뒤 일정 방식을 변경해 주세요.");
            }
            var scope=fix.DayClasses??old.DayClasses;
            var targets=from day in fix.Days
                        from dayClass in scope
                        where dayClass==DayClass.Holiday||dayClass==FixedWeekdayRules.RegularClass(day)
                        select (Day:day,Class:dayClass,Track:Target(day,dayClass).Id);
            var groups=targets.GroupBy(item=>(item.Track,item.Day)).Select(group=>
                (group.Key.Track,group.Key.Day,Classes:group.Select(x=>x.Class).Order().ToArray()))
                .GroupBy(item=>(item.Track,Mask:item.Classes.Sum(c=>1<<(int)c))).ToArray();
            foreach(var (group,index) in groups.Select((value,index)=>(value,index)))
                result.Add((rule with {RuleId=index==0?rule.RuleId:$"{rule.RuleId}:{index}:{group.Key.Track}",
                    Params=fix with {TrackId=group.Key.Track,Days=group.Select(x=>x.Day).ToArray(),DayClasses=group.First().Classes}},old,worker));
            if(groups.Length==0)
                throw new ArgumentException($"{worker} 님 · 기존 {old.Name}의 고정 담당 범위를 연결할 수 없습니다. 명단에서 고정을 확인한 뒤 일정 방식을 변경해 주세요.");
        }
        var conflict=FixedWeekdayRules.CapacityConflicts(source with {Tracks=tracks,ShiftTypes=types,
            Rules=result.Select(x=>x.Rule).Concat(source.Rules.Where(r=>r.Kind==RuleKind.WorkRelation)).ToArray(),DateExceptions=[]}).FirstOrDefault();
        if(conflict is not null)
        {
            var people=string.Join(" · ",result.Where(x=>conflict.Rules.Contains(x.Rule)).Select(x=>$"{x.Worker} 님 (기존 {x.Before.Name})"));
            throw new ArgumentException($"{WeekdayText.Short(conflict.Day)}요일 고정 담당이 필요 인원 {conflict.Capacity}자리를 넘습니다. {people}. 명단에서 담당을 확인한 뒤 일정 방식을 변경해 주세요.");
        }
        return result.Select(x=>x.Rule);
    }
    private static IReadOnlyList<DateException> RemapGroupedExceptions(Settings old,Settings current)
    {
        return old.DateExceptions.Select(e=>{
            if(e.Kind==DateExceptionKind.Off)return e;
            var day=DutySetter.Domain.Calendar.DayClassifier.Classify(e.Date,DutySetter.Domain.Calendar.DayResolver.HolidayDates(old));
            PatternTrack Target(string id)
            {
                var track=old.Tracks.FirstOrDefault(t=>t.Id==id);var type=old.ShiftTypes.FirstOrDefault(t=>t.Id==track?.QueueShiftTypeId);
                var choices=current.Tracks.Where(t=>track is not null&&t.DayClasses.Intersect(track.DayClasses).Any()&&current.ShiftTypes.Any(x=>x.Id==t.QueueShiftTypeId&&type is not null&&(LocalName(SimpleDay.Weekday,x.Name)==LocalName(SimpleDay.Weekday,type.Name)||x.ShortLabel==type.ShortLabel))).ToArray();
                return choices.FirstOrDefault(t=>t.DayClasses.Contains(day))??choices.FirstOrDefault()??throw new ArgumentException("기존 날짜 예외의 근무 유형을 유지할 수 없어 일정 방식을 바꾸지 않았습니다.");
            }
            var mapped=e.TrackIds.ToDictionary(id=>id,Target);
            if(mapped.GroupBy(p=>p.Value.Id).Any(g=>g.Count()>1&&g.Any(p=>e.Demand.All(d=>d.TrackId!=p.Key))))throw new ArgumentException("날짜 예외에서 여러 순번이 합쳐져 수요를 확인해야 합니다. 기존 설정을 유지합니다.");
            return e with {TrackIds=mapped.Values.Select(t=>t.Id).Distinct().ToArray(),Demand=e.Demand.Select(d=>{var track=d.TrackId is { } id?mapped.GetValueOrDefault(id):null;return track is null?d:d with {TrackId=track.Id,ShiftTypeId=track.QueueShiftTypeId!};}).GroupBy(d=>(d.TrackId,d.ShiftTypeId)).Select(g=>new DayDemand(g.Key.TrackId,g.Key.ShiftTypeId,g.Sum(d=>d.Required))).ToArray()};
        }).ToArray();
    }
    public static (Settings Settings,StartPositions Positions) Workers(Settings s,StartPositions p,IReadOnlyList<Worker> workers)
    {
        var ids=workers.Where(w=>!w.Archived).OrderBy(w=>w.DisplayOrder).Select(w=>w.Id).ToArray();
        var oldActive=s.Workers.Where(w=>!w.Archived).Select(w=>w.Id).ToHashSet();
        var added=ids.Where(id=>!oldActive.Contains(id)).ToArray();
        var removed=oldActive.Where(id=>!ids.Contains(id)).ToHashSet();
        if(added.Length==0&&removed.Count==0)return(OrderQueues(s with {Workers=workers}),p);
        string[] UpdateMembers(IReadOnlyList<string> members)=>members.Where(id=>!removed.Contains(id)).Concat(added).Distinct().ToArray();
        var tracks=s.Tracks.Select(t=>t.Form==TrackForm.Queue?t with {QueueWorkerIds=UpdateMembers(t.QueueWorkerIds)}:t with {PatternWorkerIds=UpdateMembers(t.PatternWorkerIds)}).Where(t=>t.Form==TrackForm.Queue?t.QueueWorkerIds.Count>0:t.PatternWorkerIds.Count>0).ToList();
        // First roster: initialize only the missing simple queues, without rewriting policy/rules.
        if(s.Tracks.Count==0&&added.Length>0)
        {
            var next=p.QueueNext.ToDictionary(pair=>pair.Key,pair=>pair.Value);
            var reserved=s.ShiftTypes.Select(type=>type.Id).ToHashSet();
            var used=new HashSet<string>();
            foreach(var card in GroupCards(Read(s),s.ScheduleGrouping))
            {
                int offset=0;
                foreach(var shift in card.Shifts)
                {
                    var type=UnqueuedShifts(s,card.Day).Select(item=>item.Type).First(t=>LocalName(card.Day,t.Name)==shift.Name&&t.ShortLabel==shift.Label);
                    var trackId=type.Id;
                    if(!used.Add(trackId))
                    {
                        int index=0;
                        do { trackId=ShiftId(card.Day,index++); } while(!reserved.Add(trackId));
                        used.Add(trackId);
                    }
                    tracks.Add(new(trackId,Caption(card)+" "+LocalName(card.Day,shift.Name),Classes(card),TrackForm.Queue,[],[],ids,type.Id,shift.Count,LeaveTurnPolicy.LoseTurn));
                    next[trackId]=next.TryGetValue(trackId,out var pointer)&&ids.Contains(pointer)?pointer:ids[offset%ids.Length];
                    offset+=shift.Count;
                }
            }
            p=p with {QueueNext=next};
        }
        var valid=tracks.Select(t=>t.Id).ToHashSet();
        var rules=s.Rules.Where(r=>r.Params is not WorkRelationParams w||ids.Contains(w.WorkerA)&&ids.Contains(w.WorkerB))
            .Select(r=>r.Params is AllowedWorkersParams a?r with {Params=a with {WorkerIds=a.WorkerIds.Where(ids.Contains).ToArray()}}:r)
            .Select(r=>r.Params is DailyStaffingParams d?r with {Params=d with {Demands=d.Demands.Where(x=>x.TrackId is null||valid.Contains(x.TrackId)).ToArray()}}:r).ToArray();
        var updated=OrderQueues(s with {Workers=workers,Tracks=tracks.ToArray(),Rules=rules,DateExceptions=s.DateExceptions.Select(e=>e with {TrackIds=e.TrackIds.Where(valid.Contains).ToArray(),Demand=e.Demand.Where(d=>d.TrackId is null||valid.Contains(d.TrackId)).ToArray()}).Where(e=>e.Kind==DateExceptionKind.Off||e.TrackIds.Count>0||tracks.Count==0).ToArray()});
        return(updated,CompleteNewPatternPositions(updated.Tracks,SettingsViewModel.CleanPositions(updated.Tracks,p,previousTracks:s.Tracks),added));
    }
    private static StartPositions CompleteNewPatternPositions(IReadOnlyList<PatternTrack> tracks,StartPositions positions,IReadOnlyList<string> added)
    {
        var map=positions.Map.ToDictionary(p=>p.Key,p=>p.Value);
        foreach(var id in added){var phases=map.GetValueOrDefault(id)?.ToDictionary(p=>p.Key,p=>p.Value)??new();foreach(var track in tracks.Where(t=>t.Form==TrackForm.Pattern&&t.PatternWorkerIds.Contains(id)))phases[track.Id]=new(0,1);if(phases.Count>0)map[id]=phases;}
        return positions with {Map=map};
    }
    public static Settings AddUserHoliday(Settings settings,DateOnly date,string name,bool work)
    {
        var automatic=settings.Holidays.FirstOrDefault(h=>h.Date==date&&h.Source==HolidaySource.Statutory);
        if(automatic is null)return Holiday(settings,date,name,work);

        // Resolve a manual workday using its normal weekday/weekend tracks, just as before auto-fill.
        // Keep the automatic names as aliases on the single user-owned date.
        var withoutAutomatic=settings with {Holidays=settings.Holidays.Where(h=>h.Date!=date).ToArray()};
        var updated=Holiday(withoutAutomatic,date,name,work);
        return updated with {Holidays=HolidayCatalog.Merge([automatic],updated.Holidays)};
    }

    public static Settings Holiday(Settings s,DateOnly date,string name,bool work,bool weekdayOverride=false)
    {
        if(string.IsNullOrWhiteSpace(name))throw new ArgumentException("날짜 이름을 입력하세요.");
        var old=s.Holidays.FirstOrDefault(h=>h.Date==date);
        if(old?.Source==HolidaySource.Statutory&&!weekdayOverride)
            throw new ArgumentException($"{date:M월 d일}에는 법정 공휴일 ‘{old.Name}’이 이미 있습니다. ‘{name.Trim()}’을 추가하려면 다른 날짜를 선택하세요.");
        var entry=old is null?new HolidayEntry(date,name.Trim(),HolidaySource.User,[],true,work):
            weekdayOverride?old.WithUsage(!work):old with {Name=name.Trim(),UserModified=true,UserDeleted=work};
        var existing=s.DateExceptions.FirstOrDefault(e=>e.Date==date);
        if(old?.Source==HolidaySource.Statutory&&existing is not null&&!DutySetter.Domain.Calendar.DayResolver.IsStatutoryCheckboxException(s,existing))
            return s with {Holidays=s.Holidays.Select(h=>h.Date==date?entry:h).ToArray()};
        var day=weekdayOverride?DayClass.Weekday:DutySetter.Domain.Calendar.DayClassifier.Classify(date,DutySetter.Domain.Calendar.DayResolver.HolidayDates(s));
        var tracks=s.Tracks.Where(t=>t.DayClasses.Contains(day)).Select(t=>t.Id).ToArray();
        if(work&&s.Tracks.Count>0&&tracks.Length==0)throw new ArgumentException("해당 날짜 종류의 근무를 먼저 설정하세요.");
        return s with {Holidays=s.Holidays.Where(h=>h.Date!=date).Append(entry).OrderBy(h=>h.Date).ToArray(),DateExceptions=s.DateExceptions.Where(e=>e.Date!=date)
            .Concat(work?[new DateException(date,DateExceptionKind.Work,tracks,[]){FromHolidayCheckbox=old?.Source==HolidaySource.Statutory&&weekdayOverride}]:[]).OrderBy(e=>e.Date).ToArray()};
    }

    public static Settings SetStatutoryHolidays(Settings settings,int year,bool useAsHoliday,IReadOnlySet<int> confirmedMonths)
    {
        var filled=KoreanHolidayCalculator.FillYear(settings,year,confirmedMonths);
        var statutory=filled.Holidays.Where(h=>h.Date.Year==year&&h.Source==HolidaySource.Statutory&&
            !confirmedMonths.Contains(h.Date.Month)).Select(h=>h.Date).ToHashSet();
        // Clear individual weekday overrides only for dates included in this bulk change.
        var exceptions=filled.DateExceptions.Where(e=>!statutory.Contains(e.Date)||
            !DutySetter.Domain.Calendar.DayResolver.IsStatutoryCheckboxException(filled,e)).ToArray();
        bool Change(HolidayEntry h)=>statutory.Contains(h.Date)&&h.UserDeleted==useAsHoliday;
        if(exceptions.Length==filled.DateExceptions.Count&&!filled.Holidays.Any(Change))return filled;
        return filled with
        {
            Holidays=filled.Holidays.Select(h=>Change(h)?h.WithUsage(useAsHoliday):h).ToArray(),
            DateExceptions=exceptions
        };
    }
}




