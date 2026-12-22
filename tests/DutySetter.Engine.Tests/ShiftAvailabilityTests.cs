using DutySetter.Engine.Carry;
using FsCheck.Xunit;

namespace DutySetter.Engine.Tests;

public class ShiftAvailabilityTests
{
    [Theory]
    [InlineData(ScheduleMode.Sequential,false)]
    [InlineData(ScheduleMode.Sequential,true)]
    [InlineData(ScheduleMode.Fairness,false)]
    [InlineData(ScheduleMode.Fairness,true)]
    public void ReservedMorningConsumesCapacityInTheAfternoonFairnessGroup(ScheduleMode mode,bool locked)
    {
        var (s,p,am,pm)=Setup(mode);
        var ids=new[]{I("A"),I("B"),I("C")};
        am=am with {QueueWorkerIds=ids};pm=pm with {QueueWorkerIds=ids};
        s=s with {Tracks=[am,pm],DateExceptions=[Work(D(7),pm),..Enumerable.Range(8,4).Select(d=>Work(D(d),am,pm))],
            Workers=s.Workers.Where(w=>ids.Contains(w.Id)).Select(w=>w with
            {
                AvailableDays=null,AvailableShiftTypeIds=w.Id==I("A")?[am.QueueShiftTypeId!,pm.QueueShiftTypeId!]:
                    w.Id==I("B")?[pm.QueueShiftTypeId!]:[am.QueueShiftTypeId!]
            }).ToArray(),
            Fairness=s.Fairness with {Total=new(true,1),PerShiftType=new(true,1)}};
        if(!locked)s=s with {Rules=[..s.Rules,Rule(RuleKind.FixedWeekday,
            new FixedWeekdayParams(I("A"),[DayOfWeek.Tuesday,DayOfWeek.Wednesday,DayOfWeek.Thursday,DayOfWeek.Friday],am.Id),Severity.Required)]};
        var locks=locked?Enumerable.Range(8,4).Select(d=>new RosterCell(D(d),I("A"),am.QueueShiftTypeId,am.Id,
            CellState.Shift,CellOrigin.Manual){IsDateLocked=true}).ToArray():[];
        p=p with {QueueNext=new Dictionary<string,string>{{am.Id,I("C")},{pm.Id,I("A")}}};
        bool Afternoon(Violation v)=>v.Kind==RuleKind.Fairness&&v.WorkerIds.Contains(I("B"));
        var cells=Enumerable.Range(7,5).Select(d=>new RosterCell(D(d),I(d==7?"A":"B"),pm.QueueShiftTypeId,pm.Id,
                CellState.Shift,CellOrigin.Generated))
            .Concat(locked?locks:Enumerable.Range(8,4).Select(d=>new RosterCell(D(d),I("A"),am.QueueShiftTypeId,am.Id,
                CellState.Shift,CellOrigin.Generated){IsFixedWeekday=true})).ToArray();
        Assert.DoesNotContain(RosterEvaluator.Evaluate(new RosterView(cells),Context(s,positions:p)).Violations,Afternoon);
        if(locked||mode==ScheduleMode.Fairness)
        {
            var result=Generator.Generate(new GenerateInput("2026-12",s,p,Seed:42){DateLocks=locks});
            var actual=Assert.IsType<DraftRoster>(result.Draft).Cells;
            Assert.Equal(new[]{I("A"),I("B"),I("B"),I("B"),I("B")},actual.Where(cell=>cell.TrackId==pm.Id)
                .OrderBy(cell=>cell.Date).Select(cell=>cell.WorkerId));
            Assert.All(actual.Where(cell=>cell.TrackId==am.Id),cell=>Assert.Equal((I("A"),true),(cell.WorkerId,cell.CountsAsFixed)));
            Assert.DoesNotContain(result.Evaluation!.Violations,Afternoon);
        }
        var open=s with {Rules=s.Rules.Where(r=>r.Kind!=RuleKind.FixedWeekday).ToArray()};
        var moved=cells.Select(cell=>cell.TrackId==am.Id?cell with
            {WorkerId=I("C"),IsDateLocked=false,IsFixedWeekday=false}:cell);
        Assert.Contains(RosterEvaluator.Evaluate(new RosterView(moved),Context(open,positions:p)).Violations,Afternoon);
    }

