using System.Text.Json;
using DutySetter.Storage;
using DutySetter.Storage.Migrations;

namespace DutySetter.Storage.Tests;

public class WeekdayCompatibilityTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FilesWithoutShiftLimitsLoadAsAllShiftsAndEmptySelectionStaysDistinct(bool hasWeekdays)
    {
        var path=Path.Combine(Path.GetTempPath(),"가상-가능근무",Guid.NewGuid().ToString("N"));
        var store=new JsonStore(path);
        var s=Own();
        if(hasWeekdays)s=s with {Workers=s.Workers.Select(w=>w with {AvailableDays=[DayOfWeek.Monday]}).ToArray()};
        await store.SaveAsync("configuration.json",s);
        var bytes=await File.ReadAllBytesAsync(Path.Combine(path,"configuration.json"));
        using var json=JsonDocument.Parse(bytes);
        Assert.False(json.RootElement.GetProperty("workers")[0].TryGetProperty("availableShiftTypeIds",out _));
        var previous=(await store.LoadAsync<Settings>("configuration.json")).Value!;
        Assert.All(previous.ShiftTypes,shift=>Assert.True(previous.Workers[0].CanWorkShift(shift.Id)));
        var restricted=previous.Workers.Select((w,i)=>i==0?w with {AvailableShiftTypeIds=[I("saturday")]}:
            i==1?w with {AvailableShiftTypeIds=[]}:w).ToArray();
        await store.SaveAsync("configuration.json",previous with {Workers=restricted});
        var reopened=(await new JsonStore(path).LoadAsync<Settings>("configuration.json")).Value!;
        Assert.Equal(new[]{I("saturday")},reopened.Workers[0].AvailableShiftTypeIds);
        Assert.Empty(reopened.Workers[1].AvailableShiftTypeIds!);
        Assert.Null(reopened.Workers[2].AvailableShiftTypeIds);
        Assert.Equal(previous.Workers[0].AvailableDays,reopened.Workers[0].AvailableDays);
        Assert.Equal(bytes,await File.ReadAllBytesAsync(Path.Combine(path,"configuration.json.bak")));
    }

    [Fact]
    public async Task LegacySchemaLoadsDefaultsAndTheAdditiveFieldsRoundTrip()
    {
        var path = Path.Combine(Path.GetTempPath(), "근무표-요일", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        var file = Path.Combine(path, "configuration.json");
        var oldSettings = Own();
        await File.WriteAllTextAsync(file, JsonSerializer.Serialize(oldSettings, JsonStore.Options));
        var bytes = await File.ReadAllBytesAsync(file);
        using var legacy = JsonDocument.Parse(bytes);
        Assert.Equal(1, SchemaMigrator.Version(legacy.RootElement));
        Assert.False(legacy.RootElement.GetProperty("workers")[0].TryGetProperty("availableDays", out _));
        Assert.False(legacy.RootElement.TryGetProperty("ignoreStatutoryHolidays", out _));
        var store = new JsonStore(path);
        var prior = (await store.LoadAsync<Settings>("configuration.json")).Value!;
        Assert.Null(prior.Workers[0].AvailableDays);
        Assert.All(Enum.GetValues<DayOfWeek>(), day => Assert.True(prior.Workers[0].CanWorkOn(day)));
        Assert.False(prior.IgnoreStatutoryHolidays);
        Assert.Equal(bytes, await File.ReadAllBytesAsync(file));

        var changed = prior with
        {
            IgnoreStatutoryHolidays = true,
            Workers = prior.Workers.Select((w,i)=>i==0?w with {AvailableDays=[DayOfWeek.Tuesday,DayOfWeek.Thursday]}:w).ToArray(),
            Rules = prior.Rules.Append(new("고정-가상",RuleKind.FixedWeekday,true,Severity.Required,
                new FixedWeekdayParams(I("A"),[DayOfWeek.Thursday],I("week")))).ToArray()
        };
        await store.SaveAsync("configuration.json", changed);
        var reopened = (await new JsonStore(path).LoadAsync<Settings>("configuration.json")).Value!;
        Assert.True(reopened.IgnoreStatutoryHolidays);
        Assert.Equal(new[]{DayOfWeek.Tuesday,DayOfWeek.Thursday},reopened.Workers[0].AvailableDays);
        var fixedDays = Assert.IsType<FixedWeekdayParams>(reopened.Rules.Single(r=>r.Kind==RuleKind.FixedWeekday).Params);
        Assert.Equal(I("A"),fixedDays.WorkerId);
        Assert.Equal(new[]{DayOfWeek.Thursday},fixedDays.Days);
        Assert.Equal(bytes,await File.ReadAllBytesAsync(file+".bak"));
    }
}
