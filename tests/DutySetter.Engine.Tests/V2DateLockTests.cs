using System.Text.Json;
using System.Text.Json.Nodes;
using DutySetter.Engine.Ports;

namespace DutySetter.Engine.Tests;

public class V2DateLockTests
{
    [Theory]
    [InlineData(ScheduleMode.Sequential)]
    [InlineData(ScheduleMode.Fairness)]
    public void LockedShiftStaysAndDoesNotAdvanceTheQueue(ScheduleMode mode)
    {
        var (settings,opening,track)=Setup(mode);
        var selected=new RosterCell(D(1),I("C"),track.QueueShiftTypeId,track.Id,CellState.Shift,CellOrigin.Manual);
        var result=GenerateWithLock(settings,opening,track,selected);
        var draft=Assert.IsType<DraftRoster>(result.Draft);
        Assert.Equal(I("C"),Assert.Single(draft.Cells,c=>c.Date==D(1)).WorkerId);
        Assert.Equal(I("A"),Assert.Single(draft.Cells,c=>c.Date==D(2)).WorkerId);
        Assert.Equal(I("B"),draft.EndPositions.QueueNext[track.Id]);
        Assert.DoesNotContain(result.Evaluation!.Violations,v=>v.Severity==Severity.Required);
    }

    [Theory]
    [InlineData(ScheduleMode.Sequential)]
    [InlineData(ScheduleMode.Fairness)]
    public void LockedUnavailableWorkerStaysWhileOtherWorkIsAssigned(ScheduleMode mode)
    {
        var (settings,opening,track)=Setup(mode);
        settings=settings with {Workers=settings.Workers.Select(w=>w.Id==I("C")?w with {EmploymentEnd=new(2026,11,30)}:w).ToArray()};
        var result=GenerateWithLock(settings,opening,track,new(D(1),I("C"),track.QueueShiftTypeId,track.Id,CellState.Shift,CellOrigin.Manual));
        var draft=Assert.IsType<DraftRoster>(result.Draft);
        Assert.Equal(I("C"),Assert.Single(draft.Cells,c=>c.Date==D(1)).WorkerId);
        Assert.Equal(I("A"),Assert.Single(draft.Cells,c=>c.Date==D(2)).WorkerId);
        Assert.Contains(result.Evaluation!.Violations,v=>v.Dates.Contains(D(1))&&v.WorkerIds.Contains(I("C")));
    }

    [Fact]
    public void AlternatingWeekDefersUntilTheNextEligibleWeek()
    {
        var (settings,opening,track)=Setup(ScheduleMode.Sequential);
        settings=settings with
        {
            Workers=[settings.Workers[0] with {AvailableDays=[DayOfWeek.Thursday]}],
            Tracks=[track with {QueueWorkerIds=[I("A")]}],
            DateExceptions=new[]{3,10,17}.Select(day=>new DateException(D(day),DateExceptionKind.Work,[track.Id],[])).ToArray()
        };
        var json=JsonSerializer.SerializeToNode(settings)!;
        json["Workers"]![0]!["BiweeklyStart"]="2026-12-01";
        var draft=Assert.IsType<DraftRoster>(Generator.Generate(new("2026-12",json.Deserialize<Settings>()!,opening,Seed:42)).Draft);
        Assert.Equal(I("A"),Assert.Single(draft.Cells,c=>c.Date==D(3)).WorkerId);
        Assert.Equal(CellState.Unfilled,Assert.Single(draft.Cells,c=>c.Date==D(10)).State);
        var returned=Assert.Single(draft.Cells,c=>c.Date==D(17));
        Assert.Equal(I("A"),returned.WorkerId);Assert.True(returned.FulfillsDeferredTurn);
        Assert.Equal(DeferredReason.Weekday,Assert.Single(draft.TurnEvents,e=>e.Date==D(10)&&e.Kind==TurnEventKind.Deferred).DeferredReason);
    }

    private static (Settings Settings,StartPositions Opening,PatternTrack Track) Setup(ScheduleMode mode)
    {
        var track=Own().Tracks[0] with {QueueWorkerIds=[I("A"),I("B"),I("C")]};
        var settings=Own() with
        {
            Mode=mode,Workers=Own().Workers.Take(3).ToArray(),Tracks=[track],
            DayClasses=Enum.GetValues<DayClass>().Select(c=>new DayClassConfig(c,false)).ToArray(),
            DateExceptions=[new(D(1),DateExceptionKind.Work,[track.Id],[]),new(D(2),DateExceptionKind.Work,[track.Id],[])],
            Rules=[Rule(RuleKind.Fairness)],Fairness=Own().Fairness with {Total=new(true,1)}
        };
        var opening=EmptyPositions with {QueueNext=new Dictionary<string,string>{{track.Id,I("A")}}};
        return (settings,opening,track);
    }

    private static GenerateResult GenerateWithLock(Settings settings,StartPositions opening,PatternTrack track,RosterCell locked)
    {
        var input=new GenerateInput("2026-12",settings,opening,Seed:42){QueueStarts=[new(track.Id,D(2),I("A"))]};
        var json=JsonSerializer.SerializeToNode(input)!;
        var locks=JsonSerializer.SerializeToNode(new[]{locked})!.AsArray();
        locks[0]!["IsDateLocked"]=true;
        json["DateLocks"]=locks;
        return Generator.Generate(json.Deserialize<GenerateInput>()!);
    }
}
