using System.Text.Json;

namespace DutySetter.Domain.Tests;

public class ModelRoundTripTests
{
    private static void RoundTrip<T>(T value)
    {
        var json=JsonSerializer.Serialize(value);var copy=JsonSerializer.Deserialize<T>(json);Assert.NotNull(copy);Assert.Equal(json,JsonSerializer.Serialize(copy));
    }
    [Fact] public void T35_T52_AllSnapshotFieldsAndRuleParameterTypesRoundTrip()
    {
        var s=Own();var relation=Rule(RuleKind.WorkRelation,new WorkRelationParams(RelationKind.Together,I("A"),I("B"),D(1),D(31)),id:I("relation"));
        s=s with{Workers=s.Workers.Select(w=>w with{EmploymentStart=D(1),EmploymentEnd=new(2027,1,31),UnavailableDates=[D(2)]}).ToArray(),DateExceptions=[new(D(25),DateExceptionKind.Work,[I("week")],[new(I("week"),I("weekday"),2)])],
            Holidays=[new(D(25),"삭제 휴일",HolidaySource.Statutory,["별칭"],true,true)],Rules=s.Rules.Concat(new[]{relation,
                Rule(RuleKind.ShiftSpecific,new ShiftMaxConsecutiveParams(I("weekday"),2),id:I("max")),Rule(RuleKind.ShiftSpecific,new RestAfterShiftParams(I("weekday"),2),id:I("rest")),
                Rule(RuleKind.ShiftSpecific,new ForbiddenNextParams(I("weekday"),I("saturday")),id:I("next")),Rule(RuleKind.ShiftSpecific,new AllowedWorkersParams(I("weekday"),[I("A")]),id:I("allowed"))}).ToArray()};
        var opening=EmptyPositions with{Map=new Dictionary<string,IReadOnlyDictionary<string,TrackPosition>>{[I("A")]=new Dictionary<string,TrackPosition>{[I("p")]=new(1,2)}},QueueNext=new Dictionary<string,string>{[I("week")]=I("C")},QueueDeferred=new Dictionary<string,IReadOnlyList<DeferredTurn>>{[I("week")]=[new(I("B"),D(2),1)]}};
        FairnessGroupLedger[] ledger=[new("group",[I("A"),I("B")],"2026-12",[new(I("A"),2,1,1,new Dictionary<string,int>{[I("weekday")]=2},16,1)])];
        var snapshot=new RosterSnapshot(s,opening,ledger,123,new(["2026-11"],[new("rest",new(2026,11,1),new(2026,11,30),"이력 부족")]));
        var cells=new[]{Cell(3,"B","weekday","week") with{FulfillsDeferredTurn=true},Cell(4,"A","weekday","week",CellState.LeaveBlank)};
        TurnEvent[] events=[new(D(2),I("week"),I("B"),TurnEventKind.Deferred,"휴가"),new(D(3),I("week"),I("B"),TurnEventKind.Fulfilled,null),new(D(4),I("week"),I("A"),TurnEventKind.Removed,"퇴사")];
        var output=new OutputOptions(OutputLayout.PersonDay,PaperKind.A3,PageOrientation.Portrait,"제목",new Dictionary<string,string>{[I("weekday")]="#123456"});
        var violation=new Violation(relation.RuleId,RuleKind.WorkRelation,Severity.Required,[D(3)],[I("A"),I("B")],[new(D(3),I("B"),I("weekday"),null)],"관계 위반");
        RoundTrip(s);RoundTrip(new DraftRoster("2026-12",cells,snapshot,opening,ledger,events,output));
        RoundTrip(new ConfirmedRoster("2026-12",cells,snapshot,opening,ledger,events,[violation],output));
        string[] excluded=["FixedAssignments","PartialRegeneration","HalfDayLeave","PreferredDays","PersonalWeight","QualificationExpiry","ForcedWorkDays","ReplacementWorkerId"];
        var names=typeof(Settings).Assembly.GetTypes().SelectMany(t=>t.GetProperties()).Select(p=>p.Name).ToArray();Assert.All(excluded,n=>Assert.DoesNotContain(n,names));
    }
}
