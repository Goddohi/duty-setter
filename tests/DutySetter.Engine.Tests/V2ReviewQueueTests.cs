using DutySetter.Engine.Carry;

namespace DutySetter.Engine.Tests;

public class V2ReviewQueueTests
{
    [Theory]
    [InlineData(ScheduleMode.Sequential)]
    [InlineData(ScheduleMode.Fairness)]
    public void RequiredRestDoesNotFulfillDeferredWeekday(ScheduleMode mode)
    {
        var queue = Own().Tracks[0] with { QueueShiftTypeId=I("morning"), QueueWorkerIds=[I("A"),I("B"),I("C"),I("D")] };
        var night = queue with { Id=I("night-track"), Name="가상 야간 순번", QueueShiftTypeId=I("night") };
        var settings = Basic(4) with
        {
            Mode=mode, Tracks=[queue,night], ShiftTypes=[Shift("morning"),Shift("night",8,"22:00","06:00")],
            Workers=Basic(4).Workers.Select((w,i)=>i==0?w with {AvailableDays=[DayOfWeek.Tuesday,DayOfWeek.Wednesday]}:w).ToArray(),
            DayClasses=Enum.GetValues<DayClass>().Select(c=>new DayClassConfig(c,false)).ToArray(),
            Fairness=Basic(4).Fairness with {Total=new(true,0)},
            Rules=[Rule(RuleKind.Fairness,severity:Severity.Required),Rule(RuleKind.ShiftSpecific,new RestAfterShiftParams(I("night"),1),Severity.Required),
                new("가상-화요일-고정",RuleKind.FixedWeekday,true,Severity.Required,new FixedWeekdayParams(I("A"),[DayOfWeek.Tuesday],night.Id))],
            DateExceptions=[new(D(1),DateExceptionKind.Work,[queue.Id,night.Id],[]),new(D(2),DateExceptionKind.Work,[queue.Id,night.Id],[])]
        };
        var opening=EmptyPositions with
        {
            QueueNext=new Dictionary<string,string>{{queue.Id,I("B")},{night.Id,I("D")}},
            QueueDeferred=new Dictionary<string,IReadOnlyList<DeferredTurn>>
            { [queue.Id]=[new(I("A"),new(2026,11,30),0){Reason=DeferredReason.Weekday}] }
        };
        var input=new DutySetter.Engine.Ports.GenerateInput("2026-12",settings,opening,Seed:42)
        {QueueStarts=[new(queue.Id,D(1),I("B")),new(night.Id,D(2),I("D"))]};
        var result=Generator.Generate(input);
        var draft=Assert.IsType<DraftRoster>(result.Draft);
        Assert.Equal(I("B"),Assert.Single(draft.Cells,c=>c.Date==D(1)&&c.TrackId==queue.Id).WorkerId);
        Assert.Equal(I("A"),Assert.Single(draft.Cells,c=>c.Date==D(1)&&c.TrackId==night.Id).WorkerId);
        Assert.Equal(I("C"),Assert.Single(draft.Cells,c=>c.Date==D(2)&&c.TrackId==queue.Id).WorkerId);
        Assert.Equal(I("D"),Assert.Single(draft.Cells,c=>c.Date==D(2)&&c.TrackId==night.Id).WorkerId);
        Assert.DoesNotContain(result.Evaluation!.Violations,v=>v.Severity==Severity.Required);
        Assert.DoesNotContain(draft.TurnEvents,e=>e.Kind==TurnEventKind.Fulfilled&&e.WorkerId==I("A")&&e.TrackId==queue.Id);
        Assert.Equal(new DateOnly(2026,11,30),Assert.Single(draft.EndPositions.QueueDeferred[queue.Id]).FirstSkippedDate);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RecoveryAfterManualChangeUsesLastOrdinaryTurn(bool shared)
    {
        var queue=Own().Tracks[0] with {QueueWorkerIds=shared?[I("A"),I("B"),I("C"),I("D")]:[I("A"),I("B"),I("C")]};
        var settings=Own() with
        {
            Workers=Own().Workers.Take(shared?4:3).Select((w,i)=>i==0?w with {AvailableDays=[DayOfWeek.Thursday]}:w).ToArray(),
            Tracks=[queue], DayClasses=Enum.GetValues<DayClass>().Select(c=>new DayClassConfig(c,false)).ToArray(),
            DateExceptions=[new(D(1),DateExceptionKind.Work,[queue.Id],[]),new(D(30),DateExceptionKind.Work,[queue.Id],[]),new(D(31),DateExceptionKind.Work,[queue.Id],[])]
        };
        if(shared)settings=settings with {Rules=settings.Rules.Append(new RuleConfig("가상-공동",RuleKind.WorkRelation,true,Severity.Required,
            new WorkRelationParams(RelationKind.Together,I("A"),I("D"),null,null){SharedSlot=true})).ToArray()};
        var opening=EmptyPositions with {QueueNext=new Dictionary<string,string>{{queue.Id,I("A")}}};
        var draft=Assert.IsType<DraftRoster>(Generator.Generate(new("2026-12",settings,opening,Seed:42)).Draft);
        Assert.True(Assert.Single(draft.Cells,c=>c.Date==D(31)&&c.WorkerId==I("A")).FulfillsDeferredTurn);
        var cells=draft.Cells.Select(c=>c.Date==D(1)?c with {WorkerId=I("C"),Origin=CellOrigin.Manual}:c).ToArray();
        var confirmed=new ConfirmedRoster(draft.YearMonth,cells,draft.Snapshot,draft.EndPositions,draft.Baselines,draft.TurnEvents,[],draft.Output);
        var january=QueueStateRecovery.Recover("2027-01",settings,[confirmed]);
        Assert.True(january.NeedsConfirmation);
        Assert.Equal(I("A"),january.Suggested.QueueNext[queue.Id]);
    }

    [Fact]
    public void RemovedWeekdayTurnKeepsItsReason()
    {
        var settings=Own() with {Workers=Own().Workers.Select((w,i)=>i==0?w with
            {EmploymentEnd=D(1),AvailableDays=[DayOfWeek.Thursday]}:w).ToArray()};
        var opening=EmptyPositions with {QueueNext=new Dictionary<string,string>{{I("week"),I("A")},{I("sat"),I("B")}}};
        var draft=Assert.IsType<DraftRoster>(Generator.Generate(new("2026-12",settings,opening,Seed:42)).Draft);
        var removed=Assert.Single(draft.TurnEvents,e=>e.WorkerId==I("A")&&e.Kind==TurnEventKind.Removed);
        Assert.Equal(D(2),removed.Date);
        Assert.Equal(DeferredReason.Weekday,removed.DeferredReason);
    }
}
