namespace DutySetter.Domain.Model;

public record RosterSnapshot( 
  Settings Settings, StartPositions OpeningPositions,
  IReadOnlyList<FairnessGroupLedger> OpeningBaselines, int Seed, HistoryInfo History);
