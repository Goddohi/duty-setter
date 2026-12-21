using DutySetter.Engine.Ports;

namespace DutySetter.Engine.Tests;

public class V2RecheckTests
{
    [Fact]
    public void TwoFixedPeopleFillTwoSeatsWithoutMovingTheQueue()
    {
        var s=Own();
        var track=s.Tracks[0] with {PeoplePerDay=2,QueueWorkerIds=[I("A"),I("B"),I("C")]};
        s=s with {Tracks=[track],Workers=s.Workers.Take(3).ToArray(),
            DayClasses=Enum.GetValues<DayClass>().Select(c=>new DayClassConfig(c,false)).ToArray(),
            DateExceptions=[new(D(2),DateExceptionKind.Work,[track.Id],[])],
            Rules=[new("가상-A",RuleKind.FixedWeekday,true,Severity.Required,new FixedWeekdayParams(I("A"),[DayOfWeek.Wednesday],track.Id)),
                new("가상-B",RuleKind.FixedWeekday,true,Severity.Required,new FixedWeekdayParams(I("B"),[DayOfWeek.Wednesday],track.Id))]};
        var positions=EmptyPositions with {QueueNext=new Dictionary<string,string>{{track.Id,I("C")}}};
        var result=Generator.Generate(new("2026-12",s,positions,Seed:42));
        var draft=Assert.IsType<DraftRoster>(result.Draft);
        Assert.Equal(new[]{I("A"),I("B")}.Order(),draft.Cells.Select(c=>c.WorkerId).Order());
        Assert.All(draft.Cells,c=>Assert.True(c.IsFixedWeekday));
        Assert.Equal(I("C"),draft.EndPositions.QueueNext[track.Id]);
        var over=s with {Rules=s.Rules.Append(new RuleConfig("가상-C",RuleKind.FixedWeekday,true,Severity.Required,
            new FixedWeekdayParams(I("C"),[DayOfWeek.Wednesday],track.Id))).ToArray()};
        Assert.Equal(GenerationStatus.CONFIG_INVALID,Generator.Generate(new("2026-12",over,positions,Seed:42)).Status);
        var paired=s with {Tracks=[track with {PeoplePerDay=1}],Rules=s.Rules.Append(new RuleConfig("가상-짝",RuleKind.WorkRelation,true,
            Severity.Required,new WorkRelationParams(RelationKind.Together,I("A"),I("B"),null,null){SharedSlot=true})).ToArray()};
        var joint=Assert.IsType<DraftRoster>(Generator.Generate(new("2026-12",paired,positions,Seed:42)).Draft);
        Assert.Equal(new[]{I("A"),I("B")}.Order(),joint.Cells.Select(c=>c.WorkerId).Order());
        Assert.All(joint.Cells,c=>Assert.True(c.IsFixedWeekday));
    }

    [Fact]
    public void AutomaticAssignmentChangesEarlierNightToProtectLockedDay()
    {
        var (settings,opening,day,night)=TwoShifts(ScheduleMode.Fairness,2,I("B"));
        var input=new GenerateInput("2026-12",settings,opening,Seed:42)
        {
            QueueStarts=[new(day.Id,D(1),I("B")),new(night.Id,D(1),I("A"))],
            DateLocks=[new(D(2),I("A"),day.QueueShiftTypeId,day.Id,CellState.Shift,CellOrigin.Manual){IsDateLocked=true}]
        };
        var result=Generator.Generate(input);
        var draft=Assert.IsType<DraftRoster>(result.Draft);
        Assert.NotEqual(GenerationStatus.INFEASIBLE,result.Status);
        Assert.DoesNotContain(result.Evaluation!.Violations,v=>v.Severity==Severity.Required);
        Assert.Equal(I("A"),Assert.Single(draft.Cells,c=>c.Date==D(2)&&c.TrackId==day.Id).WorkerId);
        Assert.Contains(Assert.Single(draft.Cells,c=>c.Date==D(1)&&c.TrackId==night.Id).WorkerId,new[]{I("C"),I("D")});
        Assert.All(draft.Cells,c=>Assert.Equal(CellState.Shift,c.State));
    }

