using System.Text.Json;

namespace DutySetter.Domain.Tests;

public class ModelRoundTripTests
{
    private static T RoundTrip<T>(T value) where T : notnull
    {
        var json=JsonSerializer.Serialize(value);
        using var document=JsonDocument.Parse(json);
        AssertRequiredJsonKeys(value,document.RootElement);
        var copy=JsonSerializer.Deserialize<T>(json); Assert.NotNull(copy);
        // Compare each original object property directly. Neither side is reserialized.
        foreach(var property in typeof(T).GetProperties())
            Assert.Equivalent(property.GetValue(value),property.GetValue(copy),strict:true);
        return copy;
    }
    [Fact] public void T35_T52_AllSnapshotFieldsAndRuleParameterTypesRoundTrip()
    {
        var s=Own();var relation=Rule(RuleKind.WorkRelation,new WorkRelationParams(RelationKind.Together,I("A"),I("B"),D(1),D(31)),id:I("relation"));
        s=s with{SchemaVersion=2,SettingsVersion=7,PatternVersion=3,Mode=ScheduleMode.Fairness,Carry=CarryMode.Equalize,
            Fairness=new(new(true,2),new(true,3),new(true,4),new(true,90)),FairnessCriteriaInitialized=true,AdjustmentEnabled=true,CorrectLeaveDaysNextMonth=true,
            AllowMultipleShiftsPerDay=true,MaxShiftsPerDay=3,Staffing=StaffingMode.Minimum,WeekStart=DayOfWeek.Monday,
            Output=new(OutputLayout.PersonDay,PaperKind.A3,PageOrientation.Portrait),
            Tracks=s.Tracks.Select(t=>t with{LeaveTurnPolicy=LeaveTurnPolicy.ReturnFirst}).Concat(Pattern().Tracks).ToArray(),
            Workers=s.Workers.Select(w=>w with{EmploymentStart=D(1),EmploymentEnd=new(2027,1,31),UnavailableDates=[D(2)]}).ToArray(),DateExceptions=[new(D(25),DateExceptionKind.Work,[I("week")],[new(I("week"),I("weekday"),2)]),new(D(28),DateExceptionKind.Off,[],[])],
            Holidays=[new(D(25),"삭제 휴일",HolidaySource.Statutory,["별칭"],true,true)],Rules=s.Rules.Concat(new[]{relation,
                Rule(RuleKind.ShiftSpecific,new ShiftMaxConsecutiveParams(I("weekday"),2),id:I("max")),Rule(RuleKind.ShiftSpecific,new RestAfterShiftParams(I("weekday"),2),id:I("rest")),
                Rule(RuleKind.ShiftSpecific,new ForbiddenNextParams(I("weekday"),I("saturday")),id:I("next")),Rule(RuleKind.ShiftSpecific,new AllowedWorkersParams(I("weekday"),[I("A")]),id:I("allowed"))}).ToArray()};
        s=s with{Rules=s.Rules.Select(r=>r.Kind==RuleKind.DailyStaffing?r with{Params=new DailyStaffingParams([new(DayClass.Weekday,I("week"),I("weekday"),2)])}:r).ToArray()};
        var opening=EmptyPositions with{Map=new Dictionary<string,IReadOnlyDictionary<string,TrackPosition>>{[I("A")]=new Dictionary<string,TrackPosition>{[I("pattern")]=new(1,2)}},QueueNext=new Dictionary<string,string>{[I("week")]=I("C")},QueueDeferred=new Dictionary<string,IReadOnlyList<DeferredTurn>>{[I("week")]=[new(I("B"),D(2),1)]}};
        FairnessGroupLedger[] ledger=[new("group",[I("A"),I("B")],"2026-12",[new(I("A"),2,1,1,new Dictionary<string,int>{[I("weekday")]=2},16,1)])];
        var snapshot=new RosterSnapshot(s,opening,ledger,123,new(["2026-11"],[new("rest",new(2026,11,1),new(2026,11,30),"이력 부족")]));
        var cells=new[]{Cell(3,"B","weekday","week") with{FulfillsDeferredTurn=true,Origin=CellOrigin.Manual},Cell(4,"A","weekday","week",CellState.LeaveBlank),
            Cell(5,"A",track:"pattern",state:CellState.PatternOff),Cell(6,"A","weekday","week",CellState.Unfilled,CellOrigin.Adjusted)};
        TurnEvent[] events=[new(D(2),I("week"),I("B"),TurnEventKind.Deferred,"휴가"),new(D(3),I("week"),I("B"),TurnEventKind.Fulfilled,null),new(D(4),I("week"),I("A"),TurnEventKind.Removed,"퇴사")];
        var output=new OutputOptions(OutputLayout.PersonDay,PaperKind.A3,PageOrientation.Portrait,"제목",new Dictionary<string,string>{[I("weekday")]="#123456"});
        var violation=new Violation(relation.RuleId,RuleKind.WorkRelation,Severity.Required,[D(3)],[I("A"),I("B")],[new(D(3),I("B"),I("weekday"),1)],"관계 위반");
        RoundTrip(s);var draft=RoundTrip(new DraftRoster("2026-12",cells,snapshot,opening,ledger,events,output));
        var confirmed=RoundTrip(new ConfirmedRoster("2026-12",cells,snapshot,opening,ledger,events,[violation],output));
        AssertSnapshotContract(draft.Snapshot); AssertSnapshotContract(confirmed.Snapshot);
        Assert.Equal("2026-12",confirmed.YearMonth); Assert.Equal(cells,confirmed.Cells); Assert.Equal(events,confirmed.TurnEvents);
        Assert.True(confirmed.Cells[0].FulfillsDeferredTurn); Assert.Equal(CellOrigin.Manual,confirmed.Cells[0].Origin);
        Assert.Equal(CellState.LeaveBlank,confirmed.Cells[1].State); Assert.Equal(CellState.PatternOff,confirmed.Cells[2].State);
        Assert.Equal(CellState.Unfilled,confirmed.Cells[3].State); Assert.Null(confirmed.Cells[3].WorkerId);
        var retained=Assert.Single(confirmed.RetainedViolations);
        Assert.Equal(I("relation"),retained.RuleId); Assert.Equal(RuleKind.WorkRelation,retained.Kind); Assert.Equal(Severity.Required,retained.Severity);
        Assert.Equal(new[]{D(3)},retained.Dates); Assert.Equal(new[]{I("A"),I("B")},retained.WorkerIds);
        Assert.Equal(new CellRef(D(3),I("B"),I("weekday"),1),Assert.Single(retained.Cells)); Assert.Equal("관계 위반",retained.MessageKo);
        Assert.Equal(OutputLayout.PersonDay,confirmed.Output.Layout); Assert.Equal(PaperKind.A3,confirmed.Output.Paper);
        Assert.Equal(PageOrientation.Portrait,confirmed.Output.Orientation); Assert.Equal("제목",confirmed.Output.Title);
        Assert.Equal("#123456",confirmed.Output.ColorOverrides[I("weekday")]);
        string[] excluded=["FixedAssignments","PartialRegeneration","HalfDayLeave","PreferredDays","PersonalWeight","QualificationExpiry","ForcedWorkDays","ReplacementWorkerId"];
        var names=typeof(Settings).Assembly.GetTypes().SelectMany(t=>t.GetProperties()).Select(p=>p.Name).ToArray();Assert.All(excluded,n=>Assert.DoesNotContain(n,names));
    }

