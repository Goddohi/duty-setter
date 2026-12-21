using System.Text.Json;
using System.Text.Json.Nodes;

namespace DutySetter.Engine.Tests;

public class WeekdayAssignmentTests
{
    [Fact]
    public void RestrictedTurnReturnsBeforeTheQueueWithoutAdvancingIt()
    {
        var settings = Queue();
        var json = JsonSerializer.SerializeToNode(settings)!;
        json["Workers"]![0]!["AvailableDays"] = new JsonArray((int)DayOfWeek.Thursday);
        var result = Generator.Generate(new("2026-12", json.Deserialize<Settings>()!, Opening(), [], 42));
        var draft = Assert.IsType<DraftRoster>(result.Draft);
        Assert.Equal(new[] { I("B"), I("C"), I("A"), I("B") },
            draft.Cells.Where(c => c.Date <= D(4)).Select(c => c.WorkerId));
        Assert.Contains(draft.TurnEvents, e => e.Kind == TurnEventKind.Deferred &&
            e.Date == D(1) && e.WorkerId == I("A") && e.ReasonKo == "근무 불가 요일");
        Assert.True(Assert.Single(draft.Cells, c => c.Date == D(3)).FulfillsDeferredTurn);
    }

    [Fact]
    public void FixedSeatLeavesTheCursorAndHolidayReplacementUsesTheQueue()
    {
        var settings = Queue();
        var json = JsonSerializer.SerializeToNode(settings)!;
        json["Workers"]![2]!["UnavailableDates"] = new JsonArray("2026-12-09");
        ((JsonArray)json["Rules"]!).Add(JsonNode.Parse($$"""
            {"RuleId":"FIXED","Kind":11,"Enabled":true,"Severity":0,"Params":{"$type":"FixedWeekdayParams",
             "WorkerId":"{{I("C")}}","Days":[3],"TrackId":"{{I("week")}}"} }
            """));
        var draft = Assert.IsType<DraftRoster>(Generator.Generate(new("2026-12", json.Deserialize<Settings>()!, Opening(), [], 42)).Draft);
        Assert.Equal(I("A"), Assert.Single(draft.Cells, c => c.Date == D(1)).WorkerId);
        Assert.Equal(I("C"), Assert.Single(draft.Cells, c => c.Date == D(2)).WorkerId);
        Assert.True(Assert.Single(draft.Cells, c => c.Date == D(2)).IsFixedWeekday);
        Assert.Equal(I("B"), Assert.Single(draft.Cells, c => c.Date == D(3)).WorkerId);
        Assert.Equal(I("B"), Assert.Single(draft.Cells, c => c.Date == D(9)).WorkerId);
        Assert.Equal(I("C"), Assert.Single(draft.Cells, c => c.Date == D(9)).FixedReplacementFor);
    }

    [Fact]
    public void DuplicateAndIncompatibleFixedDaysFailStoredValidation()
    {
        var settings=Queue();
        var conflict=settings with {Workers=settings.Workers.Select((w,i)=>i==0?w with{AvailableDays=[DayOfWeek.Monday]}:w).ToArray(),
            Rules=settings.Rules.Concat(new RuleConfig[]
            {
                new("FIX_A",RuleKind.FixedWeekday,true,Severity.Required,new FixedWeekdayParams(I("A"),[DayOfWeek.Tuesday],I("week"))),
                new("FIX_B",RuleKind.FixedWeekday,true,Severity.Required,new FixedWeekdayParams(I("B"),[DayOfWeek.Tuesday],I("week")))
            }).ToArray()};
        var errors=DutySetter.Domain.Validation.SettingsValidator.ValidateStored(conflict);
        Assert.Contains(errors,e=>e.FieldPath=="Rules[FIX_A].Params");
        Assert.Contains(errors,e=>e.FieldPath=="Rules.FixedWeekday");
    }

