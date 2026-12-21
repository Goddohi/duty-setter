namespace DutySetter.Engine.Diagnosis;

public static class Precheck
{
    public static InfeasibilityReport? Check(SolveRequest request, CancellationToken ct)
    {
        var ctx = request.Ctx; var s = EngineContext.ActiveSettings(ctx.Settings, request.ActiveRuleIds);
        var activeCtx = ctx with { Settings = s };
        bool Available(Worker worker, DemandSlot slot)
        {
            var pin=request.PinnedAssignments.GetValueOrDefault(slot);
            if(pin?.IsDateLocked==true)return pin.WorkerId==worker.Id;
            return (pin is null||pin.WorkerId==worker.Id)&&EngineContext.Members(s,slot).Any(w=>w.Id==worker.Id)&&
                EngineContext.Available(s,worker,slot);
        }
        InfeasibilityReport Report(IEnumerable<string> rules, IEnumerable<DateOnly> dates, int need, int possible, string detail) =>
            new(Confidence.PROVEN, rules.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray(), dates.Distinct().Order().ToArray(), [], new(need, possible, detail), null, "이 설정으로는 불가능합니다.");
        var staffing = s.Rules.FirstOrDefault(r => r.Enabled && r.Kind == RuleKind.DailyStaffing && r.Severity == Severity.Required);
        if (staffing is not null)
        {
            foreach (var day in request.Demand.Slots.GroupBy(d => d.Date))
            {
                ct.ThrowIfCancellationRequested();
                var slots = day.ToArray(); var capacity = s.AllowMultipleShiftsPerDay ? s.MaxShiftsPerDay : 1;
                var lockedPeople=slots.Select(slot=>request.PinnedAssignments.GetValueOrDefault(slot)).Where(c=>c?.IsDateLocked==true)
                    .Select(c=>c!.WorkerId).ToHashSet();
                var workers = s.Workers.Where(w => !w.Archived||lockedPeople.Contains(w.Id)).OrderBy(w => w.DisplayOrder).ThenBy(w => w.Id, StringComparer.Ordinal).ToArray();
                var clones = workers.SelectMany(w => Enumerable.Range(0, capacity).Select(i => (Worker: w, Index: i))).ToArray();
                var owner = Enumerable.Repeat(-1, clones.Length).ToArray();
                bool Match(int slot, HashSet<int> seen)
                {
                    for (int j = 0; j < clones.Length; j++)
                    {
                        if (seen.Contains(j) || !Available(clones[j].Worker, slots[slot])) continue;
                        seen.Add(j);
                        if (owner[j] < 0 || Match(owner[j], seen)) { owner[j] = slot; return true; }
                    }
                    return false;
                }
                int matched = 0; for (int i = 0; i < slots.Length; i++) if (Match(i, [])) matched++;
                if (matched < slots.Length)
                {
                    var facts = s.Rules.Where(r => r.Enabled && r.Severity == Severity.Required && r.Kind is RuleKind.Unavailable or RuleKind.ShiftSpecific).Select(r => r.RuleId);
                    return Report(facts.Prepend(staffing.RuleId), [day.Key], slots.Length, matched, $"[{day.Key}]: 필요 {slots.Length}명, 가능한 사람 {matched}명입니다. 입사·퇴사 기간, 유형 가능자와 불가일을 확인해 주세요.");
                }
                var relations = s.Rules.Where(r => r.Enabled && r.Severity == Severity.Required && r.Kind == RuleKind.WorkRelation).Select(RosterEvaluator.CreateRule).ToArray();
                // Exhaust the small daily relation problem. A bounded/unfinished check never claims proof.
                if (relations.Length > 0 && slots.Length <= 8 && workers.Length <= 12)
                {
                    int visits = 0; bool cut = false; var cells = new List<RosterCell>();
                    bool Fill(int i)
                    {
                        ct.ThrowIfCancellationRequested();
                        if (++visits > 20000) { cut = true; return false; }
                        if (i == slots.Length) return relations.All(r => r.CheckDayComplete(new PartialRoster(cells), day.Key, activeCtx).Allowed);
                        if(request.PinnedAssignments.GetValueOrDefault(slots[i]) is {IsDateLocked:true} held)
                        {
                            cells.Add(held);bool found=Fill(i+1);cells.RemoveAt(cells.Count-1);return found;
                        }
                        foreach (var w in workers.Where(w => Available(w, slots[i])))
                        {
                            var c = EngineContext.Cell(slots[i], w.Id);
                            if (!EngineContext.CanAdd(cells, c, activeCtx) || relations.Any(r => !r.CanAssign(new PartialRoster(cells), new(c.Date, w.Id, c.ShiftTypeId!, c.TrackId), activeCtx).Allowed)) continue;
                            cells.Add(c); if (Fill(i + 1)) return true; cells.RemoveAt(cells.Count - 1);
                            if (cut) return false;
                        }
                        return false;
                    }
                    if (!Fill(0) && !cut) return Report(relations.Select(r => r.RuleId).Prepend(staffing.RuleId), [day.Key], slots.Length, 0, "기간·가용성·구조와 필수 관계를 함께 만족하는 일자 배정이 없습니다.");
                }
            }
            foreach (var r in s.Rules.Where(r => r.Enabled && r.Severity == Severity.Required && r.Params is MaxConsecutiveParams))
            {
                var k = ((MaxConsecutiveParams)r.Params).Days;
                for (int i = 0; i + k < ctx.Days.Count; i++)
                {
                    var dates = ctx.Days.Skip(i).Take(k + 1).Select(d => d.Date).ToHashSet();
                    var slots = request.Demand.Slots.Where(d => dates.Contains(d.Date)).ToArray();
                    var possible = s.Workers.Where(w => !w.Archived).Sum(w => Math.Min(k, dates.Count(d => slots.Any(slot => slot.Date == d && EngineContext.Members(s, slot).Any(x => x.Id == w.Id) && EngineContext.Available(s, w, slot)))) * (s.AllowMultipleShiftsPerDay ? s.MaxShiftsPerDay : 1));
                    if (slots.Length > possible) return Report([r.RuleId, staffing.RuleId], dates, slots.Length, possible, $"첫 연속 상한 창: 수요 {slots.Length} > 수용 {possible}");
                }
            }
        }
        var fairness = s.Rules.FirstOrDefault(r => r.Enabled && r.Kind == RuleKind.Fairness && r.Severity == Severity.Required);
        if (staffing is not null && fairness is not null && s.Fairness.Total.Enabled && s.Fairness.Total.Tolerance == 0)
        {
            foreach (var g in ctx.FairnessGroups)
            {
                var members = FairnessGroupBuilder.ComparableMembers(g, activeCtx).ToHashSet(StringComparer.Ordinal);
                var count = members.Count;
                int sum = request.Demand.Slots.Count(slot => g.Demand.Any(d => d.TrackId == slot.TrackId && d.ShiftTypeId == slot.ShiftTypeId));
                if (s.Carry == CarryMode.Equalize) sum += ctx.Ledger.FirstOrDefault(l => l.GroupId == g.GroupId)?.Baselines.Where(b => members.Contains(b.WorkerId)).Sum(b => b.TotalShifts) ?? 0;
                if (count > 0 && sum % count != 0) return Report([fairness.RuleId], ctx.Days.Select(d => d.Date), sum, count, "총 슬롯이 비교 인원으로 나누어떨어지지 않아 편차 0을 만족할 수 없습니다.");
            }
        }
        return null;
    }
}