    private static void AssertSnapshotContract(RosterSnapshot snapshot)
    {
        // QA T52/S42: original input, exceptions/period/relation, state, seed, history provenance.
        Assert.Equal(123,snapshot.Seed); Assert.Equal(new[]{"2026-11"},snapshot.History.ConsultedMonths);
        Assert.Equal(new HistoryGap("rest",new(2026,11,1),new(2026,11,30),"이력 부족"),Assert.Single(snapshot.History.Gaps));
        Assert.Equal(new TrackPosition(1,2),snapshot.OpeningPositions.Map[I("A")][I("pattern")]);
        Assert.Equal(I("C"),snapshot.OpeningPositions.QueueNext[I("week")]);
        Assert.Equal(new DeferredTurn(I("B"),D(2),1),Assert.Single(snapshot.OpeningPositions.QueueDeferred[I("week")]));
        var settings=snapshot.Settings; Assert.Equal(2,settings.SchemaVersion); Assert.Equal(7,settings.SettingsVersion); Assert.Equal(3,settings.PatternVersion);
        Assert.All(settings.Workers,w=>{ Assert.Equal(D(1),w.EmploymentStart); Assert.Equal(new DateOnly(2027,1,31),w.EmploymentEnd); Assert.Equal(new[]{D(2)},w.UnavailableDates); });
        var exception=settings.DateExceptions[0]; Assert.Equal(D(25),exception.Date); Assert.Equal(DateExceptionKind.Work,exception.Kind);
        Assert.Equal(new[]{I("week")},exception.TrackIds); Assert.Equal(new DayDemand(I("week"),I("weekday"),2),Assert.Single(exception.Demand));
        Assert.Equal(D(28),settings.DateExceptions[1].Date); Assert.Equal(DateExceptionKind.Off,settings.DateExceptions[1].Kind);
        var relation=Assert.Single(settings.Rules,r=>r.RuleId==I("relation"));
        Assert.Equal(new WorkRelationParams(RelationKind.Together,I("A"),I("B"),D(1),D(31)),Assert.IsType<WorkRelationParams>(relation.Params));
        var holiday=Assert.Single(settings.Holidays); Assert.True(holiday.UserModified); Assert.True(holiday.UserDeleted); Assert.Equal(new[]{"별칭"},holiday.Aliases);
        var group=Assert.Single(snapshot.OpeningBaselines); Assert.Equal("group",group.GroupId); Assert.Equal("2026-12",group.LedgerStartMonth);
        Assert.Equal(new[]{I("A"),I("B")},group.MemberWorkerIds); var baseline=Assert.Single(group.Baselines);
        Assert.Equal(I("A"),baseline.WorkerId); Assert.Equal(2,baseline.TotalShifts); Assert.Equal(1,baseline.WorkDays);
        Assert.Equal(1,baseline.WeekendHoliday); Assert.Equal(2,baseline.PerShift[I("weekday")]); Assert.Equal(16m,baseline.Hours); Assert.Equal(1,baseline.LeaveCredit);
    }