    [Property(MaxTest=12)]
    public void TheConsolidatedTurnRetainsAfternoonPriorityWithTwoOrThreeShifts(int seed,bool threeShifts)
    {
        foreach(var mode in Enum.GetValues<ScheduleMode>())
        {
            var (s,p,am,pm)=Setup(mode);
            var night=am with {Id=I("night-track"),Name="가상 야간",QueueShiftTypeId=I("night")};
            var next=new DateOnly(2027,1,4);
            var tracks=threeShifts?new[]{am,pm,night}:new[]{am,pm};
            s=s with {Tracks=tracks,ShiftTypes=threeShifts?[..s.ShiftTypes,Shift("night",8,"22:00","06:00")]:s.ShiftTypes,
                DateExceptions=[Work(D(31),tracks),Work(next,tracks)],
                Workers=s.Workers.Select(w=>w.Id==I("A")?w with {AvailableDays=[DayOfWeek.Monday],
                    AvailableShiftTypeIds=threeShifts?[am.QueueShiftTypeId!,pm.QueueShiftTypeId!]:[pm.QueueShiftTypeId!]}:
                    w.Id==I("B")?w with {AvailableShiftTypeIds=[am.QueueShiftTypeId!]}:w).ToArray(),
                Rules=[..s.Rules,Rule(RuleKind.FixedWeekday,new FixedWeekdayParams(I("B"),[DayOfWeek.Monday],am.Id),Severity.Required)]};
            p=p with {QueueNext=tracks.ToDictionary(track=>track.Id,track=>track.Id==night.Id?I("D"):I("A"))};
            var december=Assert.IsType<DraftRoster>(Generator.Generate(new GenerateInput("2026-12",s,p,Seed:seed)
            {
                QueueStarts=tracks.Select((track,index)=>new QueueStartPreference(track.Id,D(31),I("BCD"[index].ToString()))).ToArray()
            }).Draft);
            var first=Assert.Single(december.EndPositions.QueueDeferred[am.Id],turn=>turn.WorkerId==I("A"));
            Assert.Equal((I("A"),D(31),threeShifts?DeferredReason.Weekday:DeferredReason.Shift),
                (first.WorkerId,first.FirstSkippedDate,first.Reason));
            Assert.Equal(new[]{pm.Id},first.AdditionalTrackIds);
            Assert.Single(december.EndPositions.QueueDeferred.Values.SelectMany(turns=>turns),turn=>turn.WorkerId==I("A"));
            var confirmed=Confirm(december);
            var recovered=QueueStateRecovery.Recover("2027-01",s,[confirmed]).Suggested;
            var january=Assert.IsType<DraftRoster>(Generator.Generate(new GenerateInput("2027-01",s,recovered,[confirmed],seed)
            {
                QueueStarts=threeShifts?[new(night.Id,next,I("C"))]:[]
            }).Draft);
            var priority=Assert.Single(january.Cells,cell=>cell.FulfillsDeferredTurn);
            Assert.Equal((pm.Id,I("A"),next),(priority.TrackId,priority.WorkerId,priority.Date));
            var remaining=january.EndPositions.QueueDeferred.SelectMany(pair=>pair.Value.Select(turn=>(pair.Key,turn)))
                .Where(entry=>entry.turn.WorkerId==I("A"));
            if(threeShifts)
            {
                var newNightTurn=Assert.Single(remaining);
                Assert.Equal((night.Id,next,DeferredReason.Shift),(newNightTurn.Key,newNightTurn.turn.FirstSkippedDate,newNightTurn.turn.Reason));
            }
            else Assert.Empty(remaining);
        }
    }