    [Fact]
    public void FairSolverCannotMoveFixedOrWeekdayReturnAssignments()
    {
        var baseline=Queue();
        var settings=baseline with
        {
            Mode=ScheduleMode.Fairness,
            Fairness=baseline.Fairness with {Total=new(true,1)},
            Workers=baseline.Workers.Select(w=>w.Id==I("A")?w with{AvailableDays=[DayOfWeek.Thursday]}:w).ToArray(),
            Rules=baseline.Rules.Where(r=>r.Kind!=RuleKind.Fairness).Append(Rule(RuleKind.Fairness))
                .Append(new("FIX_C",RuleKind.FixedWeekday,true,Severity.Required,new FixedWeekdayParams(I("C"),[DayOfWeek.Wednesday],I("week")))).ToArray()
        };
        var result=Generator.Generate(new("2026-12",settings,Opening(),[],42,new SearchBudget(5000,300)));
        Assert.NotNull(result.Trace);
        var draft=Assert.IsType<DraftRoster>(result.Draft);
        var fixedSeat=Assert.Single(draft.Cells,c=>c.Date==D(2));
        Assert.Equal(I("C"),fixedSeat.WorkerId);Assert.True(fixedSeat.IsFixedWeekday);
        var returned=Assert.Single(draft.Cells,c=>c.Date==D(3));
        Assert.Equal(I("A"),returned.WorkerId);Assert.True(returned.FulfillsDeferredTurn);
        Assert.All(draft.Cells.Where(c=>c.WorkerId==I("A")),c=>Assert.Equal(DayOfWeek.Thursday,c.Date.DayOfWeek));
    }

    [Theory]
    [InlineData(ScheduleMode.Sequential)]
    [InlineData(ScheduleMode.Fairness)]
    public void SharedSeatOnlyWorksOnTheIntersection(ScheduleMode mode)
    {
        var settings=Queue() with {Mode=mode};
        settings=settings with
        {
            Workers=settings.Workers.Select((w,i)=>i switch
            {
                0=>w with{AvailableDays=[DayOfWeek.Tuesday,DayOfWeek.Thursday]},
                1=>w with{AvailableDays=[DayOfWeek.Thursday,DayOfWeek.Friday]},_=>w
            }).ToArray(),
            Rules=settings.Rules.Where(r=>r.Kind!=RuleKind.Fairness).Append(new("PAIR",RuleKind.WorkRelation,true,Severity.Required,
                new WorkRelationParams(RelationKind.Together,I("A"),I("B"),null,null){SharedSlot=true})).Append(Rule(RuleKind.Fairness)).ToArray(),
            Fairness=settings.Fairness with {Total=new(true,1)}
        };
        var draft=Assert.IsType<DraftRoster>(Generator.Generate(new("2026-12",settings,Opening(),[],42)).Draft);
        Assert.Equal(I("C"),Assert.Single(draft.Cells,c=>c.Date==D(1)).WorkerId);
        Assert.Equal(new[]{I("A"),I("B")},draft.Cells.Where(c=>c.Date==D(3)).Select(c=>c.WorkerId));
        Assert.All(draft.Cells.Where(c=>c.WorkerId==I("A")||c.WorkerId==I("B")),c=>Assert.Equal(DayOfWeek.Thursday,c.Date.DayOfWeek));
    }

    private static Settings Queue()
    {
        var settings = Own();
        return settings with
        {
            Workers = settings.Workers.Take(3).ToArray(),
            Tracks = [settings.Tracks[0] with { QueueWorkerIds = [I("A"), I("B"), I("C")], DayClasses = Enum.GetValues<DayClass>(), LeaveTurnPolicy = LeaveTurnPolicy.LoseTurn }],
            DayClasses = Enum.GetValues<DayClass>().Select(day => new DayClassConfig(day, true)).ToArray()
        };
    }

    private static StartPositions Opening() => EmptyPositions with
        { QueueNext = new Dictionary<string, string> { [I("week")] = I("A") } };
}