    // Explicit required wire keys, independent of serializer/reflection-derived property names.
    private static readonly IReadOnlyDictionary<string,string> RequiredKeys=new Dictionary<string,string>
    {
        [nameof(Settings)]="SchemaVersion SettingsVersion PatternVersion Workers ShiftTypes Tracks Rules Mode Carry Fairness FairnessCriteriaInitialized AdjustmentEnabled CorrectLeaveDaysNextMonth DayClasses Holidays DateExceptions AllowMultipleShiftsPerDay MaxShiftsPerDay Staffing WeekStart Output",
        [nameof(Worker)]="Id Name DisplayOrder Archived UnavailableDates EmploymentStart EmploymentEnd",
        [nameof(ShiftType)]="Id Name ShortLabel Hours Start End Color Archived",
        [nameof(PatternTrack)]="Id Name DayClasses Form Steps PatternWorkerIds QueueWorkerIds QueueShiftTypeId PeoplePerDay LeaveTurnPolicy",
        [nameof(PatternStep)]="ShiftTypeId Days", [nameof(RuleConfig)]="RuleId Kind Enabled Severity Params",
        [nameof(NoParams)]="", [nameof(DailyStaffingParams)]="Demands", [nameof(StaffingDemand)]="Class TrackId ShiftTypeId Required",
        [nameof(MaxConsecutiveParams)]="Days", [nameof(MinRestParams)]="Minutes", [nameof(DayBalanceParams)]="Tolerance",
        [nameof(ShiftMaxConsecutiveParams)]="ShiftTypeId Days", [nameof(RestAfterShiftParams)]="ShiftTypeId RestDays",
        [nameof(ForbiddenNextParams)]="FromShiftTypeId ToShiftTypeId", [nameof(AllowedWorkersParams)]="ShiftTypeId WorkerIds",
        [nameof(WorkRelationParams)]="Relation WorkerA WorkerB From To",
        [nameof(FairnessCriteria)]="Total WeekendHoliday PerShiftType Hours", [nameof(FairnessCriterion)]="Enabled Tolerance",
        [nameof(FairnessHoursCriterion)]="Enabled ToleranceMinutes", [nameof(DayClassConfig)]="Class Working",
        [nameof(HolidayEntry)]="Date Name Source Aliases UserModified UserDeleted", [nameof(DateException)]="Date Kind TrackIds Demand",
        [nameof(DayDemand)]="TrackId ShiftTypeId Required", [nameof(OutputDefaults)]="Layout Paper Orientation",
        [nameof(OutputOptions)]="Layout Paper Orientation Title ColorOverrides",
        [nameof(DraftRoster)]="YearMonth Cells Snapshot EndPositions Baselines TurnEvents Output",
        [nameof(ConfirmedRoster)]="YearMonth Cells Snapshot EndPositions Baselines TurnEvents RetainedViolations Output",
        [nameof(RosterSnapshot)]="Settings OpeningPositions OpeningBaselines Seed History",
        [nameof(RosterCell)]="Date WorkerId ShiftTypeId TrackId State Origin FulfillsDeferredTurn",
        [nameof(StartPositions)]="Map QueueNext QueueDeferred", [nameof(TrackPosition)]="StepIndex DayInStep",
        [nameof(DeferredTurn)]="WorkerId FirstSkippedDate QueueIndexAtSkip",
        [nameof(FairnessGroupLedger)]="GroupId MemberWorkerIds LedgerStartMonth Baselines",
        [nameof(FairnessBaseline)]="WorkerId TotalShifts WorkDays WeekendHoliday PerShift Hours LeaveCredit",
        [nameof(TurnEvent)]="Date TrackId WorkerId Kind ReasonKo", [nameof(HistoryInfo)]="ConsultedMonths Gaps",
        [nameof(HistoryGap)]="RuleId From To MessageKo", [nameof(Violation)]="RuleId Kind Severity Dates WorkerIds Cells MessageKo",
        [nameof(CellRef)]="Date WorkerId ShiftTypeId SlotIndex"
    };

