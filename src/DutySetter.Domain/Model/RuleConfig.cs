namespace DutySetter.Domain.Model;

public record RuleConfig(string RuleId, RuleKind Kind, bool Enabled,
                  Severity Severity, RuleParams Params);

[System.Text.Json.Serialization.JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]
[System.Text.Json.Serialization.JsonDerivedType(typeof(NoParams), "NoParams")]
[System.Text.Json.Serialization.JsonDerivedType(typeof(DailyStaffingParams), "DailyStaffingParams")]
[System.Text.Json.Serialization.JsonDerivedType(typeof(MaxConsecutiveParams), "MaxConsecutiveParams")]
[System.Text.Json.Serialization.JsonDerivedType(typeof(MinRestParams), "MinRestParams")]
[System.Text.Json.Serialization.JsonDerivedType(typeof(DayBalanceParams), "DayBalanceParams")]
[System.Text.Json.Serialization.JsonDerivedType(typeof(ShiftMaxConsecutiveParams), "ShiftMaxConsecutiveParams")]
[System.Text.Json.Serialization.JsonDerivedType(typeof(RestAfterShiftParams), "RestAfterShiftParams")]
[System.Text.Json.Serialization.JsonDerivedType(typeof(ForbiddenNextParams), "ForbiddenNextParams")]
[System.Text.Json.Serialization.JsonDerivedType(typeof(AllowedWorkersParams), "AllowedWorkersParams")]
[System.Text.Json.Serialization.JsonDerivedType(typeof(WorkRelationParams), "WorkRelationParams")]
[System.Text.Json.Serialization.JsonDerivedType(typeof(FixedWeekdayParams), "FixedWeekdayParams")]
public abstract record RuleParams;

public record NoParams : RuleParams;

public record StaffingDemand(DayClass Class, string? TrackId, string ShiftTypeId, int Required);

public record DailyStaffingParams(IReadOnlyList<StaffingDemand> Demands) : RuleParams;

public record MaxConsecutiveParams(int Days) : RuleParams;

public record MinRestParams(int Minutes) : RuleParams;

public record DayBalanceParams(int Tolerance) : RuleParams;

public record ShiftMaxConsecutiveParams(string ShiftTypeId, int Days) : RuleParams;

public record RestAfterShiftParams(string ShiftTypeId, int RestDays) : RuleParams;

public record ForbiddenNextParams(string FromShiftTypeId, string ToShiftTypeId) : RuleParams;

public record AllowedWorkersParams(string ShiftTypeId, IReadOnlyList<string> WorkerIds) : RuleParams;

public record FixedWeekdayParams(string WorkerId, IReadOnlyList<DayOfWeek> Days, string TrackId) : RuleParams
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<DayClass>? DayClasses { get; init; }
}

public record WorkRelationParams(RelationKind Relation, string WorkerA, string WorkerB,
                          DateOnly? From, DateOnly? To) : RuleParams
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool SharedSlot { get; init; }
}
