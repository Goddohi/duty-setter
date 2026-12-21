using DutySetter.Engine.Sequential;

namespace DutySetter.Engine;

/// <summary>Re-evaluates existing cells without regenerating or moving any assignment.</summary>
public static class RosterReview
{
    public static DraftRoster ChangeDateLock(DraftRoster draft,IReadOnlyList<RosterCell> seat,bool locked, IReadOnlyList<ConfirmedRoster> history)
    {
        var cells=draft.Cells.Select(cell=>seat.Contains(cell)?cell with {IsDateLocked=locked}:cell).ToArray();
        return RecalculateTurns(draft with {Cells=cells},history);
    }

    public static DraftRoster RecalculateTurns(DraftRoster draft,IReadOnlyList<ConfirmedRoster> history,CancellationToken ct=default)
    {
        var settings=draft.Snapshot.Settings;
        var opening=draft.Snapshot.OpeningPositions;
        var input=new GenerateInput(draft.YearMonth,settings,opening,history,draft.Snapshot.Seed);
        var ctx=EngineContext.Create(input,settings,opening,draft.Snapshot.OpeningBaselines);
        var replay=QueueExpander.Recalculate(draft.Cells,ctx,draft.EndPositions,ct);
        return draft with {Cells=replay.Cells,TurnEvents=replay.Events,EndPositions=replay.EndPositions};
    }

    public static (DraftRoster Draft, EvaluationResult Evaluation) Evaluate(DraftRoster draft,
        IReadOnlyList<ConfirmedRoster> history, Settings? settings = null, bool rebase = false)
    {
        var s = settings ?? draft.Snapshot.Settings;
        var prior = history.Where(h => string.CompareOrdinal(h.YearMonth, draft.YearMonth) < 0)
            .OrderBy(h => h.YearMonth, StringComparer.Ordinal).ToArray();
        var input = new GenerateInput(draft.YearMonth, s, draft.Snapshot.OpeningPositions, prior, draft.Snapshot.Seed);
        var opening = rebase ? Carry.BalanceLedger.Opening(input, FairnessGroupBuilder.Build(s, draft.YearMonth)) : draft.Snapshot.OpeningBaselines;
        var ctx = EngineContext.Create(input, s, draft.Snapshot.OpeningPositions, opening);
        var view = new RosterView(draft.Cells);
        var evaluation = RosterEvaluator.Evaluate(view, ctx);
        var demand = s.Mode == ScheduleMode.Sequential
            ? new Demand(view.Shifts.Select((c, i) => new DemandSlot(c.Date, c.TrackId, c.ShiftTypeId!, i)).ToArray())
            : EngineContext.Demand(ctx);
        return (draft with { Snapshot = draft.Snapshot with { Settings = s, OpeningBaselines = opening, History = evaluation.History },
            Baselines = Carry.BalanceLedger.Close(ctx, view, demand) }, evaluation);
    }
}