    [Fact]
    public void BroadeningAllowedTypesDoesNotDuplicateAnAlreadyCoveredAfternoonTurn()
    {
        var (s,p,am,pm)=Setup(ScheduleMode.Sequential);
        var friday=new DateOnly(2027,1,1);
        var monday=friday.AddDays(3);
        s=s with {DateExceptions=[Work(friday,pm),Work(monday,pm)],
            Workers=s.Workers.Select(w=>w.Id==I("A")?w with
            {AvailableDays=[DayOfWeek.Monday],AvailableShiftTypeIds=null}:w).ToArray()};
        p=p with {QueueNext=new Dictionary<string,string>{{am.Id,I("A")},{pm.Id,I("A")}},
            QueueDeferred=new Dictionary<string,IReadOnlyList<DeferredTurn>>
            {
                [am.Id]=[new(I("A"),D(31),0){Reason=DeferredReason.Weekday,AdditionalTrackIds=[pm.Id]}]
            }};
        var draft=Assert.IsType<DraftRoster>(Generator.Generate(new("2027-01",s,p,Seed:42)).Draft);
        Assert.Equal(new[]{(friday,I("B"),false),(monday,I("A"),true)},
            draft.Cells.OrderBy(c=>c.Date).Select(c=>(c.Date,Assert.IsType<string>(c.WorkerId),c.FulfillsDeferredTurn)));
        Assert.Equal(I("C"),draft.EndPositions.QueueNext[pm.Id]);
        Assert.Empty(draft.EndPositions.QueueDeferred.SelectMany(pair=>pair.Value));
    }

    [Theory]
    [InlineData(ScheduleMode.Sequential)]
    [InlineData(ScheduleMode.Fairness)]
    public void ForcedImbalanceIsNotAFairnessViolationButAnAvoidableOneIs(ScheduleMode mode)
    {
        var (s,p,morning,afternoon)=Setup(mode);
        s=s with {DateExceptions=Enumerable.Range(7,5).Select(d=>Work(D(d),afternoon)).ToArray(),
            Workers=s.Workers.Where(w=>w.Id!=I("D")).Select(w=>w with
            {AvailableDays=w.Id==I("A")?[DayOfWeek.Monday]:null,
                AvailableShiftTypeIds=[w.Id==I("C")?morning.QueueShiftTypeId!:afternoon.QueueShiftTypeId!]}).ToArray(),
            Tracks=[morning with {QueueWorkerIds=[I("A"),I("B"),I("C")]},afternoon with {QueueWorkerIds=[I("A"),I("B"),I("C")]}],
            Fairness=s.Fairness with {Total=new(true,1),PerShiftType=new(true,1)}};
        p=p with {QueueNext=new Dictionary<string,string>{{morning.Id,I("A")},{afternoon.Id,I("A")}}};
        var result=Generator.Generate(new("2026-12",s,p,Seed:42));
        Assert.Equal(new[]{I("A"),I("B"),I("B"),I("B"),I("B")},
            Assert.IsType<DraftRoster>(result.Draft).Cells.OrderBy(c=>c.Date).Select(c=>c.WorkerId));
        Assert.DoesNotContain(result.Evaluation!.Violations,v=>v.Kind==RuleKind.Fairness);
        var relaxed=s with {Workers=s.Workers.Select(w=>w with {AvailableDays=null}).ToArray()};
        var context=Context(relaxed,positions:p);
        var allB=result.Draft!.Cells.Select(c=>c with {WorkerId=I("B")}).ToArray();
        Assert.Contains(RosterEvaluator.Evaluate(new RosterView(allB),context).Violations,v=>v.Kind==RuleKind.Fairness);
    }

    [Theory]
    [InlineData(ScheduleMode.Sequential,false)]
    [InlineData(ScheduleMode.Sequential,true)]
    [InlineData(ScheduleMode.Fairness,false)]
    [InlineData(ScheduleMode.Fairness,true)]
    public void AnAfternoonOnlyWorkerTakesTheFirstCompatibleTurnOnTheSameDay(ScheduleMode mode,bool reversed)
    {
        var (s,p,morning,afternoon)=Setup(mode);
        if(reversed)s=s with {Tracks=[afternoon,morning]};
        var input=new GenerateInput("2026-12",s,p,Seed:42)
        {
            QueueStarts=[new(morning.Id,D(7),I("B")),new(afternoon.Id,D(7),I("C"))]
        };
        var result=Generator.Generate(input);
        var draft=Assert.IsType<DraftRoster>(result.Draft);
        Assert.Equal(I("B"),Assert.Single(draft.Cells,c=>c.TrackId==morning.Id).WorkerId);
        var pm=Assert.Single(draft.Cells,c=>c.TrackId==afternoon.Id);
        Assert.Equal(I("A"),pm.WorkerId);Assert.True(pm.FulfillsDeferredTurn);
        Assert.Contains(draft.TurnEvents,e=>e.TrackId==morning.Id&&e.Date==D(7)&&e.WorkerId==I("A")&&
            e.Kind==TurnEventKind.Deferred&&e.DeferredReason==DeferredReason.Shift);
        Assert.Empty(draft.EndPositions.QueueDeferred[morning.Id]);
        Assert.DoesNotContain(result.Evaluation!.Violations,v=>v.Severity==Severity.Required);
    }

