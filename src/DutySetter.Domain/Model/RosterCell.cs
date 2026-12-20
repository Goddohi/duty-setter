namespace DutySetter.Domain.Model;

public record RosterCell(DateOnly Date, string? WorkerId, string? ShiftTypeId,
                  string? TrackId, CellState State, CellOrigin Origin,
                  bool FulfillsDeferredTurn = false);
