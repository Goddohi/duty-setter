using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using DutySetter.App;
using DutySetter.App.Simple;
using DutySetter.App.ViewModels;
using DutySetter.Storage;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class RosterOrderRegressionTests
{
    [Fact]
    public void NewlyAddedDatedWorkerUsesTheirDisplayPositionOnEveryQueue()
    {
        var original = Own();
        var dated = original.Workers.Single(w => w.Id == I("C")) with
        {
            EmploymentStart = new(2033, 4, 5), EmploymentEnd = new(2033, 4, 24)
        };
        var before = original with
        {
            Workers = original.Workers.Where(w => w.Id != I("C")).ToArray(),
            Tracks =
            [
                original.Tracks[0] with { QueueWorkerIds = [I("A"), I("B"), I("D"), I("E")] },
                original.Tracks[1] with { QueueWorkerIds = [I("B"), I("D")] }
            ]
        };
        var updated = SimpleSettingsMapper.Workers(before, OwnPositions, before.Workers.Append(dated).ToArray());
        Assert.Equal([I("A"), I("B"), I("C"), I("D"), I("E")], updated.Settings.Tracks[0].QueueWorkerIds);
        Assert.Equal([I("B"), I("C"), I("D")], updated.Settings.Tracks[1].QueueWorkerIds);
        Assert.Equal(I("A"), updated.Positions.QueueNext[I("week")]);
        Assert.Equal(I("D"), updated.Positions.QueueNext[I("sat")]);
    }

    [Fact]
    public Task SavingLegacyFileWithoutEditingRepairsFullAndPartialQueuesAndFlagsItsOldDraft() => UiThread.Run(async () =>
    {
        var original = Own();
        var legacy = original with
        {
            Workers = original.Workers.Select(w => w.Id == I("C") ? w with
            {
                EmploymentStart = new(2026, 12, 1), EmploymentEnd = new(2026, 12, 23)
            } : w).ToArray(),
            Tracks =
            [
                original.Tracks[0] with { QueueWorkerIds = [I("A"), I("B"), I("D"), I("E"), I("C")] },
                original.Tracks[1] with { QueueWorkerIds = [I("B"), I("D"), I("C")] }
            ],
            Rules = [Rule(RuleKind.WorkRelation, new WorkRelationParams(RelationKind.Together, I("B"), I("C"), null, null) { SharedSlot = true }, Severity.Required)]
        };
        var opening = OwnPositions with
        {
            QueueNext = new Dictionary<string, string> { [I("week")] = I("E"), [I("sat")] = I("C") }
        };
        var seed = await Session(legacy, opening);
        var w = new MainWindow(seed.Root, false);
        try
        {
            await w.Session.LoadAsync();
            w.Navigate("Workers");
            Assert.False(w.Session.Dirty);
            await Create(w.Roster, opening);
            UiThread.Click(w, "SaveSettings");
            while (w.Session.Busy) await Task.Delay(10);
            Assert.StartsWith("저장했습니다.", w.Session.Message);

            var reload = new SettingsViewModel(seed.Root);
            await reload.LoadAsync();
            Assert.Equal([I("A"), I("B"), I("C"), I("D"), I("E")], reload.Current.Tracks[0].QueueWorkerIds);
            Assert.Equal([I("B"), I("C"), I("D")], reload.Current.Tracks[1].QueueWorkerIds);
            Assert.Equal(I("E"), reload.Positions.QueueNext[I("week")]);
            Assert.Equal(I("C"), reload.Positions.QueueNext[I("sat")]);
            var pair = Assert.IsType<WorkRelationParams>(Assert.Single(reload.Current.Rules).Params);
            Assert.True(pair.SharedSlot);
            Assert.Equal((I("B"), I("C")), (pair.WorkerA, pair.WorkerB));

            await OpenRoster(w);
            AssertOrderBanner(w);
        }
        finally { w.Close(); }
    });

    [Fact]
    public Task ReorderedDraftKeepsOldCellsUntilApprovedAndRegeneratesInTheNewOrder() => UiThread.Run(async () =>
    {
        var w = await Window();
        try
        {
            await Create(w.Roster, OwnPositions);
            Assert.Equal(I("B"), Assert.Single(w.Roster.Draft!.Cells, c => c.Date == D(2)).WorkerId);
            w.Navigate("Workers");
            await w.LastNavigation;
            var page = Assert.IsType<SimpleWorkersPage>(((ContentControl)w.FindName("PageHost")).Content);
            page.MoveWorker(I("C"), I("B"), false);
            Assert.True(w.Session.Dirty);
            Assert.True(await w.Session.SaveAsync());
            var roster = await OpenRoster(w);
            AssertOrderBanner(w);

            w.Roster.Confirm = _ => false;
            UiThread.Click(w, "RegenerateWithCurrentSettings");
            await roster.LastOperation;
            Assert.Equal(I("B"), Assert.Single(w.Roster.Draft!.Cells, c => c.Date == D(2)).WorkerId);

            w.Roster.Confirm = _ => true;
            UiThread.Click(w, "RegenerateWithCurrentSettings");
            await roster.LastOperation;
            Assert.Equal(I("A"), Assert.Single(w.Roster.Draft!.Cells, c => c.Date == D(1)).WorkerId);
            Assert.Equal(I("C"), Assert.Single(w.Roster.Draft.Cells, c => c.Date == D(2)).WorkerId);
            var updatedBanner = Assert.IsType<WrapPanel>(UiThread.Find<Button>(w, "RegenerateWithCurrentSettings").Parent);
            Assert.Equal(Visibility.Collapsed, Assert.IsType<Border>(updatedBanner.Parent).Visibility);
        }
        finally { w.Close(); }
    });

    [Fact]
    public Task EarlierMonthUsesSavedStartAndPreservesLaterConfirmedAssignments() => UiThread.Run(async () =>
    {
        var opening = OwnPositions with
        {
            QueueNext = new Dictionary<string, string> { [I("week")] = I("C"), [I("sat")] = I("D") }
        };
        var w = await Window(Own(), opening);
        try
        {
            await Create(w.Roster, opening, "2026-12");
            Assert.True(await w.Roster.ConfirmAsync());
            await Create(w.Roster, opening, "2027-01");
            Assert.True(await w.Roster.ConfirmAsync());
            var future = w.Roster.History.OrderBy(h => h.YearMonth).ToArray();

            Assert.True(await w.Roster.OpenMonthAsync("2026-11"));
            var page = await OpenRoster(w);
            Assert.Equal("이미 확정된 2026년 12월보다 앞선 달입니다. 저장된 시작 차례로 만들어요. 이후 확정본의 배정은 유지되며, 이 달을 확정하면 이월 기준을 다시 계산합니다.",
                UiThread.Find<TextBlock>(w, "EarlierMonthNotice").Text);

            UiThread.Click(w, "GenerateRoster");
            await page.LastOperation;
            Assert.Equal(I("C"), Assert.Single(w.Roster.Draft!.Cells, c => c.Date == new DateOnly(2026, 11, 2)).WorkerId);
            Assert.Equal(I("C"), w.Roster.Draft.Snapshot.OpeningPositions.QueueNext[I("week")]);
            Assert.Equal(JsonSerializer.Serialize(future), JsonSerializer.Serialize(w.Roster.History.OrderBy(h => h.YearMonth)));

            UiThread.Click(w, "ConfirmRoster");
            await page.LastOperation;
            Assert.NotNull(w.Roster.Confirmed);
            await w.Roster.OpenMonthAsync("2026-12");
            Assert.Equal(JsonSerializer.Serialize(future[0].Cells), JsonSerializer.Serialize(w.Roster.Confirmed!.Cells));
            await w.Roster.OpenMonthAsync("2027-01");
            Assert.Equal(JsonSerializer.Serialize(future[1].Cells), JsonSerializer.Serialize(w.Roster.Confirmed!.Cells));
        }
        finally { w.Close(); }
    });

    private static void AssertOrderBanner(MainWindow w)
    {
        var button = UiThread.Find<Button>(w, "RegenerateWithCurrentSettings");
        var panel = Assert.IsType<WrapPanel>(button.Parent);
        Assert.Equal(Visibility.Visible, Assert.IsType<Border>(panel.Parent).Visibility);
        Assert.Equal("명단 순서가 바뀌었습니다", Assert.Single(panel.Children.OfType<TextBlock>()).Text);
        Assert.Equal("새 순서로 다시 만들기", button.Content);
    }

    private static async Task<SimpleRosterPage> OpenRoster(MainWindow w)
    {
        w.Navigate("Roster");
        await w.LastNavigation;
        var page = Assert.IsType<SimpleRosterPage>(((ContentControl)w.FindName("PageHost")).Content);
        await page.Ready;
        return page;
    }
}
