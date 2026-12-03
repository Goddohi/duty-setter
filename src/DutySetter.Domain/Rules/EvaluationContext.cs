namespace DutySetter.Domain.Rules;

public record EvaluationContext(string YearMonth, Settings Settings,
  IReadOnlySet<DateOnly> Holidays, IReadOnlyList<ResolvedDay> Days, 
  StartPositions? StartPositions,
  IReadOnlyList<ConfirmedRoster> History, 
  IReadOnlyList<FairnessGroupLedger> Ledger, IReadOnlyList<FairnessGroup> FairnessGroups);
