using DutySetter.Engine.Sequential;

namespace DutySetter.Engine.Carry;

public static class QueueStateRecovery
{
    public static RecoveryResult Recover(string yearMonth, Settings settings, IReadOnlyList<ConfirmedRoster> history)
    {
        var previousMonth = EngineContext.Month(DayResolver.MonthStart(yearMonth).AddMonths(-1));
        var previous = history.SingleOrDefault(h => h.YearMonth == previousMonth);
        var issues = new List<RecoveryIssue>(); var notes = new List<RecoveryIssue>();
        var source = previous;
        bool modeReturn = settings.Mode == ScheduleMode.Sequential && previous?.Snapshot.Settings.Mode == ScheduleMode.Fairness;
        if (modeReturn)
        {
            source = history.Where(h => string.CompareOrdinal(h.YearMonth, yearMonth) < 0 && h.Snapshot.Settings.Mode == ScheduleMode.Sequential).OrderBy(h => h.YearMonth, StringComparer.Ordinal).LastOrDefault();
            issues.Add(new("StartPositions", "마지막 순서대로 배치의 다음 차례와 보류 목록을 확인해 주세요. 공정성 실적으로 추정하지 않습니다."));
        }
        var queueNext = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var deferred = new SortedDictionary<string, IReadOnlyList<DeferredTurn>>(StringComparer.Ordinal);
        var map = new SortedDictionary<string, IReadOnlyDictionary<string, TrackPosition>>(StringComparer.Ordinal);
        Expansion? replay = null;
        if (source is not null)
        {
            var old = source.Snapshot.Settings;
            if (old.Tracks.All(t => t.Form != TrackForm.Queue || source.Snapshot.OpeningPositions.QueueNext.ContainsKey(t.Id)))
            {
                var req = new GenerateInput(source.YearMonth, old, source.Snapshot.OpeningPositions, history.Where(h => string.CompareOrdinal(h.YearMonth, source.YearMonth) < 0).ToArray());
                var ctx = EngineContext.Create(req, old, source.Snapshot.OpeningPositions, source.Snapshot.OpeningBaselines);
                replay = SequentialExpander.Expand(ctx, CancellationToken.None);
            }
        }
        foreach (var track in settings.Tracks)
        {
            var oldTrack = source?.Snapshot.Settings.Tracks.FirstOrDefault(t => t.Id == track.Id);
            if (track.Form == TrackForm.Queue)
            {
                if (oldTrack is not null && (oldTrack.Form != TrackForm.Queue || oldTrack.QueueWorkerIds.Count == 0))
                {
                    if (track.QueueWorkerIds.FirstOrDefault() is { } first) queueNext[track.Id] = first;
                    deferred[track.Id] = [];
                    if (settings.Mode == ScheduleMode.Sequential)
                        issues.Add(new($"StartPositions.QueueNext[{track.Id}]", $"[{track.Name}]의 형식이 변경되어 다음 차례와 보류 목록을 새로 확인해 주세요."));
                    continue;
                }
                string? next = source?.EndPositions.QueueNext.GetValueOrDefault(track.Id);
                var state = source?.EndPositions.QueueDeferred.GetValueOrDefault(track.Id) ?? replay?.EndPositions.QueueDeferred.GetValueOrDefault(track.Id) ?? [];
                if (next is null) next = replay?.EndPositions.QueueNext.GetValueOrDefault(track.Id);
                var actual = source?.Cells.Where(c => c.TrackId == track.Id && c.State == CellState.Shift && c.Origin != CellOrigin.Adjusted).ToArray() ?? [];
                bool SameAssignment(RosterCell a, RosterCell b) => a.Date == b.Date && a.TrackId == b.TrackId && a.WorkerId == b.WorkerId && a.ShiftTypeId == b.ShiftTypeId && a.State == b.State;
                var expected = replay?.Cells.Where(c => c.TrackId == track.Id && c.State == CellState.Shift).ToArray() ?? [];
                bool deleted = expected.Any(c => !actual.Any(x => SameAssignment(c, x)) &&
                    !(source?.Cells.Any(x => x.Origin == CellOrigin.Adjusted && x.Date == c.Date && x.TrackId == c.TrackId && x.ShiftTypeId == c.ShiftTypeId) ?? false));
                bool manualMismatch = replay is not null && (deleted || actual.Any(c => c.Origin == CellOrigin.Manual && !expected.Any(x => SameAssignment(c, x))));
                bool savedMismatch = replay is not null && source is not null && source.EndPositions.QueueNext.TryGetValue(track.Id, out var savedNext)
                    && savedNext != replay.EndPositions.QueueNext.GetValueOrDefault(track.Id);
                if (settings.Mode == ScheduleMode.Sequential && source is not null && oldTrack?.Form == TrackForm.Queue && !source.EndPositions.QueueDeferred.ContainsKey(track.Id))
                    issues.Add(new($"StartPositions.QueueDeferred[{track.Id}]", $"[{track.Name}]의 저장 보류 목록이 없어 당시 입력으로 재생했습니다. 다음 차례와 보류 목록을 확인해 주세요."));
                if (settings.Mode == ScheduleMode.Sequential && (manualMismatch || savedMismatch) && oldTrack is not null)
                {
                    var last = actual.OrderBy(c => c.Date).LastOrDefault();
                    if (last is not null) { next=SharedSeats.NextAfter(source!.Snapshot.Settings,last.Date,oldTrack.QueueWorkerIds,last.WorkerId!); }
                    else next = source?.Snapshot.OpeningPositions.QueueNext.GetValueOrDefault(track.Id) ?? track.QueueWorkerIds.FirstOrDefault();
                    // A deleted fulfillment must not silently consume a saved deferred turn.
                    // Pair against the complete replay trace: opening debt can already have been
                    // fulfilled, and the same worker can defer and fulfill again within this month.
                    var fulfillmentTurns = source is null ? new Dictionary<(DateOnly, string), DeferredTurn>()
                        : MatchFulfillments(source.Snapshot.Settings, source.Snapshot.OpeningPositions, oldTrack, replay?.Events ?? source.TurnEvents);
                    foreach (var missing in expected.Where(c => c.FulfillsDeferredTurn && !actual.Any(x => SameAssignment(c, x))))
                    {
                        if (fulfillmentTurns.TryGetValue((missing.Date, missing.WorkerId!), out var turn))
                            state = DeferredTurns.Ordered(state.Append(turn));
                        else issues.Add(new($"StartPositions.QueueDeferred[{track.Id}]", $"[{track.Name}]의 삭제된 보류 이행과 대응하는 보류를 찾지 못했습니다. 보류 목록을 확인해 주세요."));
                    }
                    issues.Add(new($"StartPositions.QueueNext[{track.Id}]", $"[{track.Name}]의 수정 내역과 저장 순번이 다릅니다. 다음 차례와 보류 목록을 확인해 주세요."));
                }
                if (next is null)
                {
                    next = track.QueueWorkerIds.FirstOrDefault();
                    if (settings.Mode == ScheduleMode.Sequential) issues.Add(new($"StartPositions.QueueNext[{track.Id}]", "다음 차례 한 명을 확인해 주세요."));
                }
                if (next is not null && !track.QueueWorkerIds.Contains(next))
                {
                    var oldIds = oldTrack?.QueueWorkerIds ?? [];
                    var index = oldIds.ToList().IndexOf(next);
                    next = Enumerable.Range(1, oldIds.Count).Select(i => oldIds[(Math.Max(0, index) + i) % oldIds.Count]).FirstOrDefault(track.QueueWorkerIds.Contains) ?? track.QueueWorkerIds.FirstOrDefault();
                    notes.Add(new($"StartPositions.QueueNext[{track.Id}]", "다음 차례가 명단에서 제거되어 다음 구성원으로 이동했습니다."));
                }
                if (next is not null) queueNext[track.Id] = next;
                deferred[track.Id] = DeferredTurns.Ordered(state);
            }
            else if (settings.Mode == ScheduleMode.Sequential || settings.Rules.Any(r => r.Enabled && r.Kind is RuleKind.PatternOrder or RuleKind.PatternRunLength))
            {
                foreach (var id in track.PatternWorkerIds)
                {
                    var result = source is not null && oldTrack?.Form == TrackForm.Pattern ? PositionRecovery.Recover(source, oldTrack, id) : new PatternRecovery(new(0, 1), "missing");
                    if (!map.TryGetValue(id, out var person)) map[id] = person = new SortedDictionary<string, TrackPosition>(StringComparer.Ordinal);
                    ((SortedDictionary<string, TrackPosition>)person)[track.Id] = result.Position ?? new(0, 1);
                    if (result.State != "ready" || source?.Snapshot.Settings.PatternVersion != settings.PatternVersion || oldTrack is null || !oldTrack.PatternWorkerIds.SequenceEqual(track.PatternWorkerIds))
                        issues.Add(new($"StartPositions.Map[{id}][{track.Id}]", $"패턴 시작 위치 확인이 필요합니다: {result.State}."));
                }
            }
        }
        // Notes about harmless queue edits are delivered by the generator separately from blocking issues.
        return new(new(map, queueNext, deferred), issues, notes);
    }