    private static void AssertRequiredJsonKeys(object? original,JsonElement json)
    {
        if(original is null) { Assert.Equal(JsonValueKind.Null,json.ValueKind); return; }
        if(original is string || original.GetType().IsValueType) return;
        if(original is System.Collections.IDictionary dictionary)
        {
            foreach(System.Collections.DictionaryEntry entry in dictionary)
                AssertRequiredJsonKeys(entry.Value,json.GetProperty((string)entry.Key));
            return;
        }
        if(original is System.Collections.IEnumerable sequence)
        {
            var elements=sequence.Cast<object?>().ToArray(); Assert.Equal(elements.Length,json.GetArrayLength());
            for(int i=0;i<elements.Length;i++) AssertRequiredJsonKeys(elements[i],json[i]);
            return;
        }
        Assert.True(RequiredKeys.TryGetValue(original.GetType().Name,out var names),$"Missing key contract for {original.GetType().Name}");
        foreach(var name in names!.Split(' ',StringSplitOptions.RemoveEmptyEntries))
        {
            Assert.True(json.TryGetProperty(name,out var element),$"Missing required JSON key {original.GetType().Name}.{name}");
            AssertRequiredJsonKeys(original.GetType().GetProperty(name)!.GetValue(original),element);
        }
        if(original is RuleParams) Assert.Equal(original.GetType().Name,json.GetProperty("$type").GetString());
    }
}
