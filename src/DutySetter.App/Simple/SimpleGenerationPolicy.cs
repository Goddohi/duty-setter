using DutySetter.Domain.Model;
using DutySetter.Domain.Rules;
using DutySetter.Domain.Calendar;
using DutySetter.Domain.Metrics;
using DutySetter.Engine;
using DutySetter.Engine.Ports;
namespace DutySetter.App.Simple;

/// <summary>Application generation policy. Intermediate results stay in memory.</summary>
public static class SimpleGenerationPolicy
{
    public static GenerateResult Generate(GenerateInput input,IFairnessSolver? solver,CancellationToken ct)
    {
        input=input with {Settings=SimpleSettingsMapper.ForSimpleMode(input.Settings)};
        if(SharedSeats.Enabled(input.Settings))return Generator.Generate(input,solver,ct);
        if(!input.Settings.ShiftTypes.Any(t=>SimpleSettingsMapper.IsSimple(t.Id)))return GenerateAutomatically(input,solver,ct);
        var strict=Generator.Generate(input with {Settings=input.Settings with {Mode=ScheduleMode.Sequential,AdjustmentEnabled=false}},solver,ct);
        if(strict.Draft is null||strict.Status==GenerationStatus.CANCELLED)return strict;
        bool auto=input.Settings.Mode==ScheduleMode.Fairness;
        if(auto&&(strict.Draft.Cells.Any(c=>c.State==CellState.Unfilled)||strict.Evaluation!.Violations.Any(v=>v.Severity==Severity.Required||v.Kind is RuleKind.Fairness or RuleKind.DayBalance)))
            return GenerateAutomatically(input,solver,ct);
        var draft=strict.Draft with {Snapshot=strict.Draft.Snapshot with {Settings=input.Settings}};
        if(!auto)
        {
            var s=input.Settings;var ctx=new EvaluationContext(input.YearMonth,s,DayResolver.HolidayDates(s),DayResolver.ResolveMonth(input.YearMonth,s),draft.Snapshot.OpeningPositions,input.History??[],draft.Snapshot.OpeningBaselines,FairnessGroupBuilder.Build(s,input.YearMonth));
            var required=s.Rules.Where(r=>r.Enabled&&r.Severity==Severity.Required).Select(RosterEvaluator.CreateRule).ToArray();
            var kept=new List<RosterCell>();
            foreach(var day in draft.Cells.GroupBy(c=>c.Date).OrderBy(g=>g.Key))
            {
                foreach(var cell in day.OrderByDescending(c=>c.IsDateLocked))
                {
                    ct.ThrowIfCancellationRequested();
                    if(cell.State!=CellState.Shift||cell.IsDateLocked){kept.Add(cell);continue;}
                    var candidate=new Candidate(cell.Date,cell.WorkerId!,cell.ShiftTypeId!,cell.TrackId);var prefix=new PartialRoster(kept);
                    bool allowed=new StructuralChecks().CanAssign(prefix,candidate,ctx).Allowed&&required.All(r=>r.CanAssign(prefix,candidate,ctx).Allowed);
                    kept.Add(allowed?cell:cell with {WorkerId=null,State=CellState.Unfilled,FulfillsDeferredTurn=false,IsFixedWeekday=false,FixedReplacementFor=null});
                }
                // Together relations are day-wide: removing an unpaired assignment may reveal another pair.
                while(true)
                {
                    ct.ThrowIfCancellationRequested();
                    var invalid=required.Where(r=>r.Kind==RuleKind.WorkRelation).SelectMany(r=>r.Evaluate(new RosterView(kept),ctx)).Where(v=>v.Dates.Contains(day.Key)).SelectMany(v=>v.Cells).ToArray();
                    var remove=kept.Where(c=>c.Date==day.Key&&c.State==CellState.Shift&&!c.IsDateLocked&&invalid.Any(x=>x.WorkerId==c.WorkerId&&x.ShiftTypeId==c.ShiftTypeId)).ToArray();if(remove.Length==0)break;
                    foreach(var cell in remove){int index=kept.IndexOf(cell);kept[index]=cell with {WorkerId=null,State=CellState.Unfilled,FulfillsDeferredTurn=false,IsFixedWeekday=false,FixedReplacementFor=null};}
                }
            }
            draft=RosterReview.RecalculateTurns(draft with {Cells=kept},input.History??[],ct);
        }
        var review=RosterReview.Evaluate(draft,input.History??[]);ct.ThrowIfCancellationRequested();
        var evaluation=review.Evaluation with {Notes=review.Evaluation.Notes.Concat(strict.Evaluation?.Notes??[]).Distinct().ToArray()};
        var status=review.Draft.Cells.Any(c=>c.State==CellState.Unfilled)||evaluation.Violations.Any(v=>v.Severity==Severity.Required)?GenerationStatus.INFEASIBLE:evaluation.Violations.Count>0?GenerationStatus.OK_WITH_WARNINGS:GenerationStatus.OK;
        return strict with {Draft=review.Draft,Evaluation=evaluation,Status=status,Report=null};
    }

    private static GenerateResult GenerateAutomatically(GenerateInput input,IFairnessSolver? solver,CancellationToken ct)
    {
        if(input.Settings.Mode!=ScheduleMode.Fairness||input.Positions is null||
            input.Settings.Tracks.Count==0||input.Settings.Tracks.Any(track=>track.Form!=TrackForm.Queue))
            return Generator.Generate(input,solver,ct);

        var basis=new MonthlyQueueBasis(input.Settings,input.YearMonth,input.DateLocks);
        var starts=input.Settings.Tracks.Select(track=>basis.Resolve(track,input.Positions))
            .Where(turn=>turn.Next is not null&&turn.FirstAssignment is not null)
            .Select(turn=>new QueueStartPreference(turn.Track.Id,turn.FirstAssignment!.Value,turn.Next!)).ToArray();
        return Generator.Generate(input with {QueueStarts=starts},solver,ct);
    }
}