    [Fact]
    public void PersonalAndLegacyAllowedTypesIntersectForEveryMemberOfASharedSeat()
    {
        var (s,p,morning,afternoon)=Setup(ScheduleMode.Sequential);
        s=s with
        {
            Rules=[..s.Rules,
                Rule(RuleKind.ShiftSpecific,new AllowedWorkersParams(I("afternoon"),[I("A"),I("C"),I("D")]),Severity.Required),
                Rule(RuleKind.WorkRelation,new WorkRelationParams(RelationKind.Together,I("A"),I("B"),null,null)
                    {SharedSlot=true},Severity.Required)]
        };
        Assert.False(EngineContext.EligibleForShift(s,s.Workers[0],D(7),I("morning"),ignoreWeekday:true));
        Assert.False(EngineContext.EligibleForShift(s,s.Workers[1],D(7),I("afternoon")));
        p=p with {QueueNext=new Dictionary<string,string>{{morning.Id,I("A")},{afternoon.Id,I("D")}}};
        var draft=Assert.IsType<DraftRoster>(Generator.Generate(new("2026-12",s,p,Seed:42)).Draft);
        Assert.All(draft.Cells,c=>Assert.DoesNotContain(c.WorkerId,new[]{I("A"),I("B")}));
        Assert.Equal(I("C"),Assert.Single(draft.Cells,c=>c.TrackId==morning.Id).WorkerId);
        Assert.Equal(I("D"),Assert.Single(draft.Cells,c=>c.TrackId==afternoon.Id).WorkerId);
    }

    [Property(MaxTest=4)]
    public void AnIndependentQueueDoesNotLoseItsTurnWhenAnotherQueuePaysTheSameWorker(int seed)
    {
        var (s,p,am,pm)=Setup(ScheduleMode.Sequential);
        var next=new DateOnly(2027,1,1);
        am=am with {DayClasses=[DayClass.Weekday]};
        pm=pm with {DayClasses=[DayClass.Holiday]};
        s=s with {Tracks=[am,pm],DateExceptions=[Work(next,pm)],
            Workers=s.Workers.Select(worker=>worker.Id==I("A")?worker with {AvailableDays=[DayOfWeek.Friday]}:worker).ToArray()};
        var independent=new DeferredTurn(I("A"),D(29),0){Reason=DeferredReason.Shift};
        p=p with {QueueDeferred=new Dictionary<string,IReadOnlyList<DeferredTurn>>
        {
            [am.Id]=[independent],[pm.Id]=[new(I("A"),D(30),0){Reason=DeferredReason.Weekday}]
        }};
        var draft=Assert.IsType<DraftRoster>(Generator.Generate(new("2027-01",s,p,Seed:seed)).Draft);
        var paid=Assert.Single(draft.Cells);
        Assert.Equal((pm.Id,I("A"),true),(paid.TrackId,paid.WorkerId,paid.FulfillsDeferredTurn));
        Assert.Equal(independent,Assert.Single(draft.EndPositions.QueueDeferred[am.Id]));
        Assert.Empty(draft.EndPositions.QueueDeferred[pm.Id]);
    }