    [Fact]
    public void ARemoteLockDoesNotChangeStrictRotationOnTheFirstDay()
    {
        var (settings,opening,day,night)=TwoShifts(ScheduleMode.Sequential,31,I("A"));
        var input=new GenerateInput("2026-12",settings,opening,Seed:42);
        var ordinary=Assert.IsType<DraftRoster>(Generator.Generate(input).Draft);
        Assert.Equal(CellState.Unfilled,Assert.Single(ordinary.Cells,c=>c.Date==D(1)&&c.TrackId==night.Id).State);
        var held=Assert.IsType<DraftRoster>(Generator.Generate(input with
        {
            DateLocks=[new(D(31),I("C"),day.QueueShiftTypeId,day.Id,CellState.Shift,CellOrigin.Manual){IsDateLocked=true}]
        }).Draft);
        Assert.Equal(I("A"),Assert.Single(held.Cells,c=>c.Date==D(1)&&c.TrackId==day.Id).WorkerId);
        Assert.Equal(CellState.Unfilled,Assert.Single(held.Cells,c=>c.Date==D(1)&&c.TrackId==night.Id).State);
        Assert.Equal(I("C"),Assert.Single(held.Cells,c=>c.Date==D(31)&&c.TrackId==day.Id).WorkerId);
    }

    [Theory]
    [InlineData(ScheduleMode.Sequential)]
    [InlineData(ScheduleMode.Fairness)]
    public void FixedNightHandsOffToTheQueueWhenItWouldBreakRestForTheLockedDay(ScheduleMode mode)
    {
        var (settings,opening,day,night)=TwoShifts(mode,2,I("B"));
        settings=settings with {Rules=[..settings.Rules,
            Rule(RuleKind.FixedWeekday,new FixedWeekdayParams(I("A"),[DayOfWeek.Tuesday],night.Id),Severity.Required)]};
        var input=new GenerateInput("2026-12",settings,opening,Seed:42)
        {
            QueueStarts=[new(day.Id,D(1),I("B")),new(night.Id,D(1),I("A"))],
            DateLocks=[new(D(2),I("A"),day.QueueShiftTypeId,day.Id,CellState.Shift,CellOrigin.Manual){IsDateLocked=true}]
        };
        var result=Generator.Generate(input);
        var draft=Assert.IsType<DraftRoster>(result.Draft);
        var held=Assert.Single(draft.Cells,c=>c.Date==D(2)&&c.TrackId==day.Id);
        Assert.Equal(I("A"),held.WorkerId);
        Assert.True(held.IsDateLocked);
        var replacement=Assert.Single(draft.Cells,c=>c.Date==D(1)&&c.TrackId==night.Id);
        Assert.Contains(replacement.WorkerId,new[]{I("C"),I("D")});
        Assert.False(replacement.IsFixedWeekday);
        Assert.Equal(I("A"),replacement.FixedReplacementFor);
        Assert.DoesNotContain(result.Evaluation!.Violations,v=>v.Severity==Severity.Required);
        Assert.All(draft.Cells,c=>Assert.Equal(CellState.Shift,c.State));
    }

    private static (Settings,StartPositions,PatternTrack,PatternTrack) TwoShifts(ScheduleMode mode,int end,string initialDay)
    {
        var day=Own().Tracks[0] with {QueueShiftTypeId=I("open"),QueueWorkerIds=[I("A"),I("B"),I("C"),I("D")]};
        var night=day with {Id=I("night-track"),Name="가상 야간 순번",QueueShiftTypeId=I("night")};
        var target=Basic(4);
        var s=target with
        {
            Mode=mode,Tracks=[day,night],AllowMultipleShiftsPerDay=false,
            ShiftTypes=[Shift("open",8,"06:00","14:00"),Shift("night",8,"22:00","06:00")],
            Fairness=target.Fairness with {Total=new(true,1)},
            DayClasses=Enum.GetValues<DayClass>().Select(c=>new DayClassConfig(c,false)).ToArray(),
            DateExceptions=[new(D(1),DateExceptionKind.Work,[day.Id,night.Id],[]),new(D(end),DateExceptionKind.Work,[day.Id,night.Id],[])],
            Rules=[Rule(RuleKind.Fairness),Rule(RuleKind.DailyStaffing,new DailyStaffingParams([]),Severity.Required),
                Rule(RuleKind.ShiftSpecific,new RestAfterShiftParams(I("night"),1),Severity.Required)]
        };
        return (s,EmptyPositions with {QueueNext=new Dictionary<string,string>{{day.Id,initialDay},{night.Id,I("A")}}},day,night);
    }
}
