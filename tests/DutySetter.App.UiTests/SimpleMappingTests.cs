using DutySetter.App.Simple;
using DutySetter.Domain.Defaults;
using DutySetter.Domain.Validation;
using DutySetter.Engine;
using DutySetter.Engine.Ports;
using DutySetter.Domain.Rules;
namespace DutySetter.App.UiTests;
public class SimpleMappingTests
{
    [Theory][InlineData(false)][InlineData(true)]
    public void MethodsUseExistingSchemaAndFixedDefaults(bool automatic)
    {
        var s=Basic(6);var cards=new[]{SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Three),SimpleSettingsMapper.Preset(SimpleDay.Saturday,ShiftPreset.Two),SimpleSettingsMapper.Preset(SimpleDay.Holiday,ShiftPreset.None)};
        var result=SimpleSettingsMapper.Write(s,EmptyPositions,cards,new(true,true,true),automatic);Assert.Empty(SettingsValidator.ValidateStored(result.Settings));Assert.Empty(SettingsValidator.ValidatePositions(result.Settings,result.Positions));Assert.Equal(1,result.Settings.SchemaVersion);Assert.Equal(5,result.Settings.Tracks.Count);Assert.Equal(automatic?ScheduleMode.Fairness:ScheduleMode.Sequential,result.Settings.Mode);Assert.Equal(CarryMode.Equalize,result.Settings.Carry);Assert.All(result.Settings.Tracks,t=>{Assert.Equal(TrackForm.Queue,t.Form);Assert.Equal(LeaveTurnPolicy.LoseTurn,t.LeaveTurnPolicy);Assert.Equal(s.Workers.Select(w=>w.Id),t.QueueWorkerIds);});Assert.All(result.Settings.Rules.Where(r=>r.Params is RestAfterShiftParams),r=>Assert.Equal(Severity.Required,r.Severity));
    }
    [Fact] public void DutyIs24HoursAndZeroWorkersPreservePresetDemandsUntilNamesAdded()
    {
        var cards=Enum.GetValues<SimpleDay>().Select(d=>SimpleSettingsMapper.Preset(d,ShiftPreset.Duty)).ToArray();cards[0]=cards[0] with {Shifts=[cards[0].Shifts[0] with {Count=3}]};
        var mapped=SimpleSettingsMapper.Write(DefaultSettings.Create(),EmptyPositions,cards,new(false,false,false),true);Assert.Empty(SettingsValidator.ValidateStored(mapped.Settings));Assert.All(mapped.Settings.ShiftTypes,t=>Assert.Equal(24,t.Hours));Assert.Equal(3,SimpleSettingsMapper.Read(mapped.Settings)[0].Shifts[0].Count);
        var added=SimpleSettingsMapper.Workers(mapped.Settings,mapped.Positions,Basic(6).Workers);Assert.Equal(3,added.Settings.Tracks[0].PeoplePerDay);Assert.Empty(SettingsValidator.ValidatePositions(added.Settings,added.Positions));
    }
    [Fact] public void StrictOrderLeavesNightRestGapWithoutReplacingWithAnotherWorker()
    {
        var cards=new[]{SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Three),SimpleSettingsMapper.Preset(SimpleDay.Saturday,ShiftPreset.None),SimpleSettingsMapper.Preset(SimpleDay.Holiday,ShiftPreset.None)};
        var mapped=SimpleSettingsMapper.Write(Basic(6),EmptyPositions,cards,new(true,false,false),false);
        var result=SimpleGenerationPolicy.Generate(new("2026-12",mapped.Settings,mapped.Positions,Seed:42),null,default);
        Assert.NotNull(result.Draft);Assert.Contains(result.Draft.Cells,c=>c.State==CellState.Unfilled);Assert.DoesNotContain(result.Evaluation!.Violations,v=>v.Kind==RuleKind.ShiftSpecific);
        Assert.Contains(result.Draft.Cells,c=>c.Date==D(1)&&c.WorkerId==mapped.Settings.Workers[0].Id&&c.ShiftTypeId=="51a00000-0000-0000-0000-000000000000");
        Assert.Contains(result.Draft.Cells,c=>c.Date==D(2)&&c.State==CellState.Unfilled&&c.ShiftTypeId=="51a00001-0000-0000-0000-000000000000");
    }
    [Fact] public void AutomaticModeAdjustsConflictsWithUnchangedEngine()
    {
        var cards=new[]{SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Three),SimpleSettingsMapper.Preset(SimpleDay.Saturday,ShiftPreset.None),SimpleSettingsMapper.Preset(SimpleDay.Holiday,ShiftPreset.None)};
        var mapped=SimpleSettingsMapper.Write(Basic(6),EmptyPositions,cards,new(true,true,true),true);
        var result=SimpleGenerationPolicy.Generate(new("2026-12",mapped.Settings,mapped.Positions,Seed:42,Budget:new(20000,1000,1000)),null,default);
        Assert.NotNull(result.Draft);Assert.DoesNotContain(result.Draft.Cells,c=>c.State==CellState.Unfilled);Assert.DoesNotContain(result.Evaluation!.Violations,v=>v.Severity==Severity.Required);Assert.Equal(ScheduleMode.Fairness,result.Draft.Snapshot.Settings.Mode);
    }
    [Fact] public void CancelDoesNotReturnAReplacementDraft()
    {using var c=new CancellationTokenSource();c.Cancel();var mapped=SimpleSettingsMapper.Write(Basic(6),EmptyPositions,Enum.GetValues<SimpleDay>().Select(d=>SimpleSettingsMapper.Preset(d,ShiftPreset.Three)).ToArray(),new(true,true,true),true);var result=SimpleGenerationPolicy.Generate(new("2026-12",mapped.Settings,mapped.Positions),null,c.Token);Assert.Equal(GenerationStatus.CANCELLED,result.Status);Assert.Null(result.Draft);}
}
