namespace DutySetter.Domain.Model;

public record ConfirmedRoster(
  string YearMonth, IReadOnlyList<RosterCell> Cells, RosterSnapshot Snapshot,
  StartPositions EndPositions, IReadOnlyList<FairnessGroupLedger> Baselines, 
  IReadOnlyList<TurnEvent> TurnEvents, IReadOnlyList<Violation> RetainedViolations,
  OutputOptions Output);