    [Property(MaxTest=4)]
    public void MultipleReasonsRetainOnlyTheOriginalUnpaidTurn(int seed)
    {
        foreach(bool reverse in new[]{false,true})
        foreach(bool leave in new[]{false,true})
        foreach(var mode in Enum.GetValues<ScheduleMode>())
        {
            var (s,p,am,pm)=Setup(mode);
            pm=pm with {LeaveTurnPolicy=LeaveTurnPolicy.ReturnFirst};
            int afternoonDate=reverse?29:30;
            var next=new DateOnly(2027,1,1);
            var firstReason=leave?DeferredReason.Leave:DeferredReason.Weekday;
            s=s with {Tracks=[am,pm],DateExceptions=[Work(D(29),reverse?pm:am),Work(D(30),reverse?am:pm),Work(next,pm)],
                 Rules=[..s.Rules,Rule(RuleKind.Unavailable,severity:Severity.Required)],
                 Workers=s.Workers.Select(w=>w.Id==I("A")?w with
                 {AvailableDays=leave?[D(afternoonDate).DayOfWeek,DayOfWeek.Friday]:[DayOfWeek.Friday],
                    UnavailableDates=leave?[D(afternoonDate)]:[]}:w).ToArray()};
            p=p with {QueueNext=new Dictionary<string,string>{{am.Id,I("A")},{pm.Id,I("A")}}};
            var december=Assert.IsType<DraftRoster>(Generator.Generate(new("2026-12",s,p,Seed:seed)).Draft);
            var expected=reverse?pm.Id:am.Id;
            var entry=Assert.Single(december.EndPositions.QueueDeferred.SelectMany(pair=>pair.Value.Select(turn=>(pair.Key,turn))));
            Assert.Equal((expected,I("A"),D(29),0,reverse?firstReason:DeferredReason.Shift),
                (entry.Key,entry.turn.WorkerId,entry.turn.FirstSkippedDate,entry.turn.QueueIndexAtSkip,entry.turn.Reason));
            Assert.True(entry.turn.Includes(firstReason));
            Assert.True(entry.turn.Includes(DeferredReason.Shift));
            var confirmed=Confirm(december);
            var carried=QueueStateRecovery.Recover("2027-01",s,[confirmed]).Suggested;
            var january=Assert.IsType<DraftRoster>(Generator.Generate(new("2027-01",s,carried,[confirmed],seed)).Draft);
            Assert.Equal((next,I("A"),true),(Assert.Single(january.Cells).Date,january.Cells[0].WorkerId,january.Cells[0].FulfillsDeferredTurn));
            Assert.Empty(january.EndPositions.QueueDeferred.SelectMany(pair=>pair.Value));
        }
    }

    [Property(MaxTest=4)]
    public void ShiftTurnCarryUsesTheSameFinalCellsInBothModesAndAcrossMonths(int seed)
    {
        foreach(var mode in Enum.GetValues<ScheduleMode>())
        foreach(bool biweekly in new[]{false,true})
        foreach(bool locked in new[]{false,true})
        {
            var (s,p,morning,afternoon)=Setup(mode);
            var first=new DateOnly(2027,1,4);
            if(biweekly)s=s with {Workers=s.Workers.Select(w=>w.Id==I("A")?w with {BiweeklyStart=D(21)}:w).ToArray()};
            s=s with {DateExceptions=[Work(D(31),morning),Work(first,afternoon),Work(first.AddDays(14),afternoon)]};
            var december=Assert.IsType<DraftRoster>(Generator.Generate(new GenerateInput("2026-12",s,p,Seed:seed)
                {QueueStarts=[new(morning.Id,D(31),I("B"))]}).Draft);
            var debt=new DeferredTurn(I("A"),D(31),0){Reason=DeferredReason.Shift};
            Assert.Equal(debt,Assert.Single(december.EndPositions.QueueDeferred[morning.Id]));
            foreach(var reviewMode in Enum.GetValues<ScheduleMode>())
            {
                var review=RosterReview.RecalculateTurns(december with {Snapshot=december.Snapshot with {Settings=s with {Mode=reviewMode}}},[]);
                Assert.Equal(debt,Assert.Single(review.EndPositions.QueueDeferred[morning.Id]));
                Assert.Equal(I("C"),review.EndPositions.QueueNext[morning.Id]);
            }
            var confirmed=Confirm(december);
            var recovery=QueueStateRecovery.Recover("2027-01",s,[confirmed]);
            Assert.Equal(debt,Assert.Single(recovery.Suggested.QueueDeferred[morning.Id]));
            RosterCell[] held=locked?[new(first,I("D"),I("afternoon"),afternoon.Id,CellState.Shift,CellOrigin.Manual){IsDateLocked=true}]:[];
            var january=Assert.IsType<DraftRoster>(Generator.Generate(new GenerateInput("2027-01",s,recovery.Suggested,[confirmed],seed)
                {DateLocks=held}).Draft);
            Assert.Equal(locked?first.AddDays(14):first,Assert.Single(january.Cells,c=>c.WorkerId==I("A")&&c.FulfillsDeferredTurn).Date);
            Assert.Empty(january.EndPositions.QueueDeferred[morning.Id]);
        }
    }

