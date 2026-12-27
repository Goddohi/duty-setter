using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DutySetter.App.Simple;
using DutySetter.App.ViewModels;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class MonthlyRosterActionsTests
{
    private static async Task<MainWindow> OpenWindow()
    {
        var settings = Own();
        var w = await Window(settings with
        {
            Workers = settings.Workers.Select(p => p with { Name = "가상" + p.Name }).ToArray(),
            ShiftTypes = settings.ShiftTypes.Select((t, i) => t with { Name = i == 0 ? "평일 당직" : "토요일 당직", ShortLabel = i == 0 ? "평" : "토" }).ToArray()
        }, OwnPositions);
        w.WindowStyle = WindowStyle.None;
        w.ResizeMode = ResizeMode.NoResize;
        w.Width = 1280;
        w.Height = 820;
        w.Show();
        return w;
    }

    private static async Task<SimpleRosterPage> ShowRoster(MainWindow w)
    {
        w.Navigate("Roster");
        await w.LastNavigation;
        var page = Assert.IsType<SimpleRosterPage>(((ContentControl)w.FindName("PageHost")).Content);
        await page.Ready;
        w.UpdateLayout();
        return page;
    }

    internal static async Task Capture(MainWindow w, string name)
    {
        UiThread.Click(w, "ToastClose");
        await w.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        w.UpdateLayout();
        var folder = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../artifacts/2.1.1"));
        Directory.CreateDirectory(folder);
        var bitmap = new RenderTargetBitmap(1280, 820, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render((Grid)w.Content);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(folder, name + ".png"));
        encoder.Save(file);
    }

    private static void Close(MainWindow w)
    {
        if (AppModal.IsOpen(w)) UiThread.Click(w, "ModalCancel");
        w.Close();
    }

    [Fact]
    public Task FirstMonthAndOrdinaryDraftOfferTheExistingChangeDialog() => UiThread.Run(async () =>
    {
        var w = await OpenWindow();
        try
        {
            Assert.True(await w.Roster.OpenMonthAsync("2026-12"));
            var page = await ShowRoster(w);
            var change = UiThread.Find<Button>(w, "ChangeNextPositions");
            Assert.True(change.IsVisible && change.IsEnabled);
            Assert.Contains("가상A부터", UiThread.Find<TextBlock>(w, "NextTurn_" + I("week")).Text);
            await Capture(w, "Empty");
            UiThread.Click(w, "ChangeNextPositions");
            await MonthlyQueueUiTests.WaitForDialog(w, page);
            Assert.Equal(I("A"), UiThread.Find<ComboBox>(w, "RecoveryNext_" + I("week")).SelectedValue);
            UiThread.Click(w, "ModalCancel");
            await page.LastOperation;
            Assert.Null(w.Roster.Draft);
            UiThread.Click(w, "GenerateRoster");
            await page.LastOperation;
            Assert.NotNull(w.Roster.Draft);
            await Capture(w, "Draft");
            Assert.True(UiThread.Find<Button>(w, "ChangeNextPositions").IsEnabled);
            var first = w.Roster.Draft!.Cells.First(c => c.Date == D(1));
            Assert.True(await w.Roster.EditAsync(first, first with { WorkerId = I("C") }));
            var edited = UiThread.Find<TextBlock>(w, "StartTurnNotice");
            Assert.Contains("첫 담당자", edited.Text);
            Assert.Contains("확정할 때 다음 달 차례를 다시 계산합니다", edited.Text);
            await Capture(w, "Changed");
            Assert.True(await w.Roster.ConfirmAsync());
            await Capture(w, "Confirmed");
            var notice = UiThread.Find<TextBlock>(w, "StartTurnNotice");
            Assert.True(notice.IsVisible);
            Assert.Contains("2026년 12월", notice.Text);
            Assert.Contains("확정 해제", notice.Text);
            Assert.False(UiThread.Find<Button>(w, "ChangeNextPositions").IsEnabled);
        }
        finally { Close(w); }
    });

    [Fact]
    public Task RegenerationRunsPolicyOncePerRequestAndSavesThePreviewedDraft() => UiThread.Run(async () =>
    {
        var w = await OpenWindow();
        try
        {
            await Create(w.Roster, OwnPositions);
            var last = w.Roster.Draft!.Cells.Single(c => c.Date == D(31));
            Assert.True(await w.Roster.EditAsync(last, last with { WorkerId = I("D") }));
            var locked = w.Roster.Draft!.Cells.Single(c => c.Date == D(26));
            Assert.True(await w.Roster.SetDateLockAsync(locked, true));
            var page = await ShowRoster(w);
            w.UseAppDialogs();
            var path = Path.Combine(w.Session.Root, "drafts/2026-12.json");
            var before = File.ReadAllBytes(path);
            var config = File.ReadAllBytes(Path.Combine(w.Session.Root, "configuration.json"));
            var generate = w.Roster.GenerateOperation;
            int policyCalls = 0;
            DraftRoster? preview = null;
            w.Roster.GenerateOperation = (input, solver, token) =>
            {
                policyCalls++;
                var result = generate(input, solver, token);
                preview = result.Draft;
                return result;
            };
            foreach (bool approve in new[] { false, true })
            {
                UiThread.Click(w, "GenerateRoster");
                await MonthlyQueueUiTests.WaitForDialog(w, page);
                Assert.Equal(approve ? 2 : 1, policyCalls);
                Assert.Equal(before, File.ReadAllBytes(path));
                var text = UiThread.Find<TextBlock>(w, "ModalMessage").Text;
                Assert.Contains("1칸", text);
                Assert.Contains("평일 당직 · 가상E → 가상C", text);
                Assert.Contains("토요일 당직 · 가상B → 가상B", text);
                Assert.Contains("확정한 칸은 유지", text);
                Assert.Equal("다시 만들기", UiThread.Find<Button>(w, "ModalConfirm").Content);
                if (approve) await Capture(w, "Regenerate");
                UiThread.Click(w, approve ? "ModalConfirm" : "ModalCancel");
                await page.LastOperation;
                Assert.Equal(approve ? 2 : 1, policyCalls);
                if (!approve) Assert.Equal(before, File.ReadAllBytes(path));
            }
            Assert.Same(preview, w.Roster.Draft);
            Assert.Equal(I("B"), w.Roster.Draft!.Cells.Single(c => c.Date == D(31)).WorkerId);
            Assert.Equal(I("C"), w.Roster.Draft.EndPositions.QueueNext[I("week")]);
            Assert.Equal(I("B"), w.Roster.Draft.Cells.Single(c => c.Date == D(26) && c.IsDateLocked).WorkerId);
            Assert.Equal(config, File.ReadAllBytes(Path.Combine(w.Session.Root, "configuration.json")));
            var saved = await new DutySetter.Storage.JsonStore(w.Session.Root).LoadAsync<DraftRoster>("drafts/2026-12.json");
            Assert.Equal(preview!.Cells, saved.Value!.Cells);
            Assert.Equal(I("C"), saved.Value.EndPositions.QueueNext[I("week")]);
        }
        finally { Close(w); }
    });

    [Fact]
    public Task IdenticalAssignmentsAndTurnsRegenerateWithoutAnyDialog() => UiThread.Run(async () =>
    {
        var w = await OpenWindow();
        try
        {
            await Create(w.Roster, OwnPositions);
            var original = w.Roster.Draft!;
            var page = await ShowRoster(w);
            w.Roster.SelectInitialPositions = null;
            w.UseAppDialogs();
            UiThread.Click(w, "GenerateRoster");
            while (!page.LastOperation.IsCompleted && !AppModal.IsOpen(w)) await Task.Delay(10);
            Assert.False(AppModal.IsOpen(w));
            await page.LastOperation;
            Assert.Equal(original.Cells, w.Roster.Draft!.Cells);
            Assert.Equal(unchecked(original.Snapshot.Seed + 1), w.Roster.Draft.Snapshot.Seed);
            Assert.Equal(original.EndPositions.QueueNext[I("week")], w.Roster.Draft.EndPositions.QueueNext[I("week")]);
        }
        finally { Close(w); }
    });

    [Fact]
    public Task UnchangedConfirmationIsNotSilentlyDowngraded() => UiThread.Run(async () =>
    {
        var w = await OpenWindow();
        try
        {
            await Create(w.Roster, OwnPositions);
            Assert.True(await w.Roster.ConfirmAsync());
            var path = Path.Combine(w.Session.Root, "confirmed/2026-12.json");
            var before = File.ReadAllBytes(path);
            w.Roster.Confirm = _ => throw new InvalidOperationException("같은 배정에 확인창을 띄웠습니다.");
            Assert.True(await w.Roster.GenerateAsync(true));
            Assert.NotNull(w.Roster.Confirmed);
            Assert.Equal(before, File.ReadAllBytes(path));
        }
        finally { Close(w); }
    });

    [Fact]
    public Task DecliningAChangedStartDoesNotSaveTheNewBaseline() => UiThread.Run(async () =>
    {
        var w = await OpenWindow();
        try
        {
            await Create(w.Roster, OwnPositions, "2026-11");
            Assert.True(await w.Roster.ConfirmAsync());
            Assert.True(await w.Roster.OpenMonthAsync("2026-12"));
            Assert.True(w.Roster.AcceptPositions(OwnPositions));
            Assert.True(await w.Roster.GenerateAsync());
            var settings = w.Session.Current;
            Assert.True(w.Session.Change(settings with
            {
                Tracks = settings.Tracks.Select(t => t.Id == I("week") ? t with { PeoplePerDay = 2 } : t).ToArray()
            }));
            Assert.True(await w.Session.SaveAsync());
            Assert.True(await w.Roster.OpenMonthAsync("2026-12"));
            var page = await ShowRoster(w);
            var config = Path.Combine(w.Session.Root, "configuration.json");
            var before = File.ReadAllBytes(config);
            w.Roster.SelectInitialPositions = null;
            w.Roster.Confirm = _ => false;
            UiThread.Click(w, "RegenerateWithCurrentSettings");
            await MonthlyQueueUiTests.WaitForDialog(w, page);
            UiThread.Find<ComboBox>(w, "InitialNext_" + I("week")).SelectedValue = I("E");
            UiThread.Click(w, "SaveInitialPositions");
            await page.LastOperation;
            Assert.Equal(before, File.ReadAllBytes(config));
            Assert.Equal(I("A"), w.Session.Positions.QueueNext[I("week")]);
            Assert.Equal(I("A"), w.Roster.Draft!.Cells.First(c => c.Date == D(1)).WorkerId);
        }
        finally { Close(w); }
    });

    [Fact]
    public Task OnlyNextTurnChangesStillRequireConsent() => UiThread.Run(async () =>
    {
        var w = await OpenWindow();
        try
        {
            await Create(w.Roster, OwnPositions);
            var original = w.Roster.Draft!;
            var generate = w.Roster.GenerateOperation;
            w.Roster.GenerateOperation = (input, solver, token) =>
            {
                var result = generate(input, solver, token);
                var draft = result.Draft!;
                var next = draft.EndPositions.QueueNext.ToDictionary(p => p.Key, p => p.Value);
                next[I("week")] = I("E");
                return result with { Draft = draft with { EndPositions = draft.EndPositions with { QueueNext = next } } };
            };
            string? prompt = null;
            w.Roster.Confirm = message => { prompt = message; return false; };
            Assert.False(await w.Roster.GenerateAsync(true));
            Assert.Contains("0칸", prompt);
            Assert.Contains("평일 당직 · 가상C → 가상E", prompt);
            Assert.Same(original, w.Roster.Draft);
        }
        finally { Close(w); }
    });

    [Fact]
    public Task DirectChoiceShowsActualStartAndRegenerationDefault() => UiThread.Run(async () =>
    {
        var w = await OpenWindow();
        try
        {
            Assert.True(await w.Roster.OpenMonthAsync("2026-12"));
            var page = await ShowRoster(w);
            UiThread.Click(w, "ChangeNextPositions");
            await MonthlyQueueUiTests.WaitForDialog(w, page);
            UiThread.Find<ComboBox>(w, "RecoveryNext_" + I("week")).SelectedValue = I("C");
            UiThread.Click(w, "SaveRecoveryPositions");
            await page.LastOperation;
            Assert.Equal(I("C"), w.Roster.Draft!.Cells.First(c => c.Date == D(1)).WorkerId);
            Assert.Equal(I("A"), w.Session.Positions.QueueNext[I("week")]);
            Assert.Equal("이번 초안은 가상C부터", UiThread.Find<TextBlock>(w, "DraftNextTurn_" + I("week")).Text);
            Assert.Equal("다시 만들기 기본값은 가상A", UiThread.Find<TextBlock>(w, "TurnDetails_" + I("week")).Text);
            Assert.Contains("기본값", UiThread.Find<TextBlock>(w, "StartTurnNotice").Text);
        }
        finally { Close(w); }
    });

    [Fact]
    public Task LastAssignmentChangeExplainsCarryOverAfterReload() => UiThread.Run(async () =>
    {
        var w = await OpenWindow();
        try
        {
            await Create(w.Roster, OwnPositions);
            var last = w.Roster.Draft!.Cells.Single(c => c.Date == D(31));
            Assert.Equal(I("B"), last.WorkerId);
            Assert.True(await w.Roster.EditAsync(last, last with { WorkerId = I("D") }));
            Assert.True(await w.Roster.OpenMonthAsync("2026-12"));
            await ShowRoster(w);
            Assert.Contains("확정할 때 다음 달 차례를 다시 계산합니다", UiThread.Find<TextBlock>(w, "StartTurnNotice").Text);
            Assert.True(await w.Roster.ConfirmAsync());
            Assert.Equal(I("E"), w.Roster.Confirmed!.EndPositions.QueueNext[I("week")]);
        }
        finally { Close(w); }
    });

    [Fact]
    public Task MissingQueuesExplainWhatToDo() => UiThread.Run(async () =>
    {
        var w = await Window(Pattern(), PatternPositions);
        w.Show();
        try
        {
            await ShowRoster(w);
            Assert.Contains("근무 설정", UiThread.Find<TextBlock>(w, "StartTurnNotice").Text);
            Assert.False(UiThread.Find<Button>(w, "ChangeNextPositions").IsEnabled);
        }
        finally { Close(w); }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task DeleteOnlyThisMonthBacksUpBothFilesAndLeavesLaterConfirmationIntact(bool confirmed) => UiThread.Run(async () =>
    {
        var w = await OpenWindow();
        try
        {
            await Create(w.Roster, OwnPositions);
            Assert.True(await w.Roster.SetDateLockAsync(w.Roster.Draft!.Cells.First(), true));
            if (confirmed)
            {
                Assert.True(await w.Roster.ConfirmAsync());
                await Create(w.Roster, month: "2027-01");
                Assert.True(await w.Roster.ConfirmAsync());
                Assert.True(await w.Roster.OpenMonthAsync("2026-12"));
            }
            var page = await ShowRoster(w);
            var root = w.Session.Root;
            var paths = new[] { "configuration.json", "drafts/2026-12.json", "confirmed/2026-12.json", "confirmed/2027-01.json" }
                .Select(name => Path.Combine(root, name)).Where(File.Exists).ToDictionary(path => path, File.ReadAllBytes);
            UiThread.Click(w, "DeleteRoster");
            await MonthlyQueueUiTests.WaitForDialog(w, page);
            var message = UiThread.Find<TextBlock>(w, "ModalMessage").Text;
            Assert.Contains("배정", message);
            Assert.Contains("칸 확정", message);
            Assert.Contains("확정 상태", message);
            if (confirmed)
            {
                Assert.Contains("이후", message);
                Assert.Contains("저장된 시작 차례", message);
                await Capture(w, "DeleteConfirmation");
            }
            UiThread.Click(w, "ModalCancel");
            await page.LastOperation;
            foreach (var (path, bytes) in paths) Assert.Equal(bytes, File.ReadAllBytes(path));
            UiThread.Click(w, "DeleteRoster");
            await MonthlyQueueUiTests.WaitForDialog(w, page);
            UiThread.Click(w, "ModalConfirm");
            await page.LastOperation;
            Assert.Null(w.Roster.Draft);
            Assert.Null(w.Roster.Confirmed);
            Assert.Null(w.Roster.Evaluation);
            Assert.True(UiThread.Find<Button>(w, "GenerateRoster").IsVisible);
            Assert.False(UiThread.Find<Button>(w, "DeleteRoster").IsVisible);
            foreach (var (path, bytes) in paths)
            {
                if (Path.GetFileName(path) == "2026-12.json")
                {
                    Assert.False(File.Exists(path));
                    Assert.Equal(bytes, File.ReadAllBytes(path + ".bak"));
                }
                else Assert.Equal(bytes, File.ReadAllBytes(path));
            }
            var settings = new SettingsViewModel(root);
            await settings.LoadAsync();
            var restart = new RosterViewModel(settings);
            Assert.True(await restart.OpenMonthAsync("2026-12"));
            Assert.Null(restart.Draft);
            Assert.Equal(5, settings.Current.Workers.Count);
            Assert.Equal(2, settings.Current.ShiftTypes.Count);
            UiThread.Click(w, "GenerateRoster");
            await page.LastOperation;
            Assert.NotNull(w.Roster.Draft);
            Assert.DoesNotContain(w.Roster.Draft.Cells, c => c.IsDateLocked);
        }
        finally { Close(w); }
    });

    [Fact]
    public Task LockedConfirmationRollsBackDraftAndBackup() => UiThread.Run(async () =>
    {
        var w = await OpenWindow();
        try
        {
            await Create(w.Roster, OwnPositions);
            Assert.True(await w.Roster.ConfirmAsync());
            var page = await ShowRoster(w);
            var draft = Path.Combine(w.Session.Root, "drafts/2026-12.json");
            var before = File.ReadAllBytes(draft);
            using var held = new FileStream(Path.Combine(w.Session.Root, "confirmed/2026-12.json.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            UiThread.Click(w, "DeleteRoster");
            await MonthlyQueueUiTests.WaitForDialog(w, page);
            UiThread.Click(w, "ModalConfirm");
            await page.LastOperation;
            Assert.NotNull(w.Roster.Confirmed);
            Assert.Equal(before, File.ReadAllBytes(draft));
            Assert.False(File.Exists(draft + ".bak"));
            Assert.Contains("지우지 못했습니다", w.Roster.Message);
        }
        finally { Close(w); }
    });
}
