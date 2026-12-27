using System.Text.RegularExpressions;

namespace DutySetter.Domain.Validation;

public static partial class SettingsValidator
{
    public const int MaxWorkerNameLength = 50;
    public const int MaxShiftNameLength = 50;

    public static bool IsValidWorkerName(string value) => IsSingleLineText(value, 1, MaxWorkerNameLength);

    private static bool IsSingleLineText(string value, int min, int max)
    {
        int length = SettingsNormalizer.TextLength(value);
        return length >= min && length <= max && !value.Contains('\n') && !value.Contains('\r');
    }

    public static IReadOnlyList<ValidationIssue> ValidateStored(Settings s)
    {
        var issues = new List<ValidationIssue>();
        if(!Enum.IsDefined(s.ScheduleGrouping))issues.Add(new("ScheduleGrouping","","일정 방식을 확인해 주세요."));
        void Error(string field, object? value, string allowed) => issues.Add(new(field, value?.ToString() ?? "", $"[{field}]의 값 [{value}]을 사용할 수 없습니다. {allowed}을 확인해 주세요."));
        void Text(string field, string value, int min, int max)
        {
            if (!IsSingleLineText(value, min, max)) Error(field, value, $"한 줄 {min}–{max}자");
        }
        var active = s.Workers.Where(w => !w.Archived).Select(w => w.Id).ToHashSet(StringComparer.Ordinal);
        var shifts = s.ShiftTypes.Where(t => !t.Archived).Select(t => t.Id).ToHashSet(StringComparer.Ordinal);
        if (active.Count > 30) Error("Workers", active.Count, "등록 인원 최대 30명");
        if (shifts.Count > 100) Error("ShiftTypes", shifts.Count, "근무 유형 최대 100개");
        if (s.Tracks.Count > 30) Error("Tracks", s.Tracks.Count, "순번 최대 30개");
        foreach (var (name, ids) in new[] { ("Workers", s.Workers.Select(w => w.Id)), ("ShiftTypes", s.ShiftTypes.Select(t => t.Id)), ("Tracks", s.Tracks.Select(t => t.Id)), ("Rules", s.Rules.Select(t => t.RuleId)) })
        {
            if (ids.Distinct(StringComparer.Ordinal).Count() != ids.Count() || ids.Any(string.IsNullOrWhiteSpace)) Error(name, "ID", "비어 있지 않은 고유 ID");
            if (name != "Rules" && ids.Any(id => !Guid.TryParse(id, out _))) Error(name, "ID", "GUID 문자열");
        }
        foreach (var w in s.Workers)
        {
            Text($"Workers[{w.Id}].Name", w.Name, 1, MaxWorkerNameLength);
            if (w.AvailableDays is { } days && !ValidWeekdays(days))
                Error($"Workers[{w.Id}].AvailableDays", "근무 가능 요일", "중복 없는 요일 한 개 이상");
            if (w.AvailableShiftTypeIds is { } types && (types.Any(id=>!Guid.TryParse(id,out _)) ||
                types.Distinct(StringComparer.Ordinal).Count()!=types.Count))
                Error($"Workers[{w.Id}].AvailableShiftTypeIds","가능 근무","중복 없는 근무 유형 ID");
            if (w.EmploymentStart > w.EmploymentEnd) issues.Add(new($"Workers[{w.Id}].EmploymentEnd", w.EmploymentEnd.ToString()!, "퇴사일은 입사일과 같거나 뒤여야 합니다."));
        }
        foreach (var t in s.ShiftTypes)
        {
            var path = $"ShiftTypes[{t.Id}]";
            Text(path + ".Name", t.Name, 1, MaxShiftNameLength);
            if (SettingsNormalizer.TextLength(t.ShortLabel) > 3 || t.ShortLabel.Contains('\n') || t.ShortLabel.Contains('\r')) issues.Add(new(path + ".ShortLabel", t.ShortLabel, "짧은 표시는 최대 3자입니다."));
            if (t.Hours < .5m || t.Hours > 24 || t.Hours * 2 != decimal.Truncate(t.Hours * 2)) issues.Add(new(path + ".Hours", t.Hours.ToString(), "근무 시간은 0.5–24시간, 0.5시간 단위로 입력해 주세요."));
            if ((t.Start is null) != (t.End is null) || t.Start?.Ticks % TimeSpan.TicksPerMinute != 0 && t.Start is not null || t.End?.Ticks % TimeSpan.TicksPerMinute != 0 && t.End is not null) Error(path + ".Start/End", t.Start, "시작·종료 모두 입력 또는 모두 비움, 1분 단위");
            if (!Rgb().IsMatch(t.Color)) Error(path + ".Color", t.Color, "#RRGGBB");
            if (t.Archived && References(s, t.Id).Count > 0) issues.Add(new(path + ".Archived", t.Name, $"[{t.Name}]을 [{string.Join('/', References(s, t.Id))}]에서 사용 중입니다. 참조를 변경한 뒤 보관해 주세요."));
        }
        if (s.ShiftTypes.Where(t => !t.Archived).GroupBy(t => SettingsNormalizer.Text(t.Name), StringComparer.Ordinal).Any(g => g.Count() > 1)) Error("ShiftTypes.Name", "중복", "정규화한 동일 유형 이름 금지");
        if (s.MaxShiftsPerDay is < 2 or > 10) Error("MaxShiftsPerDay", s.MaxShiftsPerDay, "2–10");
        if (s.DayClasses.Select(d => d.Class).Distinct().Count() != 4 || s.DayClasses.Count != 4) Error("DayClasses", "분류", "4개 날짜 종류 각각 1건");
        foreach (var t in s.Tracks)
        {
            var path = $"Tracks[{t.Id}]";
            if (t.DayClasses.Count == 0 || t.DayClasses.Distinct().Count() != t.DayClasses.Count) Error(path + ".DayClasses", "분류", "중복 없는 날짜 종류 1개 이상");
            var members = t.Form == TrackForm.Queue ? t.QueueWorkerIds : t.PatternWorkerIds;
            if (members.Count == 0 || members.Distinct(StringComparer.Ordinal).Count() != members.Count || members.Any(id => !active.Contains(id))) Error(path + ".Workers", "명단", "사용 가능한 중복 없는 참여자 목록");
            if (t.Form == TrackForm.Queue)
            {
                if (t.PeoplePerDay < 1 || t.PeoplePerDay > 30 || t.PeoplePerDay > members.Count) Error(path + ".PeoplePerDay", t.PeoplePerDay, "1–30, 등록 구성원 수 이하");
                if (t.QueueShiftTypeId is null || !shifts.Contains(t.QueueShiftTypeId)) Error(path + ".QueueShiftTypeId", t.QueueShiftTypeId, "사용 가능한 유형 1개");
            }
            else
            {
                if (t.Steps.Count is < 1 or > 100 || t.Steps.Sum(v => (long)v.Days) > 3660 || t.Steps.Any(v => v.Days is < 1 or > 366)) Error(path + ".Steps", "단계", "1–100단계, 단계 1–366일, 주기 최대 3660일");
                if (t.Steps.Any(v => v.ShiftTypeId is { } id && !shifts.Contains(id))) Error(path + ".Steps", "유형", "사용 가능한 유형");
                if (t.Steps.Count > 1 && t.Steps.Where((v, i) => v.ShiftTypeId == t.Steps[(i + 1) % t.Steps.Count].ShiftTypeId).Any()) Error(path + ".Steps", "인접 동일 단계", "인접 동일 단계는 합쳐 주세요");
            }
        }
        bool Overlaps(PatternTrack left,PatternTrack right)
        {
            if(left.Form!=TrackForm.Queue||right.Form!=TrackForm.Queue||left.QueueShiftTypeId==right.QueueShiftTypeId)return true;
            var a=s.ShiftTypes.FirstOrDefault(t=>t.Id==left.QueueShiftTypeId);var b=s.ShiftTypes.FirstOrDefault(t=>t.Id==right.QueueShiftTypeId);
            if(a?.Start is null||a.End is null||b?.Start is null||b.End is null)return true;
            int startA=a.Start.Value.Hour*60+a.Start.Value.Minute,endA=a.End.Value.Hour*60+a.End.Value.Minute;
            int startB=b.Start.Value.Hour*60+b.Start.Value.Minute,endB=b.End.Value.Hour*60+b.End.Value.Minute;
            if(endA<=startA)endA+=1440;if(endB<=startB)endB+=1440;
            return new[]{-1440,0,1440}.Any(offset=>startA<endB+offset&&startB+offset<endA);
        }
        if (!s.AllowMultipleShiftsPerDay && s.Tracks.Any(a=>s.Tracks.Any(b=>a.Id!=b.Id&&a.DayClasses.Intersect(b.DayClasses).Any()&&Overlaps(a,b)))) Error("Tracks.DayClasses", "중첩", "하루 1교대에서는 서로 겹치지 않는 교대 순번을 사용해 주세요");
        foreach (var r in s.Rules)
        {
            var path = $"Rules[{r.RuleId}].Params";
            bool matches = r.Kind switch
            {
                RuleKind.DailyStaffing => r.Params is DailyStaffingParams,
                RuleKind.MaxConsecutiveWork => r.Params is MaxConsecutiveParams,
                RuleKind.MinRestHours => r.Params is MinRestParams,
                RuleKind.DayBalance => r.Params is DayBalanceParams,
                RuleKind.ShiftSpecific => r.Params is ShiftMaxConsecutiveParams or RestAfterShiftParams or ForbiddenNextParams or AllowedWorkersParams,
                RuleKind.WorkRelation => r.Params is WorkRelationParams,
                RuleKind.FixedWeekday => r.Params is FixedWeekdayParams,
                RuleKind.Structural => false,
                _ => r.Params is NoParams
            };
            if (!matches) Error(path, r.Params.GetType().Name, "규칙 종류에 맞는 매개변수");
            switch (r.Params)
            {
                case FixedWeekdayParams fixedDays:
                    var person = s.Workers.FirstOrDefault(w => !w.Archived && w.Id == fixedDays.WorkerId);
                    var queue = s.Tracks.FirstOrDefault(t => t.Form == TrackForm.Queue && t.Id == fixedDays.TrackId);
                    if (person is null || queue is null || !queue.QueueWorkerIds.Contains(fixedDays.WorkerId) ||
                          !ValidWeekdays(fixedDays.Days) || r.Severity != Severity.Required ||
                          fixedDays.DayClasses is { } classes&&(classes.Count==0||classes.Distinct().Count()!=classes.Count||
                            classes.Any(c=>!queue.DayClasses.Contains(c))))
                        Error(path, "고정 담당", "순번에 포함된 근무자와 유효한 고정 요일");
                    else if (fixedDays.Days.Any(day => !person.CanWorkOn(day)))
                        issues.Add(new(path, person.Name, $"{person.Name}의 고정 요일은 근무 가능 요일 안에서 지정해 주세요."));
                    break;
                case MaxConsecutiveParams p when p.Days is < 1 or > 366: Error(path, p.Days, "1–366일"); break;
                case ShiftMaxConsecutiveParams p when p.Days is < 1 or > 366: Error(path, p.Days, "1–366일"); break;
                case RestAfterShiftParams p when p.RestDays is < 1 or > 366: Error(path, p.RestDays, "1–366일"); break;
                case MinRestParams p when p.Minutes is < 0 or > 10080: Error(path, p.Minutes, "0–10080분"); break;
                case DayBalanceParams p when p.Tolerance is < 0 or > 1000000: Error(path, p.Tolerance, "0–1000000"); break;
                case AllowedWorkersParams p when p.WorkerIds.Any(id => !active.Contains(id)) || p.WorkerIds.Distinct().Count() != p.WorkerIds.Count: Error(path, "가능자", "등록 근무자 ID, 중복 없음"); break;
                case WorkRelationParams p:
                    if (p.WorkerA == p.WorkerB || !active.Contains(p.WorkerA) || !active.Contains(p.WorkerB)) issues.Add(new(path, "관계", "같이/분리 근무에는 서로 다른 등록 근무자 두 명이 필요합니다."));
                    if (p.From > p.To) Error(path, "기간 역전", "적용 시작일 ≤ 종료일");
                    if(p.SharedSlot&&(p.Relation!=RelationKind.Together||r.Severity!=Severity.Required))Error(path,"공동 자리","필수 같이 근무 관계");
                    break;
                case DailyStaffingParams p:
                    foreach (var d in p.Demands)
                    {
                        if (d.Required is < 0 or > 30 || !shifts.Contains(d.ShiftTypeId) || d.TrackId is { } id && !s.Tracks.Any(t => t.Id == id)) Error(path, d, "유효한 트랙·유형과 0–30명");
                        if (s.Tracks.Any(t => t.Id == d.TrackId && t.Form == TrackForm.Queue)) Error(path, d, "대기열 수요는 PeoplePerDay 단일 값으로 저장");
                    }
                    if (p.Demands.GroupBy(d => (d.Class, d.TrackId, d.ShiftTypeId)).Any(g => g.Count() > 1)) Error(path, "중복 수요", "날짜 종류·트랙·유형별 한 값");
                    break;
            }
            foreach (var id in ReferencedShifts(r.Params)) if (!shifts.Contains(id)) Error(path, id, "사용 가능한 유형");
        }
        foreach(var conflict in FixedWeekdayRules.CapacityConflicts(s))
            issues.Add(new("Rules.FixedWeekday",conflict.Track.Id,$"{conflict.Track.Name}의 {conflict.Day switch
            {
                DayOfWeek.Monday=>"월",DayOfWeek.Tuesday=>"화",DayOfWeek.Wednesday=>"수",DayOfWeek.Thursday=>"목",
                DayOfWeek.Friday=>"금",DayOfWeek.Saturday=>"토",_=>"일"
            }}요일 고정 담당은 필요 인원 {conflict.Capacity}자리를 넘을 수 없습니다."));
        if (s.Rules.Where(r => r.Params is WorkRelationParams).Select(r => (WorkRelationParams)r.Params).GroupBy(p => (p.Relation, Pair: string.Join('|', new[] { p.WorkerA, p.WorkerB }.Order(StringComparer.Ordinal)), p.From, p.To)).Any(g => g.Count() > 1)) Error("Rules.WorkRelation", "중복 관계", "동일 관계·동일 기간 중복 금지");
        var shared=s.Rules.Where(r=>r.Enabled).Select(r=>r.Params).OfType<WorkRelationParams>().Where(p=>p.SharedSlot).ToArray();
        for(int i=0;i<shared.Length;i++)for(int j=i+1;j<shared.Length;j++)
            if(new[]{shared[i].WorkerA,shared[i].WorkerB}.Intersect(new[]{shared[j].WorkerA,shared[j].WorkerB}).Any()&&(shared[i].From??DateOnly.MinValue)<=(shared[j].To??DateOnly.MaxValue)&&(shared[j].From??DateOnly.MinValue)<=(shared[i].To??DateOnly.MaxValue))Error("Rules.SharedSlot","겹치는 짝","같은 기간에 한 사람은 한 명의 상대만 선택");
        foreach (var c in new[] { s.Fairness.Total, s.Fairness.WeekendHoliday, s.Fairness.PerShiftType }) if (c.Tolerance is < 0 or > 1000000) Error("Fairness", c.Tolerance, "0–1000000");
        if (s.Fairness.Hours.ToleranceMinutes is < 0 or > 1440000000L) Error("Fairness.Hours", s.Fairness.Hours.ToleranceMinutes, "0–24000000시간, 1분 단위");
        if (s.DateExceptions.GroupBy(e => e.Date).Any(g => g.Count() > 1)) Error("DateExceptions", "중복 날짜", "날짜당 한 예외");
        foreach (var e in s.DateExceptions.Where(e => e.Kind == DateExceptionKind.Work))
        {
            if (s.Tracks.Count > 0 && e.TrackIds.Count == 0) issues.Add(new($"DateExceptions[{e.Date}].TrackIds", "", $"[{e.Date}]의 근무 예외에 사용할 순번을 골라 주세요."));
            if (e.TrackIds.Any(id => !s.Tracks.Any(t => t.Id == id)) || e.TrackIds.Distinct().Count() != e.TrackIds.Count) Error($"DateExceptions[{e.Date}].TrackIds", "트랙", "존재하는 중복 없는 트랙");
            if (e.Demand.Any(d => d.Required is < 0 or > 30 || !shifts.Contains(d.ShiftTypeId) || (s.Tracks.Count == 0 ? d.TrackId is not null : d.TrackId is null || !e.TrackIds.Contains(d.TrackId)))) Error($"DateExceptions[{e.Date}].Demand", "수요", "선택 트랙·사용 유형과 0–30명");
            if (e.Demand.Any(d => s.Tracks.Any(t => t.Id == d.TrackId && t.Form == TrackForm.Queue && t.QueueShiftTypeId != d.ShiftTypeId))) Error($"DateExceptions[{e.Date}].Demand", "유형", "대기열에 지정한 단일 근무 유형의 수요");
            if (e.Demand.GroupBy(d => (d.TrackId, d.ShiftTypeId)).Any(g => g.Count() > 1)) Error($"DateExceptions[{e.Date}].Demand", "중복", "트랙·유형별 한 값");
        }
        return issues;
    }

    private static bool ValidWeekdays(IReadOnlyList<DayOfWeek> days) =>
        days.Count > 0 && days.All(Enum.IsDefined) && days.Distinct().Count() == days.Count;

    public static IReadOnlyList<ValidationIssue> ValidateForGeneration(Settings s, string yearMonth)
    {
        var issues = ValidateStored(s).ToList();
        if(s.Workers.Any(w=>!w.Archived&&w.AvailableShiftTypeIds is not null))
        {
            var activeTypes=ShiftEligibility.ActiveTypes(s);
            var labels=WorkerLabels.For(s.Workers);
            foreach(var worker in s.Workers.Where(w=>!w.Archived&&w.AvailableShiftTypeIds is not null&&
                !activeTypes.Any(type=>w.CanWorkShift(type.Id))))
                issues.Add(new("Workers.AvailableShiftTypeIds",worker.Name,$"{labels[worker.Id]}의 가능 근무를 하나 이상 선택하세요."));
        }
        if(SharedSeats.Enabled(s)&&s.Tracks.Any(t=>t.Form==TrackForm.Pattern))issues.Add(new("Rules.SharedSlot","Pattern","공동 자리는 명단 순환 근무 설정에서 사용해 주세요. 기존 패턴 저장본은 유지됩니다."));
        if (!DateOnly.TryParseExact(yearMonth + "-01", "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var first) || first.Year is < 2000 or > 2099)
        { issues.Add(new("YearMonth", yearMonth, "[YearMonth]의 값을 사용할 수 없습니다. 2000-01–2099-12를 확인해 주세요.")); return issues; }
        if (issues.Count > 0) return issues;
        var days = DayResolver.ResolveMonth(yearMonth, s);
        if (s.Mode == ScheduleMode.Sequential)
            foreach (var day in days.Where(d => d.Working && !(d.Exception is { Kind: DateExceptionKind.Work } ex ? s.Tracks.Any(t => ex.TrackIds.Contains(t.Id)) : s.Tracks.Any(t => t.DayClasses.Contains(d.ActualClass)))))
                issues.Add(new($"Tracks.DayClasses[{day.ActualClass}]", day.ActualClass.ToString(), $"[{day.ActualClass}]의 값을 사용할 수 없습니다. 사용할 순번을 확인해 주세요."));
        if (s.Mode == ScheduleMode.Fairness && (!s.Rules.Any(r => r.Kind == RuleKind.Fairness && r.Enabled) || !(s.Fairness.Total.Enabled || s.Fairness.WeekendHoliday.Enabled || s.Fairness.PerShiftType.Enabled || s.Fairness.Hours.Enabled)))
            issues.Add(new("Fairness", "꺼짐/기준 0", "[공평]의 값을 사용할 수 없습니다. FAIRNESS 켬과 기준 1개 이상을 확인해 주세요."));
        if (!s.Workers.Any(w => !w.Archived))
            foreach (var day in days) foreach (var d in day.Tracks.SelectMany(t => t.Demand).Where(d => d.Required > 0))
                issues.Add(new("Workers", "0", $"[{day.Date}/{d.ShiftTypeId}]에 필요한 인원은 {d.Required}명이나 등록된 근무자가 없습니다."));
        if (s.Rules.Any(r => r.Enabled && r.Kind == RuleKind.MinRestHours))
        {
            var used = days.SelectMany(d => d.Tracks).SelectMany(t => t.Demand).Where(d => d.Required > 0).Select(d => d.ShiftTypeId).ToHashSet();
            foreach (var t in s.ShiftTypes.Where(t => used.Contains(t.Id) && (t.Start is null || t.End is null)))
                issues.Add(new($"ShiftTypes[{t.Id}].Start/End", "", $"최소 휴식 시간을 검사하려면 [{t.Name}]의 시작·종료 시각을 입력해 주세요."));
        }
        return issues;
    }

    public static IReadOnlyList<ValidationIssue> ValidatePositions(Settings s, StartPositions positions, string? yearMonth = null)
    {
        var result = new List<ValidationIssue>();
        foreach (var t in s.Tracks)
        {
            if (s.Mode == ScheduleMode.Sequential && t.Form == TrackForm.Queue)
            {
                var id = positions.QueueNext.GetValueOrDefault(t.Id);
                bool vacant = id is null && yearMonth is not null &&
                    EmploymentPeriod.QueueStart(s, t, DayResolver.MonthStart(yearMonth), null) is null;
                if (!vacant && (id is null || !t.QueueWorkerIds.Contains(id)))
                    result.Add(new($"StartPositions.QueueNext[{t.Id}]", "", "목록 안의 다음 차례를 골라 주세요."));
            }
            if (t.Form == TrackForm.Pattern && (s.Mode == ScheduleMode.Sequential || s.Rules.Any(r => r.Enabled && r.Kind is RuleKind.PatternOrder or RuleKind.PatternRunLength))) foreach (var worker in t.PatternWorkerIds)
                if (!positions.Map.TryGetValue(worker, out var map) || !map.TryGetValue(t.Id, out var p) || p.StepIndex < 0 || p.StepIndex >= t.Steps.Count || p.DayInStep < 1 || p.DayInStep > t.Steps[p.StepIndex].Days) result.Add(new($"StartPositions.Map[{worker}][{t.Id}]", "", "유효한 단계와 일차를 골라 주세요."));
        }
        return result;
    }

    public static IReadOnlyList<string> References(Settings s, string shiftId) =>
        s.Tracks.Where(t => t.QueueShiftTypeId == shiftId || t.Steps.Any(p => p.ShiftTypeId == shiftId)).Select(t => "트랙:" + t.Id)
        .Concat(s.DateExceptions.Where(e => e.Demand.Any(d => d.ShiftTypeId == shiftId)).Select(e => "예외 수요:" + e.Date))
        .Concat(s.Rules.Where(r => ReferencedShifts(r.Params).Contains(shiftId)).Select(r => "규칙 목록:" + r.RuleId)).ToArray();

    private static IEnumerable<string> ReferencedShifts(RuleParams p) => p switch
    {
        ShiftMaxConsecutiveParams x => [x.ShiftTypeId], RestAfterShiftParams x => [x.ShiftTypeId],
        ForbiddenNextParams x => [x.FromShiftTypeId, x.ToShiftTypeId], AllowedWorkersParams x => [x.ShiftTypeId],
        DailyStaffingParams x => x.Demands.Select(d => d.ShiftTypeId), _ => []
    };
    [GeneratedRegex("^#[0-9a-fA-F]{6}$")] private static partial Regex Rgb();
}
