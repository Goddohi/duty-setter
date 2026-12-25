using DutySetter.Engine.Carry;
using FsCheck.Xunit;

namespace DutySetter.Engine.Tests;

public class V2TurnStateProperties
{
    [Property(MaxTest=4)]
    public void ManualEditsAndRecoveryUseTheSameActualSeatMeaning(int seed)
    {
        foreach(bool shared in new[]{false,true})
        foreach(bool blank in new[]{false,true})
        foreach(bool openingDebt in new[]{false,true})
        foreach(var mode in Enum.GetValues<ScheduleMode>())
        {
            var s=SharedQueueBoundaryTests.Shared();
            var track=s.Tracks[0];
            s=s with
            {
                Mode=mode,DayClasses=s.DayClasses.Select(day=>day with {Working=false}).ToArray(),
                DateExceptions=[new(D(31),DateExceptionKind.Work,[track.Id],[])],
                Workers=s.Workers.Select(w=>w.Id==I(blank?"D":"A")?w with
                    {AvailableDays=[DayOfWeek.Tuesday,DayOfWeek.Wednesday,DayOfWeek.Friday]}:w).ToArray(),
                Rules=[..s.Rules.Where(r=>r.Kind!=RuleKind.WorkRelation),..(shared?new[]{Rule(RuleKind.WorkRelation,
                    new WorkRelationParams(RelationKind.Together,I("A"),I("B"),null,null){SharedSlot=true},Severity.Required)}:[])]
            };
            var debt=new DeferredTurn(I("A"),new(2026,11,30),0){Reason=DeferredReason.Weekday};
            var opening=SharedQueueBoundaryTests.Start() with {QueueDeferred=new Dictionary<string,IReadOnlyList<DeferredTurn>>
                {{track.Id,openingDebt?[debt]:[]}}};
            var original=Confirm(s,new RosterView([]));
            var snapshot=original.Snapshot with {OpeningPositions=opening,Seed=seed};
            RosterCell[] final=blank?[Cell(31,shift:"duty",track:"shared",state:CellState.Unfilled,origin:CellOrigin.Manual)]:
                (shared?new[]{"A","B"}:new[]{"A"}).Select(name=>Cell(31,name,"duty","shared",origin:CellOrigin.Manual)).ToArray();
            var draft=new DraftRoster("2026-12",final,snapshot,EmptyPositions,[],[],original.Output);
            var reviewed=RosterReview.RecalculateTurns(draft,[]);
            var expectedNext=I(blank||openingDebt?"A":shared?"C":"B");
            DeferredTurn[] expectedDebt=blank&&openingDebt?[debt]:[];
            Assert.Equal(expectedNext,reviewed.EndPositions.QueueNext[track.Id]);
            Assert.Equal(expectedDebt,reviewed.EndPositions.QueueDeferred[track.Id]);
            Assert.DoesNotContain(reviewed.TurnEvents,e=>e.Kind==TurnEventKind.Deferred);
            Assert.Equal(!blank&&openingDebt,reviewed.Cells.Any(c=>c.WorkerId==I("A")&&c.FulfillsDeferredTurn));
            var other=RosterReview.RecalculateTurns(reviewed with {Cells=reviewed.Cells.Reverse().ToArray()},[]);
            Assert.Equal(expectedNext,other.EndPositions.QueueNext[track.Id]);
            Assert.Equal(expectedDebt,other.EndPositions.QueueDeferred[track.Id]);
            var recovery=QueueStateRecovery.Recover("2027-01",s,[Confirm(draft)]).Suggested;
            Assert.Equal(expectedNext,recovery.QueueNext[track.Id]);
            Assert.Equal(expectedDebt,recovery.QueueDeferred[track.Id]);
        }
    }

    [Theory]
    [InlineData(ScheduleMode.Sequential)]
    [InlineData(ScheduleMode.Fairness)]
    public void AGeneratedBlankStillDefersWorkersWhoAllMissedTheTurn(ScheduleMode mode)
    {
        var s=SharedQueueBoundaryTests.Shared();
        var track=s.Tracks[0];
        s=s with
        {
            Mode=mode,Fairness=s.Fairness with {Total=new(true,1)},
            DayClasses=s.DayClasses.Select(day=>day with {Working=false}).ToArray(),
            DateExceptions=[new(D(31),DateExceptionKind.Work,[track.Id],[])],
            Workers=s.Workers.Select(w=>w with {AvailableDays=[DayOfWeek.Tuesday]}).ToArray(),
            Rules=[..s.Rules.Where(r=>r.Kind!=RuleKind.WorkRelation),Rule(RuleKind.Fairness)]
        };
        var draft=Assert.IsType<DraftRoster>(Generator.Generate(new("2026-12",s,SharedQueueBoundaryTests.Start(),Seed:42)).Draft);
        var cell=Assert.Single(draft.Cells);
        Assert.Equal((CellState.Unfilled,CellOrigin.Generated),(cell.State,cell.Origin));
        Assert.Equal(I("A"),draft.EndPositions.QueueNext[track.Id]);
        Assert.Equal(new[]{"A","B","C","D"}.Select((name,index)=>new DeferredTurn(I(name),D(31),index){Reason=DeferredReason.Weekday}),
            draft.EndPositions.QueueDeferred[track.Id]);
    }

