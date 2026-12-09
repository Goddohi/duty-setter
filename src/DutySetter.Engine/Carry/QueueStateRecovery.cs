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
                bool manualMismatch = replay is not null && actual.Any(c => c.Origin == CellOrigin.Manual && !replay.Cells.Any(x => x.Date == c.Date && x.TrackId == c.TrackId && x.WorkerId == c.WorkerId && x.State == CellState.Shift));
                bool savedMismatch = replay is not null && source is not null && source.EndPositions.QueueNext.TryGetValue(track.Id, out var savedNext)
                    && savedNext != replay.EndPositions.QueueNext.GetValueOrDefault(track.Id);
                if (settings.Mode == ScheduleMode.Sequential && (manualMismatch || savedMismatch) && actual.Length > 0 && oldTrack is not null)
                {
                    var last = actual.OrderBy(c => c.Date).Last(); var index = oldTrack.QueueWorkerIds.ToList().IndexOf(last.WorkerId!);
                    next = oldTrack.QueueWorkerIds[(index + 1) % oldTrack.QueueWorkerIds.Count];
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
}
