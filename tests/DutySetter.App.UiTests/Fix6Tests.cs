using System.Windows.Controls;
using DutySetter.App.Simple;
using DutySetter.App.ViewModels;
using DutySetter.Storage;
using static DutySetter.App.UiTests.Step5Fixtures;
using static DutySetter.App.UiTests.Fix3Tests;
using static DutySetter.App.UiTests.Fix5Tests;

namespace DutySetter.App.UiTests;

public class Fix6Tests
{
    private const string Month = "2026-11";
    private const string Draft = "drafts/2026-11.json";
    private const string Confirmed = "confirmed/2026-11.json";

    private static async Task FailRefresh(MainWindow w, SimpleRosterPage page, string relative)
    {
        var vm = w.Roster;
        var original = Files(w.Session.Root);
        using (File.Open(Path.Combine(w.Session.Root, relative), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            UiThread.Click(w, "GenerateRoster");
            await page.LastOperation;
            Assert.Contains("잠겨", vm.Message);
            Assert.False(vm.ReadOnly);
            Assert.False(vm.Busy);
        }
        Unchanged(w.Session.Root, original);
        Assert.Equal(Month, vm.YearMonth);
        Assert.Equal(I("A"), Assert.Single(vm.Draft!.Cells).WorkerId);
    }

    [Theory]
    [InlineData("cell")]
    [InlineData("lock")]
    [InlineData("draft-output")]
    [InlineData("confirmed-output")]
    [InlineData("apply")]
    [InlineData("delete-draft")]
    [InlineData("delete-confirmed")]
    [InlineData("unconfirm")]
    [InlineData("confirm")]
    public Task SameScreenCanSaveImmediatelyAfterSourceUnlocks(string action) => UiThread.Run(async () =>
    {
        var w = await Window(Boundary(), Starts);
        try
        {
            var vm = w.Roster;
            await Create(vm, Starts, Month);
            var confirmed = action is "confirmed-output" or "delete-confirmed" or "unconfirm";
            if (confirmed) Assert.True(await vm.ConfirmAsync());
            var page = await Show(w);
            await FailRefresh(w, page, confirmed ? Confirmed : Draft);
            var cell = Assert.Single(vm.Draft!.Cells);
            Assert.Equal(new DateOnly(2026, 11, 30), cell.Date);
            var store = new JsonStore(w.Session.Root);
            switch (action)
            {
                case "cell":
                case "lock":
                    UiThread.Click(w, $"2026-11-30_{cell.WorkerId}_{cell.ShiftTypeId}");
                    if (action == "cell")
                        UiThread.Find<ComboBox>(w, "EditWorker").SelectedValue = I("D");
                    UiThread.Click(w, action == "cell" ? "ApplyCell" : "LockDateSeat");
                    await page.LastOperation;
                    var updated = Assert.Single(vm.Draft!.Cells);
                    Assert.True(action == "cell" ? updated.WorkerId == I("D") : updated.IsDateLocked, vm.Message);
                    Assert.Equal(updated, Assert.Single((await store.LoadAsync<DraftRoster>(Draft)).Value!.Cells));
                    break;
                case "draft-output":
                case "confirmed-output":
                    foreach (var title in new[] { "가상 첫 제목", "가상 둘째 제목" })
                    {
                        Assert.True(await vm.SaveOutputAsync(vm.Draft!.Output with { Title = title }), vm.Message);
                        var saved = confirmed ? (await store.LoadAsync<ConfirmedRoster>(Confirmed)).Value!.Output
                            : (await store.LoadAsync<DraftRoster>(Draft)).Value!.Output;
                        Assert.Equal(title, saved.Title);
                    }
                    break;
                case "apply":
                    Assert.True(await vm.ApplyCurrentSettingsAsync(), vm.Message);
                    break;
                case "delete-draft":
                case "delete-confirmed":
                    Assert.True(await vm.DeleteMonthAsync(_ => Task.FromResult(true)), vm.Message);
                    Assert.True(await vm.UndoDeletionAsync(), vm.Message);
                    Assert.Equal(confirmed, vm.Confirmed is not null);
                    Assert.Equal(cell, Assert.Single(vm.Draft!.Cells));
                    break;
                case "unconfirm":
                    Assert.True(await vm.UnconfirmAsync(), vm.Message);
                    Assert.Null(vm.Confirmed);
                    break;
                case "confirm":
                    Assert.True(await vm.ConfirmAsync(), vm.Message);
                    Assert.NotNull(vm.Confirmed);
                    break;
            }
            Assert.Equal(Month, vm.YearMonth);
            Assert.Same(page, ((ContentControl)w.FindName("PageHost")).Content);
            Assert.False(store.HasPendingBatch);
        }
        finally { w.Close(); }
    });

    [Theory]
    [InlineData(false, "edited")]
    [InlineData(true, "edited")]
    [InlineData(false, "broken")]
    [InlineData(true, "broken")]
    [InlineData(false, "newer")]
    [InlineData(true, "newer")]
    public Task UnlockDoesNotAuthorizeOverwritingChangedOrUnsafeData(bool confirmed, string change) => UiThread.Run(async () =>
    {
        var w = await Window(Boundary(), Starts);
        try
        {
            var vm = w.Roster;
            await Create(vm, Starts, Month);
            if (confirmed) Assert.True(await vm.ConfirmAsync());
            var name = confirmed ? Confirmed : Draft;
            var page = await Show(w);
            await FailRefresh(w, page, name);
            if (change == "edited")
            {
                var other = await Fix4Tests.Second(w.Session);
                Assert.True(await other.OpenMonthAsync(Month));
                Assert.True(await other.SaveOutputAsync(other.Draft!.Output with { Title = "가상 새 제목" }));
            }
            else
            {
                var path = Path.Combine(w.Session.Root, name);
                if (change == "broken") File.WriteAllText(path, "{");
                else
                {
                    var json = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllBytes(path))!;
                    json["snapshot"]!["settings"]!["schemaVersion"] = 99;
                    File.WriteAllText(path, json.ToJsonString());
                }
            }
            var saved = Files(w.Session.Root);
            Assert.False(await vm.SaveOutputAsync(vm.Draft!.Output with { Title = "이전 제목" }));
            if (change == "edited") Assert.Contains("다른 창", vm.Message);
            Assert.False(await vm.DeleteMonthAsync(_ => Task.FromResult(true)));
            Unchanged(w.Session.Root, saved);
        }
        finally { w.Close(); }
    });