    [Fact]
    public void FairnessComparesOnlyActualOpportunitiesInEachShiftGroup()
    {
        var (s,p,morning,afternoon)=Setup(ScheduleMode.Fairness);
        var groups=FairnessGroupBuilder.Build(s,"2026-12");
        var am=Assert.Single(groups,g=>g.Demand.Any(d=>d.TrackId==morning.Id));
        var pm=Assert.Single(groups,g=>g.Demand.Any(d=>d.TrackId==afternoon.Id));
        Assert.Equal(new[]{I("B"),I("C"),I("D")}.Order(),am.MemberWorkerIds.Order());
        Assert.Contains(I("A"),pm.MemberWorkerIds);
        s=s with {Workers=s.Workers.Select(w=>w.Id==I("A")?w with {UnavailableDates=[D(7)]}:w).ToArray(),
            Rules=[..s.Rules,Rule(RuleKind.Unavailable,severity:Severity.Required)]};
        Assert.DoesNotContain(I("A"),FairnessGroupBuilder.ComparableMembers(pm,Context(s,positions:p)));
    }

    [Fact]
    public void InvalidFixedShiftIsCoveredAndAnInvalidLockedSeatRemainsWithItsWarning()
    {
        var (s,p,morning,_)=Setup(ScheduleMode.Sequential);
        s=s with {DateExceptions=[Work(D(7),morning)],Rules=[..s.Rules,
            Rule(RuleKind.FixedWeekday,new FixedWeekdayParams(I("A"),[DayOfWeek.Monday],morning.Id),Severity.Required)]};
        var ordinary=Generator.Generate(new("2026-12",s,p,Seed:42));
        var substitute=Assert.Single(Assert.IsType<DraftRoster>(ordinary.Draft).Cells);
        Assert.Equal((I("B"),I("A")),(substitute.WorkerId,substitute.FixedReplacementFor));
        var held=Generator.Generate(new GenerateInput("2026-12",s,p,Seed:42)
        {
            DateLocks=[new(D(7),I("A"),I("morning"),morning.Id,CellState.Shift,CellOrigin.Manual){IsDateLocked=true}]
        });
        var cell=Assert.Single(Assert.IsType<DraftRoster>(held.Draft).Cells);
        Assert.Equal(I("A"),cell.WorkerId);Assert.True(cell.IsDateLocked);
        Assert.Contains(held.Evaluation!.Violations,v=>v.RuleId=="UNAVAILABLE_SHIFT"&&v.WorkerIds.SequenceEqual([I("A")]));
    }

    internal static (Settings Settings,StartPositions Positions,PatternTrack Morning,PatternTrack Afternoon) Setup(ScheduleMode mode)
    {
        var s=Basic(4);
        var ids=new[]{"A","B","C","D"}.Select(I).ToArray();
        var morning=Own().Tracks[0] with {QueueWorkerIds=ids,QueueShiftTypeId=I("morning")};
        var afternoon=morning with {Id=I("pm-track"),Name="가상 오후",QueueShiftTypeId=I("afternoon")};
        s=s with
        {
            Mode=mode,AllowMultipleShiftsPerDay=false,WeekStart=DayOfWeek.Monday,Tracks=[morning,afternoon],
            ShiftTypes=[Shift("morning"),Shift("afternoon",8,"14:00","22:00")],
            DayClasses=s.DayClasses.Select(d=>d with {Working=false}).ToArray(),
            DateExceptions=[Work(D(7),morning,afternoon)],
            Workers=s.Workers.Select(w=>w.Id==I("A")?w with {AvailableDays=[DayOfWeek.Monday,DayOfWeek.Thursday],
                AvailableShiftTypeIds=[I("afternoon")]}:w).ToArray(),
            Rules=[Rule(RuleKind.Fairness),Rule(RuleKind.DailyStaffing,new DailyStaffingParams([]),Severity.Required)],
            Fairness=s.Fairness with {Total=new(true,1)}
        };
        var p=EmptyPositions with {QueueNext=new Dictionary<string,string>{{morning.Id,I("A")},{afternoon.Id,I("C")}}};
        return(s,p,morning,afternoon);
    }

    private static DateException Work(DateOnly date,params PatternTrack[] tracks)=>
        new(date,DateExceptionKind.Work,tracks.Select(t=>t.Id).ToArray(),[]);
}