    [Property(MaxTest=4)]
    public void ActualSeatsDetermineCarryAndPayTheOldestTurnAtTheFirstOpenSeat(int seed)
    {
        foreach(bool shared in new[]{false,true})
        foreach(bool oldDebt in new[]{false,true})
        foreach(bool leave in new[]{false,true})
        foreach(bool waitAWeek in new[]{false,true})
        foreach(bool lockReturnDay in new[]{false,true})
        {
            var s=SharedQueueBoundaryTests.Shared();
            var track=s.Tracks[0];
            int returns=waitAWeek?10:3;
            int payment=returns+(lockReturnDay?1:0);
            var firstSkip=oldDebt?new DateOnly(2026,11,30):D(1);
            var reason=leave?DeferredReason.Leave:DeferredReason.Weekday;
            s=s with
            {
                Fairness=s.Fairness with {Total=new(true,1)},
                DayClasses=s.DayClasses.Select(c=>c with {Working=false}).ToArray(),
                DateExceptions=new[]{1,2,returns,payment}.Distinct().Select(d=>new DateException(D(d),DateExceptionKind.Work,[track.Id],[])).ToArray(),
                Workers=s.Workers.Select(w=>w.Id!=I("A")?w:leave?w with {UnavailableDates=[D(1),D(2)]}:
                    waitAWeek?w with {BiweeklyStart=D(7)}:w with {AvailableDays=[DayOfWeek.Thursday,DayOfWeek.Friday]}).ToArray(),
                Rules=[..s.Rules.Where(r=>shared||r.Kind!=RuleKind.WorkRelation),Rule(RuleKind.Fairness),
                    Rule(RuleKind.FixedWeekday,new FixedWeekdayParams(I("D"),[DayOfWeek.Wednesday],track.Id),Severity.Required)]
            };
            var p=SharedQueueBoundaryTests.Start(oldDebt?"B":"A") with
            {
                QueueDeferred=new Dictionary<string,IReadOnlyList<DeferredTurn>>
                    {{track.Id,oldDebt?[new(I("A"),firstSkip,0){Reason=reason}]:[]}}
            };
            RosterCell[] held=lockReturnDay?[new(D(returns),I("B"),track.QueueShiftTypeId,track.Id,CellState.Shift,CellOrigin.Manual)
                {IsDateLocked=true}]:[];
            var input=new GenerateInput("2026-12",s,p,Seed:seed){DateLocks=held};
            var strict=Assert.IsType<DraftRoster>(Generator.Generate(input).Draft);
            var fulfilled=Assert.Single(strict.TurnEvents,e=>e.Kind==TurnEventKind.Fulfilled);
            Assert.Equal((I("A"),D(payment),reason),(fulfilled.WorkerId,fulfilled.Date,fulfilled.DeferredReason));
            string next=shared?"D":"C";
            CheckCarry(strict,next);

            var fair=Assert.IsType<DraftRoster>(Generator.Generate(input with
                {Settings=s with {Mode=ScheduleMode.Fairness},QueueStarts=[new(track.Id,D(1),I("B"))]}).Draft);
            Assert.Equal(D(payment),Assert.Single(fair.Cells,c=>c.WorkerId==I("A")&&c.FulfillsDeferredTurn).Date);
            Assert.DoesNotContain(fair.EndPositions.QueueDeferred[track.Id],turn=>turn.WorkerId==I("A"));
            var afterModeChange=RosterReview.RecalculateTurns(fair with
                {Snapshot=fair.Snapshot with {Settings=fair.Snapshot.Settings with {Mode=ScheduleMode.Sequential}}},[]);
            Assert.Equal(fair.EndPositions.QueueNext[track.Id],afterModeChange.EndPositions.QueueNext[track.Id]);
            Assert.Equal(fair.EndPositions.QueueDeferred[track.Id],afterModeChange.EndPositions.QueueDeferred[track.Id]);
            Assert.Equal(fair.TurnEvents,afterModeChange.TurnEvents);

            foreach(var mode in Enum.GetValues<ScheduleMode>())
            {
                // Use the same final seats with missing cached marks and stale carry.
                var snapshot=strict.Snapshot with {Settings=strict.Snapshot.Settings with {Mode=mode}};
                var unsynced=strict with
                {
                    Snapshot=snapshot,Cells=strict.Cells.Select(c=>c with {FulfillsDeferredTurn=false}).ToArray(),
                    EndPositions=EmptyPositions,TurnEvents=[]
                };
                var reviewed=RosterReview.RecalculateTurns(unsynced,[]);
                CheckCarry(reviewed,next);
                var proposal=QueueStateRecovery.Recover("2027-01",snapshot.Settings,[Confirm(unsynced)]).Suggested;
                Assert.Equal(I(next),proposal.QueueNext[track.Id]);
                Assert.Empty(proposal.QueueDeferred[track.Id]);
            }

            void CheckCarry(DraftRoster draft,string expected)
            {
                Assert.Equal(I(expected),draft.EndPositions.QueueNext[track.Id]);
                Assert.Empty(draft.EndPositions.QueueDeferred[track.Id]);
                Assert.Equal(D(payment),Assert.Single(draft.Cells,c=>c.WorkerId==I("A")&&c.FulfillsDeferredTurn).Date);
                if(!oldDebt)Assert.Contains(draft.TurnEvents,e=>e.Kind==TurnEventKind.Deferred&&e.WorkerId==I("A")&&e.Date==firstSkip);
            }
        }
    }
}
