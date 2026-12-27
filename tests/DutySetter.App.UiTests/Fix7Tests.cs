using System.Text;
using System.Text.Json.Nodes;
using System.Windows.Controls;
using DutySetter.App.ViewModels;
using DutySetter.Storage;
using static DutySetter.App.UiTests.Step5Fixtures;
using static DutySetter.App.UiTests.Fix3Tests;
using static DutySetter.App.UiTests.Fix5Tests;

namespace DutySetter.App.UiTests;

public class Fix7Tests
{
    private const string Nov = "2026-11", Dec = "2026-12";
    private const string Draft = "drafts/2026-11.json", Confirmed = "confirmed/2026-11.json";
    private const string Config = "configuration.json", Journal = "maintenance/roster-batch.json";
    private const string Pending = "maintenance/recalculate.json", Preferences = "ui-preferences.json";

    private static byte[] Change(byte[] bytes, Action<JsonNode> change)
    {
        var json = JsonNode.Parse(bytes)!;
        change(json);
        return Encoding.UTF8.GetBytes(json.ToJsonString());
    }

    [Theory]
    [InlineData("broken")]
    [InlineData("empty")]
    [InlineData("newer")]
    [InlineData("missing")]
    [InlineData("invalid-last")]
    [InlineData("invalid-backup")]
    public Task RetryRejectsEntireInvalidJournalBeforeReplacingAnyFile(string kind) => UiThread.Run(async () =>
    {
        var seed = await Session(Boundary(), Starts);
        var root = seed.Root;
        var config = File.ReadAllBytes(Path.Combine(root, Config));
        var valid = Change(config, j => j["settings"]!["workers"]![0]!["name"] = "가상복원");
        var invalid = kind switch
        {
            "empty" => Array.Empty<byte>(),
            "newer" => Change(valid, j => j["settings"]!["schemaVersion"] = 99),
            "missing" => Change(valid, j => j.AsObject().Remove("openingPositions")),
            _ => new byte[] { (byte)'!' }.Concat(valid.Skip(1)).ToArray()
        };
        var before = new Dictionary<string,byte[]?> { [Config] = invalid };
        if (kind.StartsWith("invalid-", StringComparison.Ordinal))
        {
            before[Config] = valid;
            before[kind == "invalid-last" ? Draft : Config + ".bak"] = invalid;
        }
        await new JsonStore(root).SaveAsync(Journal, new { SchemaVersion = 1, Before = before });
        var saved = Files(root);
        var w = new MainWindow(root, false);
        try
        {
            using (File.Open(Path.Combine(root,Journal),FileMode.Open,FileAccess.Read,FileShare.None))
                await w.Session.LoadAsync();
            Assert.True(w.Session.ReadOnly);
            UiThread.Click(w,"SaveSettings");
            for (int i = 0; i < 500 && w.Session.Busy; i++) await Task.Delay(10);
            Assert.False(w.Session.Busy);
            Unchanged(root,saved);
            Assert.True(w.Session.ReadOnly);
            Assert.Contains("복구",w.Session.Message);
            Assert.Contains("보존",w.Session.Message);
        }
        finally { w.Close(); }
    });

    private static async Task FailRefresh(MainWindow w)
    {
        var page = await Show(w);
        using (File.Open(Path.Combine(w.Session.Root,Draft),FileMode.Open,FileAccess.Read,FileShare.None))
        {
            UiThread.Click(w,"GenerateRoster");
            await page.LastOperation;
            Assert.Contains("잠겨",w.Roster.Message);
        }
    }

