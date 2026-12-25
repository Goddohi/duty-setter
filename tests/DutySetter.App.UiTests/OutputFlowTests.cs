using System.Text.Json;
using System.Windows.Controls;
using System.Windows.Input;
using DutySetter.App.Views;
using DutySetter.App.ViewModels;
using DutySetter.Output;
using DutySetter.Output.Pdf;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;
public class OutputFlowTests
{
    [Theory] [InlineData(false)] [InlineData(true)]
    public Task AC14_T29_T52_OutputOptionsPersistWithoutChangingSnapshot(bool confirmed) => UiThread.Run(async () => {
        var w = await Window(); try {
            await Create(w.Roster, OwnPositions); if (confirmed) Assert.True(await w.Roster.ConfirmAsync());
            var originalCells = JsonSerializer.Serialize(w.Roster.Draft!.Cells); var snapshot = JsonSerializer.Serialize(w.Roster.Draft.Snapshot); var violations = JsonSerializer.Serialize(w.Roster.RetainedViolations);
            Assert.True(w.Session.Change(w.Session.Current with { Workers = w.Session.Current.Workers.Select(x => x with { Name = "새 이름" + x.Name }).ToArray(), ShiftTypes = w.Session.Current.ShiftTypes.Select(t => t with { Color = "#FF0000" }).ToArray() })); Assert.True(await w.Session.SaveAsync());
            var page = new OutputPage(w.Roster, _ => { }); ((ContentControl)w.FindName("PageHost")).Content = page; await page.Ready;
            UiThread.Find<TextBox>(page, "OutputTitle").Text = "우리 회사 한글 근무표";
            UiThread.Find<TextBox>(page, "OutputColor_" + I("weekday")).Text = "#123456";
            UiThread.Find<ComboBox>(page, "OutputLayout").SelectedValue = "PersonDay"; UiThread.Find<ComboBox>(page, "OutputPaper").SelectedValue = "A3"; UiThread.Find<ComboBox>(page, "OutputOrientation").SelectedValue = "Portrait";
            UiThread.Click(page, "ApplyOutput"); await page.LastOperation;
            Assert.False(page.HasPendingInputs); Assert.NotNull(page.PreviewDocument); Assert.Equal("우리 회사 한글 근무표", page.Model!.Title);
            Assert.Equal(OutputLayout.PersonDay, page.Model.Options.Layout); Assert.Contains(page.Pages!.Pages.SelectMany(p => p.Rects), r => r.Fill == "#123456");
            Assert.DoesNotContain(page.Model.People, p => p.Name.StartsWith("새 이름"));
            var reload = new RosterViewModel(w.Session); Assert.True(await reload.OpenMonthAsync("2026-12")); Assert.Equal("#123456", reload.Draft!.Output.ColorOverrides[I("weekday")]);
            Assert.Equal(originalCells, JsonSerializer.Serialize(reload.Draft.Cells)); Assert.Equal(snapshot, JsonSerializer.Serialize(reload.Draft.Snapshot)); Assert.Equal(violations, JsonSerializer.Serialize(reload.RetainedViolations));
            Assert.Equal(confirmed, reload.Confirmed is not null);
        } finally { w.Close(); }
    });
    [Fact] public Task AC15_ActualExportButtonsUsePendingTitleAndAllFormats() => UiThread.Run(async () => {
        var w = await Window(); try {
            await Create(w.Roster, OwnPositions); var page = new OutputPage(w.Roster, _ => { }); ((ContentControl)w.FindName("PageHost")).Content = page; await page.Ready;
            var root = Path.Combine(w.Session.Root, "한글 산출물"); Directory.CreateDirectory(root); page.SelectSavePath = ext => Path.Combine(root, "이번달." + ext);
            foreach (var layout in new[] { "Calendar", "PersonDay" })
            {
                UiThread.Find<ComboBox>(page, "OutputLayout").SelectedValue = layout; UiThread.Find<TextBox>(page, "OutputTitle").Text = "미확정 출력 " + layout;
                foreach (var ext in new[] { "pdf", "xlsx", "xps" }) { UiThread.Click(page, "Export_" + ext); await page.LastOperation; Assert.True(new FileInfo(Path.Combine(root, "이번달." + ext)).Length > 100); }
                Assert.Contains(page.Pages!.Pages[0].Texts, t => t.Text == "초안 — 미확정");
            }
            int calls = 0; page.PrintAction = model => { calls++; Assert.Equal("미확정 출력 PersonDay", model.Title); return Task.CompletedTask; };
            UiThread.Click(page, "PrintOutput"); await page.LastOperation;
            ApplicationCommands.Print.Execute(null, UiThread.Find<DocumentViewer>(page, "OutputPreview")); await page.LastOperation; Assert.Equal(2, calls);
        } finally { w.Close(); }
    });
    [Fact] public Task T33_InvalidAndBlankTitleAndNavigationDoNotLoseInputs() => UiThread.Run(async () => {
        var w = await Window(); try {
            await Create(w.Roster, OwnPositions); var page = new OutputPage(w.Roster, _ => { }); ((ContentControl)w.FindName("PageHost")).Content = page; await page.Ready;
            UiThread.Find<TextBox>(page, "OutputTitle").Text = "한\n줄"; UiThread.Click(page, "ApplyOutput"); await page.LastOperation; Assert.True(page.HasPendingInputs);
            w.ConfirmUnsavedChanges = _ => false; w.Navigate("Roster"); Assert.Same(page, ((ContentControl)w.FindName("PageHost")).Content);
            UiThread.Find<TextBox>(page, "OutputTitle").Text = "  "; UiThread.Click(page, "ApplyOutput"); await page.LastOperation; Assert.False(page.HasPendingInputs); Assert.Null(w.Roster.Draft!.Output.Title); Assert.Equal("2026년 12월 근무표", page.Model!.Title);
        } finally { w.ConfirmUnsavedChanges = _ => true; w.Close(); }
    });
    [Fact] public Task T52_CompletePackagedOutputScenarioUsesConfirmedNamesAndManualCell() => UiThread.Run(async () => {
        var w = new MainWindow(UiThread.Root(), false) { ConfirmUnsavedChanges = _ => true }; try {
            var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../artifacts/step6/scenario")); Directory.CreateDirectory(root);
            var document = await DutySetter.App.SelfTest.OutputSelfTest.RunAsync(w, root);
            Assert.Contains(document.Pages.SelectMany(p => p.Texts), t => t.Text == "김하늘");
            Assert.Equal("김하늘", w.Roster.Confirmed!.Snapshot.Settings.Workers[0].Name); Assert.Equal("변경된김하늘", w.Session.Current.Workers[0].Name);
            Assert.Contains(w.Roster.Confirmed.Cells, c => c.Date == new DateOnly(2026, 12, 2) && c.WorkerId == DutySetter.App.SelfTest.OutputSelfTest.Id(3) && c.Origin == CellOrigin.Manual);
            foreach (var prefix in new[] { "한글", "사람별" }) foreach (var ext in new[] { "pdf", "xlsx" }) Assert.True(File.Exists(Path.Combine(root, prefix + "-근무표." + ext)));
        } finally { w.Close(); }
    });
}
