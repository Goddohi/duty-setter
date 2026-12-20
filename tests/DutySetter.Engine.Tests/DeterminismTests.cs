using System.Text.Json;
using System.Text;
using FsCheck.Xunit;
using DutySetter.Engine.Fairness;
using Xunit.Abstractions;

namespace DutySetter.Engine.Tests;

public class DeterminismTests(ITestOutputHelper output)
{
    [Fact] public void T21_CrossProcessSource()
    {
        var s = F6().Settings; var bytes = JsonSerializer.SerializeToUtf8Bytes(Generator.Generate(new("2026-12", s, Seed: 42)).Draft);
        for (int i = 0; i < 10; i++) Assert.Equal(bytes, JsonSerializer.SerializeToUtf8Bytes(Generator.Generate(new("2026-12", s, Seed: 42)).Draft));
        output.WriteLine("ENGINE_BYTES " + Convert.ToBase64String(bytes));
    }
    [Fact] public void T21_CrossProcessDefaultSeedSource()
    {
        var pattern=Pattern(); var track=pattern.Tracks[0]; var second=track with { Id=I("pattern2"),DayClasses=[DayClass.Saturday] };
        var s=pattern with { Rules=[],Tracks=[track with { DayClasses=[DayClass.Weekday] },second,
            Own().Tracks[0] with { DayClasses=[DayClass.Sunday],QueueWorkerIds=pattern.Workers.Select(w=>w.Id).ToArray(),QueueShiftTypeId=I("morning") },
            Own().Tracks[1] with { DayClasses=[DayClass.Holiday],QueueWorkerIds=pattern.Workers.Select(w=>w.Id).ToArray(),QueueShiftTypeId=I("morning") }] };
        var p=PatternPositions with { Map=PatternPositions.Map.ToDictionary(x=>x.Key,x=>(IReadOnlyDictionary<string,TrackPosition>)new Dictionary<string,TrackPosition> { [track.Id]=x.Value[track.Id],[second.Id]=x.Value[track.Id] }),
            QueueNext=OwnPositions.QueueNext,QueueDeferred=new Dictionary<string,IReadOnlyList<DeferredTurn>> { [I("week")]=[],[I("sat")]=[] } };
        var reversed=p with { Map=p.Map.Reverse().ToDictionary(x=>x.Key,x=>x.Value.Reverse().ToDictionary(y=>y.Key,y=>y.Value) as IReadOnlyDictionary<string,TrackPosition>),
            QueueNext=p.QueueNext.Reverse().ToDictionary(x=>x.Key,x=>x.Value),QueueDeferred=p.QueueDeferred.Reverse().ToDictionary(x=>x.Key,x=>x.Value) };
        // Keep values identical, change only insertion order of all three position dictionaries.
        var a=Generator.Generate(new("2026-12",s,p)); var b=Generator.Generate(new("2026-12",s,reversed));
        Assert.NotNull(a.Draft); Assert.NotNull(b.Draft); Assert.Equal(a.Draft.Snapshot.Seed,b.Draft.Snapshot.Seed);
        Assert.Equal(JsonSerializer.Serialize(a.Draft.Cells),JsonSerializer.Serialize(b.Draft.Cells));
        Assert.Equal(JsonSerializer.Serialize(a.Draft),JsonSerializer.Serialize(b.Draft));
        output.WriteLine("DEFAULT_SEED "+a.Draft.Snapshot.Seed);
        output.WriteLine("DEFAULT_BYTES "+Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(a.Draft)));
    }

    [Fact] public void DifferentSeedsCanChangeTieBreaks()
    {
        var s = F6().Settings; Assert.NotEqual(JsonSerializer.Serialize(Generator.Generate(new("2026-12", s, Seed: 0)).Draft!.Cells), JsonSerializer.Serialize(Generator.Generate(new("2026-12", s, Seed: 1)).Draft!.Cells));
    }
    [Fact] public void T37_DisabledRuleAndDisplayOptionsDoNotPerturbDefaultSchedule()
    {
        var s = F6().Settings; var original = Generator.Generate(new("2026-12", s));
        var changed = s with { Rules = s.Rules.Append(Rule(RuleKind.MaxConsecutiveWork, new MaxConsecutiveParams(1), enabled: false)).ToArray(),
            WeekStart = DayOfWeek.Monday, Workers = s.Workers.Select(w => w with { Name = w.Name + "이름 변경" }).ToArray(), ShiftTypes = s.ShiftTypes.Select(t => t with { Name = t.Name + "이름", Color = "#112233" }).ToArray() };
        var result = Generator.Generate(new("2026-12", changed));
        Assert.Equal(original.Draft!.Snapshot.Seed, result.Draft!.Snapshot.Seed); Assert.Equal(JsonSerializer.Serialize(original.Draft.Cells), JsonSerializer.Serialize(result.Draft.Cells));
    }
}

public class EnginePropertyTests
{
    [Property(MaxTest = 1000)] public bool ObjectiveStateMatchesFullRecalculation(int seed)
    {
        var s = F6().Settings; var source = F6().Roster; var ctx = Context(s); var state = new ObjectiveState(source, ctx); var random = new Prng(seed);
        for (int i = 0; i < 4; i++)
        {
            var before = state.Roster.Cells[random.Next(state.Roster.Cells.Count)]; var after = before with { WorkerId = s.Workers[random.Next(s.Workers.Count)].Id };
            var move = new RosterMove([new(before, after)]); state.Apply(move); var reference = new ObjectiveState(state.Roster, ctx);
            if (state.Value != reference.Value) return false;
            if (state.Metrics.Any(p => p.Value.Sum != reference.Metrics[p.Key].Sum || p.Value.Squares != reference.Metrics[p.Key].Squares || !p.Value.Histogram.SequenceEqual(reference.Metrics[p.Key].Histogram))) return false;
        }
        return true;
    }
    [Property(MaxTest = 500)] public bool QueuePeriodLeaveExceptionInvariants(int seed)
    {
        var random = new Prng(seed); var s = OnlyWeek(Own());
        s = s with { Tracks = [s.Tracks[0] with { PeoplePerDay = random.Next(3) + 1, LeaveTurnPolicy = LeaveTurnPolicy.ReturnFirst }], Rules = [Rule(RuleKind.Unavailable, severity: Severity.Required)],
            Workers = s.Workers.Select(w => w with { EmploymentStart = D(random.Next(8) + 1), EmploymentEnd = D(random.Next(8) + 24), UnavailableDates = new[] { D(random.Next(31) + 1), D(random.Next(31) + 1) }.Distinct().Order().ToArray() }).ToArray(),
            DateExceptions = [new(D(random.Next(31) + 1), DateExceptionKind.Off, [], [])] };
        var r = Generator.Generate(new("2026-12", s, OwnPositions)); if (r.Draft is null) return false;
        var cells = r.Draft.Cells.Where(c => c.State == CellState.Shift).ToArray();
        return !cells.GroupBy(c => (c.Date, c.WorkerId)).Any(g => g.Count() > 1) && cells.All(c => EmploymentPeriod.Contains(s.Workers.First(w => w.Id == c.WorkerId), c.Date) && !s.Workers.First(w => w.Id == c.WorkerId).UnavailableDates.Contains(c.Date))
            && r.Draft.EndPositions.QueueDeferred.Values.All(turns => turns.Select(t => t.WorkerId).Distinct().Count() == turns.Count);
    }
}
