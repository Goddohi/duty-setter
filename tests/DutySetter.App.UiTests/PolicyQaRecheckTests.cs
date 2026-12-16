using DutySetter.App.Simple;
namespace DutySetter.App.UiTests;

public class PolicyQaRecheckTests
{
    private static readonly DateOnly First=new(2027,1,1);
    private static (Settings Settings,StartPositions Positions) Model(int count=1,bool shared=false,int people=7)
    {
        var card=SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Three);
        card=card with {Shifts=card.Shifts.Select(t=>t with {Count=count}).ToArray()};
        var m=SimpleSettingsMapper.Write(Basic(people),EmptyPositions,[card],new(false,false,false),false,ScheduleGrouping.AllTogether);
        var s=m.Settings with {AllowMultipleShiftsPerDay=false,MaxShiftsPerDay=2,
            DateExceptions=Enumerable.Range(2,30).Select(d=>new DateException(new(2027,1,d),DateExceptionKind.Off,[],[])).ToArray()};
        if(shared)s=s with {Rules=s.Rules.Append(Rule(RuleKind.WorkRelation,new WorkRelationParams(RelationKind.Together,I("A"),I("C"),null,null){SharedSlot=true},Severity.Required)).ToArray()};
        return(s,m.Positions);
    }
    private static StartPositions Opening(Settings s,params string[] names)=>EmptyPositions with {QueueNext=s.Tracks.Select((t,i)=>(t.Id,Worker:I(names[i]))).ToDictionary(p=>p.Id,p=>p.Worker)};
    private static RosterCell Assigned(Settings s,int index,string worker,int day=1)=>new(new(2027,1,day),I(worker),s.Tracks[index].QueueShiftTypeId,s.Tracks[index].Id,CellState.Shift,CellOrigin.Manual);
    private static DraftRoster Draft(Settings s,StartPositions opening,IReadOnlyList<RosterCell>? cells=null)=>new("2027-01",cells??s.Tracks.Select(t=>new RosterCell(First,null,t.QueueShiftTypeId,t.Id,CellState.Unfilled,CellOrigin.Generated)).ToArray(),new(s,opening,[],42,new([],[])),opening,[],[],new(OutputLayout.Calendar,PaperKind.A4,PageOrientation.Landscape,null,new Dictionary<string,string>()));
    private static string? Hint(DraftRoster draft)=>RosterGuidance.Hint(draft,RosterGuidance.Missing(draft));

    [Theory][InlineData(1,"A","B","D")][InlineData(2,"A","D","F")]
    public void RecommendationReservesEveryRequiredSharedUnit(int count,string first,string second,string third)
    {
        var m=Model(count,true);var p=SimpleStartPolicy.Recommend(m.Settings,"2027-01",m.Positions);
        Assert.Equal(new[]{I(first),I(second),I(third)},m.Settings.Tracks.Select(t=>p.QueueNext[t.Id]));
        var result=SimpleGenerationPolicy.Generate(new("2027-01",m.Settings,p,Seed:42),null,default);Assert.NotNull(result.Draft);
        Assert.DoesNotContain(result.Draft.Cells,c=>c.Date==First&&c.State==CellState.Unfilled);
        Assert.DoesNotContain(result.Draft.Cells.Where(c=>c.State==CellState.Shift).GroupBy(c=>(c.Date,c.WorkerId)),g=>g.Count()>1);
        if(count==2)
        {
            string[][] expected=[["A","B","C"],["D","E"],["F","G"]];
            for(int i=0;i<3;i++)Assert.Equal(expected[i].Select(I).Order(),result.Draft.Cells.Where(c=>c.Date==First&&c.TrackId==m.Settings.Tracks[i].Id&&c.State==CellState.Shift).Select(c=>c.WorkerId).Order());
        }
    }
    [Fact]public void UnequalDemandAndUnchangedLaterQueueReserveWholeBlocks()
    {
        var m=Model(2,true);var s=m.Settings with {Tracks=m.Settings.Tracks.Select((t,i)=>t with {PeoplePerDay=i==0?2:1}).ToArray()};
        var p=SimpleStartPolicy.Recommend(s,"2027-01",m.Positions);Assert.Equal(new[]{I("A"),I("D"),I("E")},s.Tracks.Select(t=>p.QueueNext[t.Id]));
        p=SimpleStartPolicy.Recommend(m.Settings,"2027-01",Opening(m.Settings,"F","B","A"),new HashSet<string>{m.Settings.Tracks[1].Id});
        Assert.Equal(new[]{I("F"),I("D"),I("A")},m.Settings.Tracks.Select(t=>p.QueueNext[t.Id]));
    }
    [Fact]public void RecommendationDoesNotInventCapacityWhenOnlyFourUnitsExist()
    {
        var m=Model(2,true,5);var p=SimpleStartPolicy.Recommend(m.Settings,"2027-01",m.Positions);
        Assert.Equal(new[]{I("A"),I("D"),I("A")},m.Settings.Tracks.Select(t=>p.QueueNext[t.Id]));
        var result=SimpleGenerationPolicy.Generate(new("2027-01",m.Settings,p,Seed:42),null,default);Assert.NotNull(result.Draft);
        Assert.Equal(2,result.Draft.Cells.Count(c=>c.Date==First&&c.State==CellState.Unfilled));
    }

    [Theory][InlineData("off")][InlineData("zero")][InlineData("closed")][InlineData("removed")]
    public void OldUnfilledCellsCannotCreateStoppedDemand(string change)
    {
        var m=Model();var old=Draft(m.Settings,Opening(m.Settings,"A","B","C"));Assert.Equal(3,RosterGuidance.Missing(old).Sum(v=>v.Seats));
        var s=m.Settings;
        if(change=="off")s=s with {DateExceptions=[new(First,DateExceptionKind.Off,[],[]),..s.DateExceptions]};
        if(change=="zero")s=s with {DateExceptions=[new(First,DateExceptionKind.Work,s.Tracks.Select(t=>t.Id).ToArray(),s.Tracks.Select(t=>new DayDemand(t.Id,t.QueueShiftTypeId!,0)).ToArray()),..s.DateExceptions]};
        if(change=="closed")s=s with {DayClasses=s.DayClasses.Select(d=>d with {Working=false}).ToArray()};
        if(change=="removed")s=s with {Tracks=[],Rules=s.Rules.Where(r=>r.Kind!=RuleKind.DailyStaffing).Append(Rule(RuleKind.DailyStaffing,new DailyStaffingParams([]),Severity.Required)).ToArray()};
        var current=old with {Snapshot=old.Snapshot with {Settings=s}};Assert.Empty(RosterGuidance.Missing(current));Assert.Null(Hint(current));
    }
    [Theory][InlineData(1,3)][InlineData(2,6)]public void CurrentDemandCountsMissingCellsEvenWithoutPlaceholders(int count,int expected)
    {
        var m=Model(count);var d=Draft(m.Settings,Opening(m.Settings,"A","B","C"),[]);Assert.Equal(expected,RosterGuidance.Missing(d).Sum(v=>v.Seats));
    }
    [Fact]public void ZeroForOneRoleDoesNotHideOtherCurrentShortages()
    {
        var m=Model();var s=m.Settings with {DateExceptions=[new(First,DateExceptionKind.Work,m.Settings.Tracks.Select(t=>t.Id).ToArray(),[new(m.Settings.Tracks[0].Id,m.Settings.Tracks[0].QueueShiftTypeId!,0)]),..m.Settings.DateExceptions]};
        var missing=RosterGuidance.Missing(Draft(s,Opening(s,"A","B","C")));Assert.Equal(2,missing.Sum(v=>v.Seats));Assert.Equal(new[]{"저녁","야간"},missing.Select(v=>v.Shift));
    }

    [Theory][InlineData("queue",3)][InlineData("allowed",2)][InlineData("sharedUnavailable",5)]
    public void CapacityUsesActualQueueAndTypeEligibility(string restriction,int capacity)
    {
        var m=Model(restriction=="sharedUnavailable"?2:1,restriction=="sharedUnavailable");var s=m.Settings;
        if(restriction=="queue")s=s with {Tracks=s.Tracks.Select(t=>t with {QueueWorkerIds=[I("A"),I("B"),I("C")]}).ToArray()};
        if(restriction=="allowed")s=s with {Rules=s.Rules.Concat(new[]{new[]{"A"},new[]{"A"},new[]{"B","C"}}.Select((people,i)=>Rule(RuleKind.ShiftSpecific,new AllowedWorkersParams(s.Tracks[i].QueueShiftTypeId!,people.Select(I).ToArray()),Severity.Required,id:"fake-allowed-"+i))).ToArray()};
        if(restriction=="sharedUnavailable")s=s with {Workers=s.Workers.Select(w=>w.Id==I("C")?w with {UnavailableDates=[First]}:w).ToArray()};
        var d=Draft(s,Opening(s,"A","B","D"));
        Assert.Equal(restriction=="queue"?"1월 1일: 하루 3자리에 근무 가능 3단위 — 쉬는 여유가 없습니다":$"1월 1일: 참여 순번·유형별 가능자 기준으로 하루 {(restriction=="sharedUnavailable"?6:3)}자리 중 최대 {capacity}자리만 채울 수 있습니다",Hint(d));
    }
    [Theory][InlineData(false,Severity.Required)][InlineData(true,Severity.Recommended)]
    public void DisabledOrRecommendedAllowedListsDoNotReduceCapacity(bool enabled,Severity severity)
    {
        var m=Model();var s=m.Settings with {Rules=m.Settings.Rules.Concat(m.Settings.Tracks.Select((t,i)=>Rule(RuleKind.ShiftSpecific,new AllowedWorkersParams(t.QueueShiftTypeId!,[I("A")]),severity,enabled,"fake-allowed-"+i))).ToArray()};
        Assert.Null(Hint(Draft(s,Opening(s,"A","B","D"))));
    }
    [Theory][InlineData("otherQueue")][InlineData("unused")][InlineData("underLimit")][InlineData("disallowed")][InlineData("rest")][InlineData("auto")][InlineData("deferred")]
    public void DuplicateStartsAreNotAReasonForAnUnrelatedMissingSeat(string reason)
    {
        var m=Model();var s=m.Settings;var opening=Opening(s,"A",reason=="otherQueue"?"A":"B",reason=="otherQueue"?"D":"A");
        var cells=new List<RosterCell>{Assigned(s,0,reason=="unused"?"C":"A"),Assigned(s,1,"B")};
        if(reason=="underLimit")s=s with {AllowMultipleShiftsPerDay=true};
        if(reason=="disallowed")s=s with {Rules=s.Rules.Append(Rule(RuleKind.ShiftSpecific,new AllowedWorkersParams(s.Tracks[2].QueueShiftTypeId!,[I("D")]),Severity.Required)).ToArray()};
        if(reason=="auto")s=s with {Mode=ScheduleMode.Fairness,AdjustmentEnabled=true};
        if(reason=="deferred"){s=s with {Tracks=s.Tracks.Select((t,i)=>i==2?t with {LeaveTurnPolicy=LeaveTurnPolicy.ReturnFirst}:t).ToArray()};opening=opening with {QueueDeferred=new Dictionary<string,IReadOnlyList<DeferredTurn>>{{s.Tracks[2].Id,[new(I("D"),new(2026,12,31),3)]}}};}
        if(reason=="rest")
        {
            s=s with {DateExceptions=s.DateExceptions.Where(e=>e.Date.Day!=2).ToArray(),Rules=s.Rules.Append(Rule(RuleKind.ShiftSpecific,new RestAfterShiftParams(s.Tracks[1].QueueShiftTypeId!,1),Severity.Required)).ToArray()};
            cells=[Assigned(s,1,"A"),Assigned(s,0,"A",2),Assigned(s,1,"B",2)];
            // Jan1 is fully staffed; Jan2's only missing role is night, with a separate rest blocker.
            cells.Add(Assigned(s,0,"C"));cells.Add(Assigned(s,2,"D"));
        }
        Assert.Null(Hint(Draft(s,opening,cells)));
    }
    [Theory][InlineData(false,1)][InlineData(true,1)][InlineData(false,2)]
    public void StartHintRequiresActualSameUnitDailyLimitConsumption(bool shared,int limit)
    {
        var m=Model(shared:shared);var s=m.Settings with {AllowMultipleShiftsPerDay=limit==2};var opening=Opening(s,"A","B",shared?"C":"A");
        var cells=new List<RosterCell>{Assigned(s,0,"A"),Assigned(s,1,limit==2?"A":"B")};if(shared)cells.Add(Assigned(s,0,"C"));
        Assert.Equal("1월 1일: 야간 시작 차례가 앞 교대에서 하루 근무 상한을 썼습니다",Hint(Draft(s,opening,cells)));
        // Same pointers with a completed roster must never produce a shortage hint.
        cells.Add(Assigned(s,2,"F"));Assert.Null(Hint(Draft(s,opening,cells)));
    }

    [Theory]
    [InlineData(1,CellOrigin.Manual)]
    [InlineData(2,CellOrigin.Generated)]
    [InlineData(2,CellOrigin.Manual)]
    public void SavedOpeningIsNotEvidenceForAnEditedOrAlreadyAdvancedTurn(int day,CellOrigin origin)
    {
        var (settings,_)=Model();
        var s=settings with {DateExceptions=settings.DateExceptions.Where(e=>e.Date.Day!=day).ToArray()};
        var cells=new List<RosterCell>{Assigned(s,0,"A",day),Assigned(s,1,"C",day),
            Assigned(s,2,"B",day) with {WorkerId=null,State=CellState.Unfilled,Origin=origin}};
        if(day==2)cells.AddRange([Assigned(s,0,"D"),Assigned(s,1,"C"),Assigned(s,2,"A")]);
        var draft=Draft(s,Opening(s,"A","C","A"),cells);
        Assert.Equal("야간 1자리를 채우지 못했습니다(1일)",Assert.Single(RosterGuidance.Missing(draft)).Message);
        Assert.Null(Hint(draft));
    }
}