    [Theory]
    [InlineData("copy")]
    [InlineData("yearMonth")]
    [InlineData("cell-month")]
    [InlineData("cells")]
    [InlineData("cell")]
    [InlineData("workers")]
    [InlineData("worker")]
    [InlineData("rules")]
    [InlineData("rule")]
    [InlineData("output")]
    [InlineData("positions")]
    public Task InvalidDraftCannotReachEvaluationOrConfirmation(string kind) => UiThread.Run(async () =>
    {
        var w = await Window(Boundary(), Starts);
        try
        {
            var vm = w.Roster;
            await Create(vm,Starts,Dec);
            await Create(vm,Starts,Nov);
            await FailRefresh(w);
            var root = w.Session.Root;
            var file = Path.Combine(root,Draft);
            var bytes = kind == "copy" ? File.ReadAllBytes(Path.Combine(root,"drafts/2026-12.json")) :
                Change(File.ReadAllBytes(file), j =>
                {
                    var s = j["snapshot"]!["settings"]!;
                    switch (kind)
                    {
                        case "yearMonth": j["yearMonth"] = Dec; break;
                        case "cell-month": j["cells"]![0]!["date"] = "2026-12-01"; break;
                        case "cells": j.AsObject().Remove("cells"); break;
                        case "cell": j["cells"]![0] = null; break;
                        case "worker": s["workers"]![0] = null; break;
                        case "rule": s["rules"]![0] = null; break;
                        case "output": j.AsObject().Remove("output"); break;
                        case "positions": j["endPositions"]!["queueDeferred"] = null; break;
                        default: s[kind] = null; break;
                    }
                });
            File.WriteAllBytes(file,bytes);
            var saved = Files(root);
            Assert.True(await vm.OpenMonthAsync(Dec));
            Assert.False(await vm.OpenMonthAsync(Nov));
            Assert.Contains("보존",vm.Message);
            Assert.DoesNotContain("Value cannot",vm.Message);
            Assert.False(UiThread.Find<Button>(w,"ConfirmRoster").IsEnabled);
            Assert.False(await vm.ConfirmAsync());
            Assert.False(await vm.GenerateAsync(true,Starts));
            Assert.True(UiThread.Find<Button>(w,"NextMonth").IsEnabled);
            Assert.True(await vm.OpenMonthAsync(Dec));
            Assert.False(vm.ReadOnly);
            Unchanged(root,saved);
        }
        finally { w.Close(); }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task OldMismatchedConfirmationCannotPoisonOtherMonths(bool pending) => UiThread.Run(async () =>
    {
        var s = await Session(Boundary(),Starts);
        var vm = new RosterViewModel(s){Confirm=_=>true};
        await Create(vm,Starts,Nov);
        Assert.True(await vm.ConfirmAsync());
        await Create(vm,Starts,Dec);
        Assert.True(await vm.ConfirmAsync());
        var path = Path.Combine(s.Root,Confirmed);
        var bad = Change(File.ReadAllBytes(path),j=>j["yearMonth"]=Dec);
        File.WriteAllBytes(path,bad);
        if(pending) await new JsonStore(s.Root).SaveAsync(Pending,new {SchemaVersion=1,FromMonth=Nov});
        foreach(var month in new[]{Dec,"2027-01"})
        {
            var other = new RosterViewModel(s);
            Assert.True(await other.OpenMonthAsync(month),other.Message);
            Assert.Single(other.History);
            Assert.Equal(Dec,other.History.Single().YearMonth);
            Assert.Contains(Nov,other.Message);
            Assert.Contains("보존",other.Message);
        }
        var fresh = new RosterViewModel(s);
        Assert.False(await fresh.OpenMonthAsync(Nov));
        Assert.Equal(bad,File.ReadAllBytes(path));
        Assert.False(File.Exists(Path.Combine(s.Root,Pending)));
    });

    [Theory]
    [InlineData(99,"confirm")]
    [InlineData(0,"delete")]
    [InlineData(1,"nested")]
    public Task VersionCheckIsIdenticalForAllDraftConsumers(int version,string action) => UiThread.Run(async () =>
    {
        var w=await Window(Boundary(),Starts);
        try
        {
            var vm=w.Roster;
            await Create(vm,Starts,Nov);
            await FailRefresh(w);
            var path=Path.Combine(w.Session.Root,Draft);
            File.WriteAllBytes(path,Change(File.ReadAllBytes(path),j=>{
                j["schemaVersion"]=version;
                if(action=="nested")j["snapshot"]!["settings"]!["schemaVersion"]=99;
            }));
            var saved=Files(w.Session.Root);
            var output = vm.Draft!.Output with { Title = "가상제목" };
            if(action=="delete") Assert.False(await vm.DeleteMonthAsync(_=>Task.FromResult(true)));
            else if(action=="confirm") Assert.False(await vm.ConfirmAsync());
            else Assert.False(await vm.OpenMonthAsync(Nov));
            Assert.False(await vm.SaveOutputAsync(output));
            Assert.Null((await new JsonStore(w.Session.Root).LoadAsync<DraftRoster>(Draft)).Value);
            Unchanged(w.Session.Root,saved);
        }
        finally {w.Close();}
    });

    [Theory]
    [InlineData("type")]
    [InlineData("missing")]
    public Task PreferencesAreValidatedAgainAfterReadLock(string kind) => UiThread.Run(async () =>
    {
        var seed=await Session(Boundary(),Starts);
        Assert.True(await seed.SaveHideRetiredWorkersAsync(false));
        var path=Path.Combine(seed.Root,Preferences);
        var s=new SettingsViewModel(seed.Root);
        using(File.Open(path,FileMode.Open,FileAccess.Read,FileShare.None))await s.LoadAsync();
        File.WriteAllBytes(path,Change(File.ReadAllBytes(path),j=>{
            if(kind=="missing") j.AsObject().Remove("hideRetiredWorkers");
            else j["hideRetiredWorkers"]="true";
        }));
        var saved=Files(seed.Root);
        Assert.False(await s.SaveHideRetiredWorkersAsync(true));
        Assert.False(s.HideRetiredWorkers);
        Unchanged(seed.Root,saved);
    });
}