    private static Dictionary<(DateOnly Date, string WorkerId), DeferredTurn> MatchFulfillments(
        Settings settings, StartPositions opening, PatternTrack track, IReadOnlyList<TurnEvent> events)
    {
        var pending = DeferredTurns.Ordered(opening.QueueDeferred.GetValueOrDefault(track.Id) ?? [])
            .ToDictionary(t => t.WorkerId, StringComparer.Ordinal);
        var matches = new Dictionary<(DateOnly, string), DeferredTurn>();
        // Stable event order matters when a fulfilled/removed debt is followed by a new
        // deferral on the same date. Do not group by worker or select the oldest event.
        foreach (var item in events.Select((value, index) => (value, index)).Where(e => e.value.TrackId == track.Id)
                     .OrderBy(e => e.value.Date).ThenBy(e => e.index))
        {
            var e = item.value;
            switch (e.Kind)
            {
                case TurnEventKind.Deferred:
                    // Reconstruct the seat's original queue position, not the partner's
                    // individual position. Use the relationship active on the skip date.
                    var leader = SharedSeats.Units(settings, e.Date, track.QueueWorkerIds)
                        .FirstOrDefault(unit => unit.Contains(e.WorkerId))?[0] ?? e.WorkerId;
                    pending.TryAdd(e.WorkerId, new(e.WorkerId, e.Date, track.QueueWorkerIds.ToList().IndexOf(leader)));
                    break;
                case TurnEventKind.Fulfilled:
                    if (pending.Remove(e.WorkerId, out var turn)) matches[(e.Date, e.WorkerId)] = turn;
                    break;
                case TurnEventKind.Removed:
                    pending.Remove(e.WorkerId);
                    break;
            }
        }
        return matches;
    }
}
