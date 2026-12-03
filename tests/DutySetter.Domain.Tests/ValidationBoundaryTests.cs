namespace DutySetter.Domain.Tests;

public class ValidationBoundaryTests
{
    public static IEnumerable<object[]> InvalidStoredSettings()
    {
        var s=Own();var t=s.Tracks[0];
        yield return [s with{Workers=[Worker("A") with{Id="bad"}]}];
        yield return [s with{Workers=[Worker("A"),Worker("A")]}];
        yield return [s with{Workers=[Worker("A") with{Name="line\nbreak"}]}];
        yield return [s with{ShiftTypes=[Shift("morning") with{Color="transparent"}]}];
        yield return [s with{ShiftTypes=[Shift("morning") with{Start=new TimeOnly(8,0,1)}]}];
        yield return [s with{ShiftTypes=[Shift("morning"),Shift("second") with{Name=" morning "}]}];
        yield return [s with{DayClasses=[]}];
        yield return [s with{MaxShiftsPerDay=1}]; yield return [s with{MaxShiftsPerDay=11}];
        yield return [s with{Tracks=[t with{DayClasses=[]}]}];
        yield return [s with{Tracks=[t with{DayClasses=[DayClass.Weekday,DayClass.Weekday]}]}];
        yield return [s with{Tracks=[t with{QueueShiftTypeId=null}]}];
        yield return [s with{Tracks=Enumerable.Range(0,31).Select(i=>t with{Id=I("track"+i)}).ToArray(),AllowMultipleShiftsPerDay=true}];
        foreach(var p in new RuleParams[]{new MaxConsecutiveParams(0),new MaxConsecutiveParams(367),new ShiftMaxConsecutiveParams(I("weekday"),0),new RestAfterShiftParams(I("weekday"),367),new MinRestParams(-1),new MinRestParams(10081),new DayBalanceParams(-1),new AllowedWorkersParams(I("weekday"),[I("missing")])})
        {
            var kind=p switch{MaxConsecutiveParams=>RuleKind.MaxConsecutiveWork,MinRestParams=>RuleKind.MinRestHours,DayBalanceParams=>RuleKind.DayBalance,_=>RuleKind.ShiftSpecific};
            yield return [s with{Rules=[Rule(kind,p)]}];
        }
        yield return [s with{Rules=[Rule(RuleKind.DailyStaffing,new DailyStaffingParams([new(DayClass.Weekday,null,I("missing"),31)]))]}];
        yield return [s with{Fairness=s.Fairness with{Total=new(true,-1)}}];
        yield return [s with{Fairness=s.Fairness with{Hours=new(true,1440000001L)}}];
        yield return [s with{DateExceptions=[new(D(1),DateExceptionKind.Work,[],[])]}];
        yield return [s with{DateExceptions=[new(D(1),DateExceptionKind.Work,[I("missing")],[])]}];
        yield return [s with{DateExceptions=[new(D(1),DateExceptionKind.Work,[t.Id],[new(t.Id,I("weekday"),31)])]}];
        yield return [s with{DateExceptions=[new(D(1),DateExceptionKind.Work,[t.Id],[new(t.Id,I("saturday"),2)])]}];
        yield return [s with{DateExceptions=[new(D(1),DateExceptionKind.Off,[],[]),new(D(1),DateExceptionKind.Off,[],[])]}];
        var pattern=Pattern();var pt=pattern.Tracks[0];
        yield return [pattern with{Tracks=[pt with{Steps=[new(I("missing"),1)]}]}];
        yield return [pattern with{Tracks=[pt with{Steps=[new(I("morning"),367)]}]}];
        yield return [pattern with{Tracks=[pt with{Steps=Enumerable.Range(0,12).Select(i=>new PatternStep(i%2==0?I("morning"):null,366)).ToArray()}]}];
    }
    [Theory] [MemberData(nameof(InvalidStoredSettings))]
    public void InvalidBoundariesHaveFieldPathsAndDoNotRewriteInput(Settings settings)
    {
        var before=System.Text.Json.JsonSerializer.Serialize(settings);var issues=SettingsValidator.ValidateStored(settings);
        Assert.NotEmpty(issues);Assert.All(issues,i=>Assert.False(string.IsNullOrWhiteSpace(i.FieldPath)));Assert.Equal(before,System.Text.Json.JsonSerializer.Serialize(settings));
    }
    [Theory] [InlineData("1999-12")] [InlineData("2100-01")] [InlineData("2026-13")] [InlineData("bad")]
    public void InvalidGenerationMonth(string month)=>Assert.Contains(SettingsValidator.ValidateForGeneration(Own(),month),i=>i.FieldPath=="YearMonth");
    [Fact] public void T07_ZeroDemandIsStoppedNotMissingTrack()
    {
        var s=Own() with{DateExceptions=[new(D(9),DateExceptionKind.Work,[I("week")],[new(I("week"),I("weekday"),0)])]};Assert.Empty(SettingsValidator.ValidateForGeneration(s,"2026-12"));
    }
    [Fact] public void T01_ValidPositionsAndInvalidPatternDay()
    {
        Assert.Empty(SettingsValidator.ValidatePositions(Pattern(),PatternPositions));
        Assert.NotEmpty(SettingsValidator.ValidatePositions(Pattern(),EmptyPositions));
        var own=Own();var pos=EmptyPositions with{QueueNext=own.Tracks.ToDictionary(t=>t.Id,t=>t.QueueWorkerIds[0])}; Assert.Empty(SettingsValidator.ValidatePositions(own,pos));
    }
    [Fact] public void NormalizerPreservesOrderAndDeduplicatesSets()
    {
        var s=Own();s=s with{Workers=s.Workers.Select(w=>w with{Name=" "+w.Name+" ",UnavailableDates=[D(3),D(2),D(3)]}).ToArray(),DateExceptions=[new(D(9),DateExceptionKind.Work,[I("week"),I("week")],[new(I("week"),I("weekday"),2)])]};
        var normalized=SettingsNormalizer.Normalize(s);Assert.Equal(s.Workers.Select(w=>w.Id),normalized.Workers.Select(w=>w.Id));Assert.Equal(new[]{D(2),D(3)},normalized.Workers[0].UnavailableDates);
        Assert.Single(normalized.DateExceptions[0].TrackIds);Assert.Equal("A",normalized.Workers[0].Name);
    }
}
