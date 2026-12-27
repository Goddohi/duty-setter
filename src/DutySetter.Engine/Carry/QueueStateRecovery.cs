using DutySetter.Engine.Sequential;

namespace DutySetter.Engine.Carry;

public static class QueueStateRecovery
{
    public static RecoveryResult Recover(string yearMonth, Settings settings, IReadOnlyList<ConfirmedRoster> history)
    {
        var firstDay = DayResolver.MonthStart(yearMonth);
        var previousMonth = EngineContext.Month(firstDay.AddMonths(-1));
        var skipped = new Dictionary<string,string>(StringComparer.Ordinal);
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
        var turnDifferences = new SortedDictionary<string,QueueTurnDifference>(StringComparer.Ordinal);
        var deferred = new SortedDictionary<string, IReadOnlyList<DeferredTurn>>(StringComparer.Ordinal);
        var map = new SortedDictionary<string, IReadOnlyDictionary<string, TrackPosition>>(StringComparer.Ordinal);
        Expansion? actualState = null;
        Expansion? expected = null;
        if (source is not null)
        {
            var old = source.Snapshot.Settings;
            if (old.Tracks.Any(t => t.Form == TrackForm.Queue && source.Snapshot.OpeningPositions.QueueNext.ContainsKey(t.Id)))
            {
                var req = new GenerateInput(source.YearMonth, old, source.Snapshot.OpeningPositions, history.Where(h => string.CompareOrdinal(h.YearMonth, source.YearMonth) < 0).ToArray());
                var ctx = EngineContext.Create(req, old, source.Snapshot.OpeningPositions, source.Snapshot.OpeningBaselines);
                // Replay the original order, then check employment against the target month's current roster.
                actualState=QueueExpander.Recalculate(source.Cells,ctx,source.EndPositions,projectCarry:false);
                // Comparing against a generated roster can reveal an edit. Only the
                // actual cells can say whether a particular turn was paid.
                if(settings.Mode==ScheduleMode.Sequential)
                    expected=SequentialExpander.Expand(ctx,CancellationToken.None,source.Cells.Where(cell=>cell.IsDateLocked).ToArray());
            }
        }
        foreach (var track in settings.Tracks)
        {
            var oldTrack = source?.Snapshot.Settings.Tracks.FirstOrDefault(t => t.Id == track.Id);
            if (track.Form == TrackForm.Queue)
            {
                if (oldTrack is not null && (oldTrack.Form != TrackForm.Queue || oldTrack.QueueWorkerIds.Count == 0))
                {
                    if (EmploymentPeriod.QueueStart(settings, track, firstDay, null) is { } first) queueNext[track.Id] = first;
                    deferred[track.Id] = [];
                    if (settings.Mode == ScheduleMode.Sequential)
                        issues.Add(new($"StartPositions.QueueNext[{track.Id}]", $"[{track.Name}]의 형식이 변경되어 다음 차례와 보류 목록을 새로 확인해 주세요."));
                    continue;
                }
                var end=source?.Snapshot.OpeningPositions.QueueNext.ContainsKey(track.Id)==true
                    ?actualState?.EndPositions:source?.EndPositions;
                string? next=end?.QueueNext.GetValueOrDefault(track.Id);
                var state=end?.QueueDeferred.GetValueOrDefault(track.Id)??[];
                var actual = source?.Cells.Where(c => c.TrackId == track.Id && c.State == CellState.Shift && c.Origin != CellOrigin.Adjusted).ToArray() ?? [];
                bool SameAssignment(RosterCell a, RosterCell b) => a.Date == b.Date && a.TrackId == b.TrackId && a.WorkerId == b.WorkerId && a.ShiftTypeId == b.ShiftTypeId && a.State == b.State;
                var generated = expected?.Cells.Where(c => c.TrackId == track.Id && c.State == CellState.Shift).ToArray() ?? [];
                bool deleted = generated.Any(c => !actual.Any(x => SameAssignment(c, x)) &&
                    !(source?.Cells.Any(x => x.Origin == CellOrigin.Adjusted && x.Date == c.Date && x.TrackId == c.TrackId && x.ShiftTypeId == c.ShiftTypeId) ?? false));
                bool manualMismatch = expected is not null && (deleted || actual.Any(c => c.Origin == CellOrigin.Manual && !generated.Any(x => SameAssignment(c, x))));
                var savedNext=source?.EndPositions.QueueNext.GetValueOrDefault(track.Id);
                string? Eligible(string? cursor) => cursor is null ? null :
                    EmploymentPeriod.QueueStart(settings, track, firstDay, cursor, oldTrack?.QueueWorkerIds);
                if (next is not null && !track.QueueWorkerIds.Contains(next))
                    notes.Add(new($"StartPositions.QueueNext[{track.Id}]", "다음 차례가 명단에서 제거되어 다음 구성원으로 이동했습니다."));
                var raw = next;
                next = Eligible(next);
                savedNext = savedNext == raw ? next : Eligible(savedNext);
                if (raw is not null && raw != next && track.QueueWorkerIds.Contains(raw)) skipped[track.Id] = raw;
                bool savedMismatch=savedNext is not null&&savedNext!=next;
                if (settings.Mode == ScheduleMode.Sequential && source is not null && oldTrack?.Form == TrackForm.Queue && !source.EndPositions.QueueDeferred.ContainsKey(track.Id))
                    issues.Add(new($"StartPositions.QueueDeferred[{track.Id}]", $"[{track.Name}]의 저장 보류 목록이 없어 당시 입력으로 재생했습니다. 다음 차례와 보류 목록을 확인해 주세요."));
                if(savedMismatch&&savedNext is not null&&next is not null)
                {
                    turnDifferences[track.Id]=new(savedNext,next);
                    issues.Add(new($"StartPositions.QueueNext[{track.Id}]", $"[{track.Name}]의 저장한 차례와 재계산 제안을 확인해 주세요."));
                    next=savedNext;
                }
                else if (settings.Mode == ScheduleMode.Sequential && (manualMismatch || savedMismatch) && oldTrack is not null)
                    issues.Add(new($"StartPositions.QueueNext[{track.Id}]", $"[{track.Name}]의 수정 내역과 저장 순번이 다릅니다. 다음 차례와 보류 목록을 확인해 주세요."));
                if (raw is null)
                {
                    next = EmploymentPeriod.QueueStart(settings, track, firstDay, null);
                    if (settings.Mode == ScheduleMode.Sequential && (source is null || next is not null))
                        issues.Add(new($"StartPositions.QueueNext[{track.Id}]", "다음 차례 한 명을 확인해 주세요."));
                }
                if (next is not null) queueNext[track.Id] = next;
                deferred[track.Id] = DeferredTurns.ForMonth(state, settings, firstDay);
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
        return new(QueueExpander.NormalizeOpening(new(map,queueNext,deferred),settings),issues,notes){QueueTurnDifferences=turnDifferences,SkippedQueueWorkers=skipped};
    }

}
