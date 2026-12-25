namespace DutySetter.Domain.Model;

public record DraftRoster( 
  string YearMonth, IReadOnlyList<RosterCell> Cells, RosterSnapshot Snapshot,
  StartPositions EndPositions, IReadOnlyList<FairnessGroupLedger> Baselines,
  IReadOnlyList<TurnEvent> TurnEvents, OutputOptions Output);
