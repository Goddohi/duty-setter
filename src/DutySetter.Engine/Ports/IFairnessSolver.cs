namespace DutySetter.Engine.Ports;

public enum GenerationStatus { OK, OK_WITH_WARNINGS, PATTERN_CONFLICT, INFEASIBLE, CONFIG_INVALID, CANCELLED }
public enum SolveKind { Found, ProvenInfeasible, Exhausted, BudgetExceeded, Cancelled }
public enum Confidence { PROVEN, EXHAUSTED, BUDGET, PATTERN_CONFLICT }
public sealed record SearchBudget(int Nodes = 200000, int LocalMoves = 20000, int DiagnosisNodes = 50000);
public sealed record DemandSlot(DateOnly Date, string? TrackId, string ShiftTypeId, int Index);
public sealed record Demand(IReadOnlyList<DemandSlot> Slots);
public sealed record QueueStartPreference(string TrackId,DateOnly Date,string WorkerId);
public sealed record Quotas(IReadOnlyDictionary<string, IReadOnlyDictionary<string, int>> ByGroup);
public sealed record SolveTrace(long Nodes, int Moves, DateOnly? StalledDate, IReadOnlyDictionary<string, int> Rejections);
public sealed record SolveRequest(EvaluationContext Ctx, Demand Demand, IReadOnlySet<string> ActiveRuleIds,
    Quotas? Quotas, SearchBudget Budget, int Seed, bool UsePatternInitial = true)
{
    public IReadOnlyList<QueueStartPreference> QueueStarts { get; init; } = [];
    public bool AllowQueueStartChanges { get; init; }
    public IReadOnlyDictionary<DemandSlot, RosterCell> PinnedAssignments { get; init; } = new Dictionary<DemandSlot, RosterCell>();
}
public sealed record SolveOutcome(SolveKind Kind, IReadOnlyList<RosterCell> Cells, SolveTrace Trace);
public interface IFairnessSolver { SolveOutcome Solve(SolveRequest request, CancellationToken cancellationToken); }
public sealed record Evidence(int? Required, int? Available, string Detail);
public sealed record InfeasibilityReport(Confidence Confidence, IReadOnlyList<string> RuleIds,
    IReadOnlyList<DateOnly> Dates, IReadOnlyList<string> WorkerIds, Evidence Evidence, DateOnly? StalledDate, string MessageKo);
public sealed record RecoveryIssue(string FieldPath, string MessageKo);
public sealed record QueueTurnDifference(string SavedWorkerId,string RecalculatedWorkerId);
public sealed record RecoveryResult(StartPositions Suggested, IReadOnlyList<RecoveryIssue> Issues, IReadOnlyList<RecoveryIssue>? Notes = null)
{
    public bool NeedsConfirmation => Issues.Count > 0;
    public IReadOnlyDictionary<string,string> SkippedQueueWorkers { get; init; } =
        new Dictionary<string,string>(StringComparer.Ordinal);
    public IReadOnlyDictionary<string,QueueTurnDifference> QueueTurnDifferences { get; init; } =
        new Dictionary<string,QueueTurnDifference>(StringComparer.Ordinal);
}
public sealed record GenerateInput(string YearMonth, Settings Settings, StartPositions? Positions = null,
    IReadOnlyList<ConfirmedRoster>? History = null, int? Seed = null, SearchBudget? Budget = null, bool UsePatternInitial = true)
{
    public IReadOnlyList<QueueStartPreference> QueueStarts { get; init; } = [];
    public IReadOnlyList<RosterCell> DateLocks { get; init; } = [];
}
public sealed record GenerateResult(GenerationStatus Status, DraftRoster? Draft, EvaluationResult? Evaluation,
    IReadOnlyList<DutySetter.Domain.Validation.ValidationIssue> Issues, RecoveryResult? Recovery,
    InfeasibilityReport? Report, SolveTrace? Trace);