    [Fact]
    public Task LockedDisplayPreferencesDoNotBlockLaterSave() => UiThread.Run(async () =>
    {
        var first = await Session(Boundary(), Starts);
        Assert.True(await first.SaveHideRetiredWorkersAsync(false));
        var second = new SettingsViewModel(first.Root);
        using (File.Open(Path.Combine(first.Root, "ui-preferences.json"), FileMode.Open, FileAccess.Read, FileShare.None))
            await second.LoadAsync();
        Assert.False(second.ReadOnly);
        Assert.True(await second.SaveHideRetiredWorkersAsync(true), second.Message);
        var check = new SettingsViewModel(first.Root);
        await check.LoadAsync();
        Assert.True(check.HideRetiredWorkers);
    });

    [Theory]
    [InlineData("configuration.json")]
    [InlineData("maintenance/roster-batch.lock")]
    [InlineData("maintenance/roster-batch.json")]
    public Task LockedConfigurationRequiresSuccessfulReloadBeforeEditing(string source) => UiThread.Run(async () =>
    {
        var seed = await Session(Boundary(), Starts);
        if (source.EndsWith("roster-batch.json", StringComparison.Ordinal))
            await new JsonStore(seed.Root).SaveAsync(source, new { SchemaVersion = 1, Before = new Dictionary<string, byte[]?>() });
        var original = Files(seed.Root);
        var w = new MainWindow(seed.Root, false);
        try
        {
            var button = UiThread.Find<Button>(w, "SaveSettings");
            using (File.Open(Path.Combine(seed.Root, source), FileMode.Open, FileAccess.Read, FileShare.None))
            {
                await w.Session.LoadAsync();
                Assert.True(w.Session.ReadOnly);
                Assert.False(await w.Session.SaveAsync());
                Assert.True(button.IsEnabled);
                Assert.Contains("다시 불러오기", button.Content.ToString());
            }
            UiThread.Click(w, "SaveSettings");
            for (int i = 0; i < 300 && w.Session.Busy; i++) await Task.Delay(10);
            Assert.False(w.Session.ReadOnly);
            Assert.Equal(6, w.Session.Current.Workers.Count);
            Assert.Equal("가상A", w.Session.Current.Workers[0].Name);
            original.Remove(Path.Combine("maintenance", "roster-batch.json"));
            Unchanged(seed.Root, original);
            Assert.True(await w.Session.SaveAsync(), w.Session.Message);
        }
        finally { w.Close(); }
    });
}
