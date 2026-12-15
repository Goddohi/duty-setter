using DutySetter.App.Simple;
namespace DutySetter.App.UiTests;
public class SimpleIdentityTests
{
    [Theory][InlineData(false)][InlineData(true)]
    public void TwoToThreeKeepsNightIdentityAndItsException(bool legacy)
    {
        var mapped=SimpleSettingsMapper.Write(Basic(6),EmptyPositions,[SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Two)],new(false,false,false));
        var s=mapped.Settings;
        const string legacyNight="a1000000-0000-0000-0000-000000000002";
        const string legacyTrack="a2000000-0000-0000-0000-000000000002";
        const string simpleNight="51a00001-0000-0000-0000-000000000000";
        string night=legacy?legacyNight:simpleNight, track=legacy?legacyTrack:simpleNight;
        if(legacy)s=s with {ShiftTypes=s.ShiftTypes.Select(t=>t.ShortLabel=="야"?t with {Id=legacyNight,ShortLabel="N"}:t).ToArray(),Tracks=s.Tracks.Select(t=>t.QueueShiftTypeId==simpleNight?t with {Id=legacyTrack,QueueShiftTypeId=legacyNight}:t).ToArray()};
        s=s with {DateExceptions=[new(D(2),DateExceptionKind.Work,[track],[new(track,night,0)])]};
        var result=SimpleSettingsMapper.Write(s,EmptyPositions,[SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Three)],new(false,false,false));
        Assert.Equal(night,Assert.Single(result.Settings.ShiftTypes,t=>t.ShortLabel=="야").Id);
        Assert.Equal(track,Assert.Single(result.Settings.Tracks,t=>t.QueueShiftTypeId==night).Id);
        Assert.NotEqual(night,Assert.Single(result.Settings.ShiftTypes,t=>t.ShortLabel=="저").Id);
        var exception=Assert.Single(result.Settings.DateExceptions);Assert.Equal(track,Assert.Single(exception.TrackIds));
        Assert.Equal(new DayDemand(track,night,0),Assert.Single(exception.Demand));
        var back=SimpleSettingsMapper.Write(result.Settings,result.Positions,[SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Two)],new(false,false,false));
        Assert.Equal(night,Assert.Single(back.Settings.ShiftTypes,t=>t.ShortLabel=="야").Id);Assert.Equal(new DayDemand(track,night,0),Assert.Single(Assert.Single(back.Settings.DateExceptions).Demand));
    }
    [Fact] public void PresetsWithoutWorkersRetainRoleCountsAfterTwoToThree()
    {
        var two=SimpleSettingsMapper.Write(Basic(0),EmptyPositions,[SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Two)],new(false,false,false));
        var three=SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Three);
        three=three with {Shifts=[three.Shifts[0],three.Shifts[1] with {Count=2},three.Shifts[2] with {Count=3}]};
        var mapped=SimpleSettingsMapper.Write(two.Settings,two.Positions,[three],new(false,false,false));
        var read=SimpleSettingsMapper.Read(mapped.Settings)[0];Assert.Equal(new[]{"주간","저녁","야간"},read.Shifts.Select(s=>s.Name));Assert.Equal(new[]{1,2,3},read.Shifts.Select(s=>s.Count));
    }
    [Fact] public void LegacyNamesRemainFixedAcrossRepeatedSaves()
    {
        var m=SimpleSettingsMapper.Write(Basic(6),EmptyPositions,[SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Duty)],new(false,false,false));
        const string id="b1000000-0000-0000-0000-000000000001";
        var s=m.Settings with {ShiftTypes=[m.Settings.ShiftTypes[0] with {Id=id,Name="평일 평일 당직"}],Tracks=[m.Settings.Tracks[0] with {QueueShiftTypeId=id}]};
        for(int i=0;i<5;i++)
        {
            Assert.Equal("당직",Assert.Single(SimpleSettingsMapper.Read(s)[0].Shifts).Name);
            s=SimpleSettingsMapper.Write(s,EmptyPositions,SimpleSettingsMapper.Read(s),new(false,false,false)).Settings;
            Assert.Equal("평일 당직",Assert.Single(s.ShiftTypes).Name);
            Assert.Equal(id,Assert.Single(s.ShiftTypes).Id);
        }
    }
}

