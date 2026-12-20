using System.Text.Json;
using Xunit.Abstractions;
namespace DutySetter.Engine.Tests;
public class SharedQueueBoundaryTests(ITestOutputHelper output)
{
    internal static Settings Shared()=>Basic(4) with {ShiftTypes=[Shift("duty",24,"09:00","09:00")],Tracks=[new(I("shared"),"공통 당직",Enum.GetValues<DayClass>(),TrackForm.Queue,[],[],new[]{I("A"),I("B"),I("C"),I("D")},I("duty"),1,LeaveTurnPolicy.ReturnFirst)],DayClasses=Enum.GetValues<DayClass>().Select(c=>new DayClassConfig(c,true)).ToArray(),Rules=[Rule(RuleKind.DailyStaffing,new DailyStaffingParams([]),Severity.Required),Rule(RuleKind.Unavailable,severity:Severity.Required),Rule(RuleKind.WorkRelation,new WorkRelationParams(RelationKind.Together,I("A"),I("C"),null,null){SharedSlot=true},Severity.Required)],ScheduleGrouping=ScheduleGrouping.AllTogether,Mode=ScheduleMode.Sequential,Carry=CarryMode.Continue};
    internal static StartPositions Start(string person="A")=>EmptyPositions with {QueueNext=new Dictionary<string,string>{{I("shared"),I(person)}}};
    private static string Names(DraftRoster d,DateOnly date)=>string.Join(",",d.Cells.Where(c=>c.Date==date&&c.State==CellState.Shift).Select(c=>d.Snapshot.Settings.Workers.Single(w=>w.Id==c.WorkerId).Name).Order(StringComparer.Ordinal));
    [Fact] public void DeletedSharedFulfillmentsRestoreLeaderIndexAndFifo()
    {
        var s=Shared();s=s with {Workers=s.Workers.Select(w=>w.Id==I("B")||w.Id==I("C")?w with {UnavailableDates=[D(1)]}:w).ToArray(),DateExceptions=Enumerable.Range(4,28).Select(d=>new DateException(D(d),DateExceptionKind.Off,[],[])).ToArray()};
        var r=Generator.Generate(new("2026-12",s,Start(),Seed:42));Assert.NotNull(r.Draft);
        Assert.Equal("D",Names(r.Draft,D(1)));Assert.Equal("A,C",Names(r.Draft,D(2)));Assert.Equal("B",Names(r.Draft,D(3)));
        Assert.Contains(r.Draft.Cells,c=>c.Date==D(2)&&c.WorkerId==I("C")&&c.FulfillsDeferredTurn);Assert.Contains(r.Draft.Cells,c=>c.Date==D(3)&&c.WorkerId==I("B")&&c.FulfillsDeferredTurn);
        var history=new ConfirmedRoster(r.Draft.YearMonth,r.Draft.Cells.Where(c=>c.Date!=D(2)&&c.Date!=D(3)).ToArray(),r.Draft.Snapshot,r.Draft.EndPositions,r.Draft.Baselines,r.Draft.TurnEvents,[],r.Draft.Output);
        var current=s with {DateExceptions=[]};var recovery=DutySetter.Engine.Carry.QueueStateRecovery.Recover("2027-01",current,[history]);Assert.True(recovery.NeedsConfirmation);
        var restored=recovery.Suggested.QueueDeferred[I("shared")];Assert.Equal(new[]{I("C"),I("B")},restored.Select(d=>d.WorkerId));Assert.Equal(new[]{0,1},restored.Select(d=>d.QueueIndexAtSkip));Assert.All(restored,d=>Assert.Equal(D(1),d.FirstSkippedDate));
        var next=Generator.Generate(new("2027-01",current,recovery.Suggested,[history],Seed:42));Assert.NotNull(next.Draft);Assert.Equal("A,C",Names(next.Draft,new(2027,1,1)));Assert.Equal("B",Names(next.Draft,new(2027,1,2)));
    }
    [Fact] public void SharedHireAndRetirementDatesAreInclusiveAndThenSolo()
    {
        var s=Shared();s=s with {Workers=s.Workers.Select(w=>w.Id==I("C")?w with {EmploymentStart=D(2),EmploymentEnd=D(5)}:w).ToArray(),Rules=s.Rules.Select(r=>r.Params is WorkRelationParams p?r with {Params=p with {To=D(5)}}:r).ToArray()};var r=Generator.Generate(new("2026-12",s,Start("D"),Seed:42));Assert.NotNull(r.Draft);
        Assert.Equal("D",Names(r.Draft,D(1)));Assert.Equal("A,C",Names(r.Draft,D(2)));Assert.Equal("B",Names(r.Draft,D(3)));Assert.Equal("D",Names(r.Draft,D(4)));Assert.Equal("A,C",Names(r.Draft,D(5)));Assert.Equal("B",Names(r.Draft,D(6)));Assert.Equal("D",Names(r.Draft,D(7)));Assert.Equal("A",Names(r.Draft,D(8)));Assert.DoesNotContain(r.Draft.Cells,c=>c.WorkerId==I("C")&&(c.Date<D(2)||c.Date>D(5)));Assert.DoesNotContain(r.Draft.Cells,c=>c.State==CellState.Unfilled);
    }
    [Fact] public void OffDayDoesNotConsumeTurnAndStatutoryHolidayContinuesSameQueue()
    {
        var s=Shared() with {DateExceptions=[new(D(2),DateExceptionKind.Off,[],[])]};var r=Generator.Generate(new("2026-12",s,Start(),Seed:42));Assert.NotNull(r.Draft);Assert.Equal("A,C",Names(r.Draft,D(1)));Assert.Equal("",Names(r.Draft,D(2)));Assert.Equal("B",Names(r.Draft,D(3)));Assert.Equal("D",Names(r.Draft,D(4)));Assert.Equal("B",Names(r.Draft,D(24)));Assert.Equal("D",Names(r.Draft,D(25)));Assert.Equal("A,C",Names(r.Draft,D(26)));
    }
    [Fact] public void SharedDeferredFifoUsesUnitPositionAndSurvivesMonthBoundary()
    {
        var s=Shared();s=s with {Workers=s.Workers.Select(w=>w.Id==I("B")||w.Id==I("C")?w with {UnavailableDates=[D(1)]}:w).ToArray(),DateExceptions=Enumerable.Range(2,30).Select(d=>new DateException(D(d),DateExceptionKind.Off,[],[])).ToArray()};var r=Generator.Generate(new("2026-12",s,Start(),Seed:42));Assert.NotNull(r.Draft);Assert.Equal("D",Names(r.Draft,D(1)));var debt=r.Draft.EndPositions.QueueDeferred[I("shared")];Assert.Equal(new[]{I("C"),I("B")},debt.Select(d=>d.WorkerId));Assert.Equal(new[]{0,1},debt.Select(d=>d.QueueIndexAtSkip));Assert.All(debt,d=>Assert.Equal(D(1),d.FirstSkippedDate));
        var confirmed=new ConfirmedRoster(r.Draft.YearMonth,r.Draft.Cells,r.Draft.Snapshot,r.Draft.EndPositions,r.Draft.Baselines,r.Draft.TurnEvents,[],r.Draft.Output);var next=Generator.Generate(new("2027-01",s with {DateExceptions=[]},History:[confirmed],Seed:42));Assert.NotNull(next.Draft);Assert.Equal("A,C",Names(next.Draft,new(2027,1,1)));Assert.Equal("B",Names(next.Draft,new(2027,1,2)));Assert.Equal("A,C",Names(next.Draft,new(2027,1,3)));Assert.Contains(next.Draft.TurnEvents,e=>e.Date==new DateOnly(2027,1,1)&&e.WorkerId==I("C")&&e.Kind==TurnEventKind.Fulfilled);Assert.Contains(next.Draft.TurnEvents,e=>e.Date==new DateOnly(2027,1,2)&&e.WorkerId==I("B")&&e.Kind==TurnEventKind.Fulfilled);
    }
    [Fact] public void MonthCarryStartsBThenDThenAC()
    {
        var s=Shared();var r=Generator.Generate(new("2026-12",s,Start(),Seed:42));Assert.NotNull(r.Draft);Assert.Equal("A,C",Names(r.Draft,D(31)));Assert.Equal(I("B"),r.Draft.EndPositions.QueueNext[I("shared")]);var confirmed=new ConfirmedRoster(r.Draft.YearMonth,r.Draft.Cells,r.Draft.Snapshot,r.Draft.EndPositions,r.Draft.Baselines,r.Draft.TurnEvents,[],r.Draft.Output);var next=Generator.Generate(new("2027-01",s,History:[confirmed],Seed:42));Assert.NotNull(next.Draft);Assert.Equal("B",Names(next.Draft,new(2027,1,1)));Assert.Equal("D",Names(next.Draft,new(2027,1,2)));Assert.Equal("A,C",Names(next.Draft,new(2027,1,3)));Assert.DoesNotContain(next.Draft.Cells,c=>c.State==CellState.Unfilled);
    }
    [Fact] public void T21_CrossProcessSharedQueueSource()
    {
        var r=Generator.Generate(new("2026-12",Shared(),Start()));Assert.NotNull(r.Draft);Assert.Equal("A,C",Names(r.Draft,D(1)));Assert.Equal("B",Names(r.Draft,D(2)));output.WriteLine("SHARED_BYTES "+Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(r.Draft)));
    }
}
