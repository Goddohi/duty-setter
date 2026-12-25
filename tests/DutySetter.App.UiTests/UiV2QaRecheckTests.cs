using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using DutySetter.App.Simple;
using DutySetter.App.ViewModels;
using DutySetter.Engine.Ports;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class UiV2QaRecheckTests
{
    [Fact]
    public Task Review03_SavedShiftChangeRefreshesExistingDraftCardBeforeGenerating() => UiThread.Run(async () =>
    {
        var settings = SingleQueue();
        var opening = EmptyPositions with { QueueNext = new Dictionary<string, string> { [I("week")] = I("C") } };
        var w = await Window(settings, opening);
        try
        {
            await Create(w.Roster, opening, "2026-10");
            Assert.True(await w.Roster.ConfirmAsync());
            await Create(w.Roster, opening);
            w.Navigate("Roster"); await Roster(w).Ready;
            Assert.False(w.Roster.NeedsStartBasisReview);
            var file = Path.Combine(w.Session.Root, "drafts/2026-12.json");
            var before = await File.ReadAllBytesAsync(file);

            w.Navigate("Shifts");
            UiThread.Find<TextBox>(w, "Count_Weekday_0").Text = "2";
            Assert.True(await w.Session.SaveAsync(), w.Session.Message);
            w.Navigate("Roster"); await Roster(w).Ready;

            Assert.Equal(before, await File.ReadAllBytesAsync(file));
            Assert.Equal(1, w.Roster.Draft!.Snapshot.Settings.Tracks.Single().PeoplePerDay);
            var basis = UiThread.Find<TextBlock>(w, "TurnDetails_" + I("week"));
            Assert.Equal("권장 A", basis.Text);
            Assert.Contains("저장한 차례 C",Assert.IsType<string>(basis.ToolTip));
            string? recommended = null;
            w.Roster.SelectInitialPositions = p => { recommended = p.QueueNext[I("week")]; return Task.FromResult<StartPositions?>(null); };
            UiThread.Click(w, "RegenerateWithCurrentSettings"); await Roster(w).LastOperation;
            Assert.Equal(I("A"), recommended);
            Assert.Equal(I("C"), w.Session.Positions.QueueNext[I("week")]);
        }
        finally { w.Close(); }
    });

    [Theory]
    [InlineData("saved")]
    [InlineData("declined")]
    [InlineData("failed")]
    [InlineData("canceled")]
    public Task Review05_EditSelectionIsClearedOnlyAfterDraftReplacement(string outcome) => UiThread.Run(async () =>
    {
        var w = await Window();
        try
        {
            await Create(w.Roster, OwnPositions);
            var originalSeat = Assert.Single(w.Roster.Draft!.Cells, cell => cell.Date == D(1));
            Assert.True(await w.Roster.EditAsync(originalSeat, originalSeat with { WorkerId = I("C") }));
            w.Navigate("Roster"); var page = Roster(w); await page.Ready;
            var oldSeed = w.Roster.Draft!.Snapshot.Seed;
            var file = Path.Combine(w.Session.Root, "drafts/2026-12.json");
            var before = await File.ReadAllBytesAsync(file);
            UiThread.Click(w, $"2026-12-01_{I("C")}_{I("weekday")}");
            UiThread.Find<ComboBox>(w, "EditWorker").SelectedValue = I("B");
            UiThread.Click(w, "ListView");
            Assert.Equal(I("B"), UiThread.Find<ComboBox>(w, "EditWorker").SelectedValue);

            int generationCalls = 0;
            bool cancel = outcome == "canceled";
            var originalOperation = w.Roster.GenerateOperation;
            w.Roster.Confirm = _ => outcome != "declined";
            w.Roster.GenerateOperation = (input, solver, token) =>
            {
                Interlocked.Increment(ref generationCalls);
                if (outcome == "failed") return new(GenerationStatus.CONFIG_INVALID, null, null, [], null, null, null);
                if (cancel) { token.WaitHandle.WaitOne(TimeSpan.FromSeconds(3)); token.ThrowIfCancellationRequested(); }
                return originalOperation(input, solver, token);
            };
            UiThread.Click(w, "GenerateRoster");
            if (cancel)
            {
                for (int i = 0; i < 100 && !w.Roster.Generating && !page.LastOperation.IsCompleted; i++) await Task.Delay(10);
                Assert.True(w.Roster.Generating);
                UiThread.Click(w, "CancelGeneration");
            }
            await page.LastOperation;
            Assert.Equal(outcome == "declined" ? 0 : 1, generationCalls);
            var first = Assert.Single(w.Roster.Draft!.Cells, cell => cell.Date == D(1));
            if (outcome == "saved")
            {
                Assert.Equal(I("A"), first.WorkerId);
                Assert.Equal(unchecked(oldSeed + 1), w.Roster.Draft.Snapshot.Seed);
                Assert.Throws<KeyNotFoundException>(() => UiThread.Find<ComboBox>(w, "EditWorker"));
                Assert.Throws<KeyNotFoundException>(() => UiThread.Find<Button>(w, "ApplyCell"));
            }
            else
            {
                Assert.Equal(I("C"), first.WorkerId);
                Assert.Equal(before, await File.ReadAllBytesAsync(file));
                Assert.Equal(I("B"), UiThread.Find<ComboBox>(w, "EditWorker").SelectedValue);
                if (cancel) Assert.Equal(GenerationStatus.CANCELLED, w.Roster.Status);
            }
        }
        finally { w.Close(); }
    });

    [Fact]
    public Task Review06_AlreadyOpenRosterRecolorsWithItsSelectedNavigationMarker() => UiThread.Run(async () =>
    {
        var w = await Window(); w.Show();
        var app = Application.Current;
        var dark = Color.FromRgb(16, 16, 16);
        var light = Color.FromRgb(244, 244, 244);
        var background = Colors.Yellow;
        var foreground = Colors.Black;
        var systemPalette = new ResourceDictionary
        {
            [SystemColors.WindowBrushKey] = new SolidColorBrush(dark),
            [SystemColors.WindowTextBrushKey] = new SolidColorBrush(light),
            [SystemColors.HighlightBrushKey] = new SolidColorBrush(background),
            [SystemColors.HighlightTextBrushKey] = new SolidColorBrush(foreground)
        };
        var apply = app.GetType().GetMethod("ApplyHighContrast", BindingFlags.Instance | BindingFlags.NonPublic)!;
        app.Resources.MergedDictionaries.Add(systemPalette);
        try
        {
            await Create(w.Roster, OwnPositions); w.Navigate("Roster"); await Roster(w).Ready; w.UpdateLayout();
            var page = Roster(w);
            var nav = UiThread.Find<Button>(w, "NavRoster"); nav.ApplyTemplate();
            var marker = Assert.IsType<Border>(nav.Template.FindName("NavMarker", nav));
            var selected = Assert.IsType<Border>(nav.Template.FindName("Frame", nav));
            var hint = Logical(page).OfType<TextBlock>().Single(t => t.Text == "근무 칸을 눌러 담당자를 바꿀 수 있습니다.");
            var day = UiThread.Find<Border>(page, "RosterDate_2026-12-01");
            var label = Logical(day).OfType<TextBlock>().Single(t => t.Text == "A");
            var formerHint = ColorOf(hint.Foreground);
            var formerDay = ColorOf(day.Background);
            apply.Invoke(app, [true]); await Idle(w);

            Assert.Same(page, Roster(w));
            Assert.Equal(background, ColorOf(selected.Background));
            Assert.Equal(foreground, ColorOf(marker.Background));
            Assert.Equal(dark, ColorOf(day.Background));
            Assert.Equal(light, ColorOf(label.Foreground));
            Assert.Equal(light, ColorOf(hint.Foreground));

            apply.Invoke(app, [false]); await Idle(w);
            Assert.Equal(formerHint, ColorOf(hint.Foreground));
            Assert.Equal(formerDay, ColorOf(day.Background));
        }
        finally
        {
            apply.Invoke(app, [false]);
            app.Resources.MergedDictionaries.Remove(systemPalette);
            w.Close();
        }
    });

    [Theory]
    [InlineData("reversed")]
    [InlineData("format")]
    public Task Review09_HiddenInvalidWorkerIsRevealedUntilTheSaveSucceeds(string error) => UiThread.Run(async () =>
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var s = Own() with { Workers = Own().Workers.Select(p => p.Id == I("B") ? p with { EmploymentEnd = today.AddDays(-1) } : p).ToArray() };
        var w = await Window(s); w.Show();
        try
        {
            w.Navigate("Workers"); w.UpdateLayout();
            var startId = "EmploymentStart_" + I("B");
            var endId = "EmploymentEnd_" + I("B");
            var start = UiThread.Find<DateInput>(w, startId);
            var fieldId = error == "reversed" ? endId : startId;
            start.Text = error == "reversed" ? today.ToString("yyyy-MM-dd") : "2026-02-30";
            UiThread.Find<TextBox>(w, "WorkerName_" + I("A")).Text = "가상수정";
            var check = UiThread.Find<CheckBox>(w, "HideRetiredWorkers");
            check.IsChecked = true;
            for (int i = 0; i < 100 && !check.IsEnabled; i++) await Task.Delay(10);
            await Idle(w);
            Assert.True(w.Session.HideRetiredWorkers);
            Assert.False(start.IsVisible);

            Assert.False(await w.Session.SaveAsync());
            await Idle(w);
            Assert.True(start.IsVisible);
            Assert.True(check.IsChecked);
            Assert.True(UiThread.Find<TextBlock>(w, fieldId + "_Error").IsVisible);
            Assert.Same(UiThread.Find<TextBox>(UiThread.Find<DateInput>(w, fieldId), "DateText"), Keyboard.FocusedElement);
            Assert.Equal("가상수정", UiThread.Find<TextBox>(w, "WorkerName_" + I("A")).Text);

            start.Text = today.AddDays(-2).ToString("yyyy-MM-dd");
            Assert.True(await w.Session.SaveAsync(), w.Session.Message);
            Assert.False(start.IsVisible);
            Assert.True(check.IsChecked);
            var reload = new SettingsViewModel(w.Session.Root); await reload.LoadAsync();
            Assert.True(reload.HideRetiredWorkers);
            Assert.Equal("가상수정", reload.Current.Workers.Single(p => p.Id == I("A")).Name);
            Assert.Equal(today.AddDays(-2), reload.Current.Workers.Single(p => p.Id == I("B")).EmploymentStart);
        }
        finally { w.Close(); }
    });

    [Fact]
    public Task Recheck2_HiddenWorkerWith51CharacterNameReappearsUntilCorrectedAndSaved() => UiThread.Run(async () =>
    {
        var today=DateOnly.FromDateTime(DateTime.Today);
        var original=Own();
        var workers=original.Workers.Select(worker=>worker with
        {
            Name="가상"+worker.Name,
            EmploymentEnd=worker.Id==I("C")?today.AddDays(-1):null
        }).ToArray();
        var w=await Window(original with {Workers=workers},OwnPositions);w.Show();
        try
        {
            w.Navigate("Workers");w.UpdateLayout();
            var id="WorkerName_"+I("C");
            var name=UiThread.Find<TextBox>(w,id);
            var other=UiThread.Find<TextBox>(w,"WorkerName_"+I("A"));
            var invalid=new string('가',51);
            name.Text=invalid;
            other.Text="가상수정";
            var filter=UiThread.Find<CheckBox>(w,"HideRetiredWorkers");
            filter.IsChecked=true;
            for(int i=0;i<100&&!filter.IsEnabled;i++)await Task.Delay(10);
            Assert.True(w.Session.HideRetiredWorkers);
            Assert.False(name.IsVisible);
            var path=Path.Combine(w.Session.Root,"configuration.json");
            var bytes=await File.ReadAllBytesAsync(path);

            Assert.False(await w.Session.SaveAsync());
            await Idle(w);
            Assert.True(name.IsVisible);
            Assert.Same(name,Keyboard.FocusedElement);
            var error=UiThread.Find<TextBlock>(w,id+"_Error");
            Assert.True(error.IsVisible);
            Assert.Contains("50자",error.Text);
            Assert.Equal(invalid,name.Text);
            Assert.Equal("가상수정",other.Text);
            Assert.True(filter.IsChecked);
            Assert.Equal(bytes,await File.ReadAllBytesAsync(path));

            // Fifty text elements, even with a multi-code-unit final character.
            var corrected=new string('가',49)+"👩‍💻";
            name.Text=corrected;
            Assert.True(await w.Session.SaveAsync(),w.Session.Message);
            Assert.False(name.IsVisible);
            Assert.True(filter.IsChecked);
            Assert.Equal(Visibility.Collapsed,error.Visibility);
            var reloaded=new SettingsViewModel(w.Session.Root);await reloaded.LoadAsync();
            Assert.True(reloaded.HideRetiredWorkers);
            Assert.Equal(corrected,reloaded.Current.Workers.Single(worker=>worker.Id==I("C")).Name);
            Assert.Equal("가상수정",reloaded.Current.Workers.Single(worker=>worker.Id==I("A")).Name);
        }
        finally{w.Close();}
    });

    [Fact]
    public Task ReviewNew_NamesakePartnerLabelsFollowUnsavedNamesAndKeepIdsAfterReorder() => UiThread.Run(async () =>
    {
        var w = await Window(); w.Show();
        try
        {
            w.Navigate("Workers"); w.UpdateLayout();
            UiThread.Find<TextBox>(w, "WorkerName_" + I("A")).Text = "가상가람";
            UiThread.Find<TextBox>(w, "WorkerName_" + I("B")).Text = "가상가람";
            UiThread.Click(w, "AddRelation_" + I("C"));
            UiThread.SelectRadio(w, "RelationTogether");
            var choices = UiThread.Find<ComboBox>(w, "RelationPartner");
            Assert.Equal("가상가람 (1)", Label(choices, I("A")));
            Assert.Equal("가상가람 (2)", Label(choices, I("B")));
            choices.SelectedValue = I("B");
            UiThread.Click(w, "SaveRelation");
            Assert.True(await w.Session.SaveAsync(), w.Session.Message);
            Assert.Equal("같이 · 가상가람 (2)", UiThread.Find<Button>(w, "AddRelation_" + I("C")).Content);

            var page = Assert.IsType<SimpleWorkersPage>(((ContentControl)w.FindName("PageHost")).Content);
            page.MoveWorker(I("B"), I("A"));
            Assert.True(await w.Session.SaveAsync(), w.Session.Message);
            w.Navigate("Workers");
            Assert.Equal("같이 · 가상가람 (2)", UiThread.Find<Button>(w, "AddRelation_" + I("C")).Content);
            UiThread.Click(w, "AddRelation_" + I("C"));
            choices = UiThread.Find<ComboBox>(w, "RelationPartner");
            Assert.Equal(I("B"), choices.SelectedValue);
            Assert.Equal("가상가람 (1)", Label(choices, I("A")));
            Assert.Equal("가상가람 (2)", Label(choices, I("B")));
            var saved = Assert.Single(w.Session.Current.Rules.Select(rule => rule.Params).OfType<WorkRelationParams>());
            Assert.Equal(I("C"), saved.WorkerA);
            Assert.Equal(I("B"), saved.WorkerB);
        }
        finally { if (AppModal.IsOpen(w)) UiThread.Click(w, "ModalCancel"); w.Close(); }
    });

    [Fact]
    public Task RetiredFilterRenumbersVisibleRowsAndKeepsStoredOrderAndTurns() => UiThread.Run(async () =>
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var original = Own();
        var workers = original.Workers.Select(w => w with
        {
            Name = "가상" + w.Name,
            EmploymentEnd = w.Id == I("C") ? today.AddDays(-1) : w.Id == I("D") ? today : null
        }).ToArray();
        var w = await Window(original with { Workers = workers }, OwnPositions);
        try
        {
            w.Navigate("Workers");
            var path = Path.Combine(w.Session.Root, "configuration.json");
            var bytes = await File.ReadAllBytesAsync(path);
            var filter = UiThread.Find<CheckBox>(w, "HideRetiredWorkers");
            string Number(string worker) => UiThread.Find<TextBlock>(w, "WorkerOrder_" + I(worker)).Text;
            Assert.Equal(new[]{"1","2","3","4","5"}, new[]{"A","B","C","D","E"}.Select(Number));

            filter.IsChecked = true;
            Assert.Equal(Visibility.Collapsed, ((Grid)UiThread.Find<TextBox>(w, "WorkerName_" + I("C")).Parent).Visibility);
            Assert.Equal(new[]{"1","2","3","4"}, new[]{"A","B","D","E"}.Select(Number));
            for (int i = 0; i < 100 && !filter.IsEnabled; i++) await Task.Delay(10);
            Assert.True(w.Session.HideRetiredWorkers);
            Assert.Equal(bytes, await File.ReadAllBytesAsync(path));

            filter.IsChecked = false;
            Assert.Equal(new[]{"1","2","3","4","5"}, new[]{"A","B","C","D","E"}.Select(Number));
            for (int i = 0; i < 100 && !filter.IsEnabled; i++) await Task.Delay(10);
            Assert.False(w.Session.HideRetiredWorkers);
            Assert.False(w.Session.Dirty);
            Assert.Equal(bytes, await File.ReadAllBytesAsync(path));

            var reload = new SettingsViewModel(w.Session.Root); await reload.LoadAsync();
            string[] expected = [I("A"), I("B"), I("C"), I("D"), I("E")];
            Assert.Equal(expected, reload.Current.Workers.OrderBy(w => w.DisplayOrder).Select(w => w.Id));
            Assert.All(reload.Current.Tracks, t => Assert.Equal(expected, t.QueueWorkerIds));
            Assert.Equal(I("A"), reload.Positions.QueueNext[I("week")]);
            Assert.Equal(I("D"), reload.Positions.QueueNext[I("sat")]);
        }
        finally { w.Close(); }
    });

    private static SimpleRosterPage Roster(MainWindow w) => (SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content;
    private static async Task Idle(Window w) => await w.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
    private static Color ColorOf(Brush brush) => Assert.IsType<SolidColorBrush>(brush).Color;
    private static IEnumerable<DependencyObject> Logical(DependencyObject parent) => LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>()
        .SelectMany(child => Logical(child).Prepend(child));
    private static string Label(ComboBox box, string id) => box.Items.Cast<object>()
        .Where(item => (string)item.GetType().GetProperty("Id")!.GetValue(item)! == id)
        .Select(item => (string)item.GetType().GetProperty("Name")!.GetValue(item)!).Single();
}
