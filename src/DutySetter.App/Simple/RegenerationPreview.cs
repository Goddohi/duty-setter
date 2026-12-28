using DutySetter.Domain.Calendar;
using DutySetter.Domain.Model;
using DutySetter.Domain.Rules;
using DutySetter.Engine;
using DutySetter.Engine.Sequential;

namespace DutySetter.App.Simple;

internal static class RegenerationPreview
{
    internal const string Unchanged = " (변경 없음)";
    internal const string TurnHeading = "다음 달 정규 순번 · 현재 → 다시 만든 뒤";

    // A pair occupies one seat. Match unchanged seats before counting replacements,
    // so a different ordering of the same people never appears as a change.
    private static ILookup<(DateOnly, string?, string?), string> Seats(DraftRoster draft) =>
        SharedSeats.Group(draft.Cells.Where(c => c.State == CellState.Shift), draft.Snapshot.Settings)
            .ToLookup(unit => (unit[0].Date, unit[0].TrackId, unit[0].ShiftTypeId),
                unit => string.Join("|", unit.Select(c => c.WorkerId).Order(StringComparer.Ordinal)));

    public static string? Confirmation(DraftRoster before, DraftRoster after, bool confirmed,
        IReadOnlyList<ConfirmedRoster> prior, int lockedSeats, CancellationToken ct)
    {
        var oldSeats = Seats(before);
        var newSeats = Seats(after);
        int changes = oldSeats.Select(g => g.Key).Union(newSeats.Select(g => g.Key)).Sum(key =>
        {
            var old = oldSeats[key];
            var next = newSeats[key];
            return Math.Max(old.Count(), next.Count()) - old.Intersect(next, StringComparer.Ordinal).Count();
        });

        // A manually edited draft has not yet run the turn replay used on confirmation.
        bool hasManual = before.Cells.Any(c => c.Origin == CellOrigin.Manual);
        var current = !confirmed && hasManual
            ? RosterReview.RecalculateTurns(before, prior, ct).EndPositions : before.EndPositions;
        var oldTurns = current.QueueNext;
        var newTurns = after.EndPositions.QueueNext;
        var oldSettings = before.Snapshot.Settings;
        var newSettings = after.Snapshot.Settings;
        var first = DayResolver.MonthStart(after.YearMonth).AddMonths(1);
        var oldDeferred = current.QueueDeferred.ToDictionary(p => p.Key, p => DeferredTurns.ForMonth(p.Value, newSettings, first));
        var newDeferred = after.EndPositions.QueueDeferred.ToDictionary(p => p.Key, p => DeferredTurns.ForMonth(p.Value, newSettings, first));
        var ids = newTurns.Keys.Union(oldTurns.Keys).Union(newDeferred.Keys).Union(oldDeferred.Keys).ToArray();
        bool SameDeferred(string id)
        {
            var left = oldDeferred.GetValueOrDefault(id) ?? [];
            var right = newDeferred.GetValueOrDefault(id) ?? [];
            // AdditionalTrackIds is a list, so record equality alone compares its reference.
            return left.Count == right.Count && left.Zip(right).All(pair =>
                pair.First with { AdditionalTrackIds = null } == pair.Second with { AdditionalTrackIds = null } &&
                (pair.First.AdditionalTrackIds ?? []).SequenceEqual(pair.Second.AdditionalTrackIds ?? []));
        }
        // A legacy end cursor may still point at a retired worker. Resolve both
        // sides against the receiving month's roster, just like the next-turn card.
        var basis = new MonthlyQueueBasis(newSettings, EngineContext.Month(first));
        string? Regular(string id, StartPositions positions)
        {
            var track = newSettings.Tracks.FirstOrDefault(t => t.Id == id && t.Form == TrackForm.Queue);
            if (track is null || !positions.QueueNext.TryGetValue(id, out var cursor)) return null;
            var oldOrder = oldSettings.Tracks.FirstOrDefault(t => t.Id == id)?.QueueWorkerIds;
            var eligible = EmploymentPeriod.QueueStart(newSettings, track, first, cursor, oldOrder);
            return eligible is null ? null : basis.ResolveCursor(track, eligible).Next;
        }
        var regular = ids.ToDictionary(id => id, id => (Before: Regular(id, current), After: Regular(id, after.EndPositions)));
        if (changes == 0 && ids.All(id => regular[id].Before == regular[id].After && SameDeferred(id))) return null;
        var oldNames = WorkerLabels.For(oldSettings.Workers);
        var newNames = WorkerLabels.For(newSettings.Workers);
        static string Name(IReadOnlyDictionary<string, string> names, string? id) =>
            id is null ? "없음" : names.GetValueOrDefault(id) ?? "미정";
        static string Priority(IReadOnlyDictionary<string, string> names, IReadOnlyList<DeferredTurn>? turns) =>
            turns is not { Count: > 0 } ? "없음" :
                string.Join(", ", DeferredTurns.Ordered(turns).Select(turn => Name(names, turn.WorkerId)));
        var lines = new List<string>
        {
            confirmed ? "월 전체 확정본을 해제하고 초안으로 다시 만듭니다. 후속 확정본의 기준도 다시 계산됩니다." :
                lockedSeats == 0 ? (hasManual ? "기존 초안의 수동 수정 칸을 포함한 모든 칸을 다시 배정합니다." :
                    "기존 초안의 모든 칸을 다시 배정합니다.") :
                "기존 초안의 확정하지 않은 칸을 다시 배정합니다.",
            $"배정이 바뀌는 칸은 {changes}칸입니다."
        };
        if (lockedSeats > 0) lines.Add($"확정한 칸은 유지합니다. 총 {lockedSeats}칸입니다.");
        if (ids.Length > 0) lines.Add("\n" + TurnHeading);
        foreach (var id in ids.OrderBy(id => regular[id].Before == regular[id].After && SameDeferred(id)))
        {
            var settings = newTurns.ContainsKey(id) || newDeferred.ContainsKey(id) ? newSettings : oldSettings;
            var track = settings.Tracks.FirstOrDefault(t => t.Id == id);
            var type = settings.ShiftTypes.FirstOrDefault(t => t.Id == track?.QueueShiftTypeId);
            var caption = settings.ScheduleGrouping == ScheduleGrouping.AllTogether
                ? DisplayNames.Shift(type) : type?.Name ?? track?.Name ?? "근무";
            var status = regular[id].Before == regular[id].After ? Unchanged : "";
            lines.Add($"{caption} · {Name(oldNames, regular[id].Before)} → {Name(newNames, regular[id].After)}{status}");
            var previousTurns = oldDeferred.GetValueOrDefault(id);
            var upcomingTurns = newDeferred.GetValueOrDefault(id);
            if (previousTurns is { Count: > 0 } || upcomingTurns is { Count: > 0 })
            {
                var previous = Priority(oldNames, previousTurns);
                var upcoming = Priority(newNames, upcomingTurns);
                var detail = SameDeferred(id) ? Unchanged : previous == upcoming ? " (보류 기록 변경)" : "";
                lines.Add($"  우선 배정 · {previous} → {upcoming}{detail}");
            }
        }
        return string.Join("\n", lines);
    }
}
