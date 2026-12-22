namespace DutySetter.Domain.Rules;

public static class ShiftEligibility
{
    public static IReadOnlyList<ShiftType> ActiveTypes(Settings settings)
    {
        var referenced=settings.Tracks.SelectMany(track=>track.Form==TrackForm.Queue?[track.QueueShiftTypeId]:
            track.Steps.Select(step=>step.ShiftTypeId))
            .Concat(settings.Rules.Where(rule=>rule.Enabled).Select(rule=>rule.Params).OfType<DailyStaffingParams>()
                .SelectMany(rule=>rule.Demands.Where(demand=>demand.Required>0).Select(demand=>demand.ShiftTypeId)))
            .Concat(settings.DateExceptions.SelectMany(exception=>exception.Demand.Where(demand=>demand.Required>0).Select(demand=>demand.ShiftTypeId)))
            .ToHashSet(StringComparer.Ordinal);
        return settings.ShiftTypes.Where(type=>!type.Archived&&referenced.Contains(type.Id)).ToArray();
    }

    public static bool Allows(Settings settings, Worker worker, string shiftId, IReadOnlySet<string>? active = null) =>
        worker.CanWorkShift(shiftId) && !settings.Rules.Any(rule =>
            rule.Enabled && rule.Severity == Severity.Required && (active is null || active.Contains(rule.RuleId)) &&
            rule.Params is AllowedWorkersParams list && list.ShiftTypeId == shiftId && !list.WorkerIds.Contains(worker.Id));
}
