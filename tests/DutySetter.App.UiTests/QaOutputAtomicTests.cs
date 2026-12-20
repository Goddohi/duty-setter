using System.Windows.Controls;
using DutySetter.App.Views;
using DutySetter.App.Simple;
using DutySetter.Output;
using static DutySetter.App.UiTests.Step5Fixtures;
namespace DutySetter.App.UiTests;
public class QaOutputAtomicTests
{
    [Fact] public Task T52_ExceptionEmploymentRelationDeferredConfirmedRestartOutputGolden()=>UiThread.Run(async()=>{
        var w=new MainWindow(UiThread.Root(),false){ConfirmUnsavedChanges=_=>true};try{
            var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../../artifacts/step6/qa-t52-extended"));Directory.CreateDirectory(root);
            await DutySetter.App.SelfTest.OutputSelfTest.RunAsync(w,root,extended:true);var confirmed=w.Roster.Confirmed!;
            Assert.Equal(25,confirmed.Cells.Count);Assert.Equal(D(3),confirmed.Snapshot.Settings.Workers[2].EmploymentStart);Assert.Contains(confirmed.Snapshot.Settings.DateExceptions,e=>e.Date==D(24)&&e.Kind==DateExceptionKind.Off);
            Assert.Contains(confirmed.Snapshot.Settings.Rules,r=>r.Params is WorkRelationParams p&&p.WorkerA==DutySetter.App.SelfTest.OutputSelfTest.Id(1)&&p.WorkerB==DutySetter.App.SelfTest.OutputSelfTest.Id(2)&&p.From==D(1)&&p.To==D(1));
            var debt=Assert.Single(confirmed.Snapshot.OpeningPositions.QueueDeferred[DutySetter.App.SelfTest.OutputSelfTest.Id(2001)]);Assert.Equal(new DateOnly(2026,11,30),debt.FirstSkippedDate);Assert.Equal(DutySetter.App.SelfTest.OutputSelfTest.Id(2),debt.WorkerId);Assert.Contains(confirmed.TurnEvents,e=>e.Date==D(1)&&e.WorkerId==debt.WorkerId&&e.Kind==TurnEventKind.Fulfilled);
            Assert.Contains(confirmed.RetainedViolations,v=>v.RuleId=="EMPLOYMENT_PERIOD"&&v.Dates.Contains(D(2)));Assert.Contains(confirmed.Cells,c=>c.Date==D(3)&&c.State==CellState.Unfilled);
            foreach(var prefix in new[]{"한글","사람별"})foreach(var extension in new[]{"pdf","xlsx","xps"})Assert.True(File.Exists(Path.Combine(root,prefix+(extension=="xps"?"-미리보기.":"-근무표.")+extension)));
        }finally{w.Close();}
    });
    [Fact] public Task P2_LayoutFailureCannotMixNewModelWithPreviousPages()=>UiThread.Run(async()=>{
        var w=await Window();try{await Create(w.Roster,OwnPositions);var page=new OutputPage(w.Roster,_=>{});await page.Ready;var oldModel=page.Model;var oldPages=page.Pages;var oldPreview=page.PreviewDocument;
            page.LayoutOperation=_=>throw new InvalidOperationException("배치 실패 재현");UiThread.Find<TextBox>(page,"OutputTitle").Text="새 제목";await Assert.ThrowsAsync<InvalidOperationException>(()=>page.ApplyAsync());Assert.True(page.HasPendingInputs);Assert.Same(oldModel,page.Model);Assert.Same(oldPages,page.Pages);Assert.Same(oldPreview,page.PreviewDocument);
            var path=Path.Combine(w.Session.Root,"직전.pdf");await File.WriteAllTextAsync(path,"previous");await Assert.ThrowsAsync<InvalidOperationException>(()=>page.ExportAsync("pdf",path));Assert.Equal("previous",await File.ReadAllTextAsync(path));
        }finally{w.Close();}
    });
    [Fact] public Task NewRosterExportsPrepareFreshMonthAndFailureNeverReusesPreviousOutput()=>UiThread.Run(async()=>{
        var w=await Window();try{await Create(w.Roster,OwnPositions);await Create(w.Roster,month:"2027-01");w.Navigate("Roster");var page=(SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content;await page.Ready;var seen=new List<string>();page.PrintAction=m=>{seen.Add(m.YearMonth);return Task.CompletedTask;};UiThread.Click(w,"PrintRoster");await page.LastOperation;Assert.Equal(new[]{"2027-01"},seen);
            UiThread.Click(w,"PreviousMonth");await page.LastOperation;UiThread.Click(w,"PrintRoster");await page.LastOperation;Assert.Equal(new[]{"2027-01","2026-12"},seen);
            var path=Path.Combine(w.Session.Root,"直前.xlsx");await File.WriteAllTextAsync(path,"previous");page.SelectExcelPath=()=>path;using(var locked=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){UiThread.Click(w,"ExcelRoster");await page.LastOperation;}Assert.Equal("previous",await File.ReadAllTextAsync(path));
        }finally{w.Close();}
    });
    [Fact] public Task NewRosterOutputWorkBlocksNavigationAndCloseUntilFinished()=>UiThread.Run(async()=>{
        var w=await Window();w.Show();try{await Create(w.Roster,OwnPositions);w.Navigate("Roster");var page=(SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content;await page.Ready;var release=new TaskCompletionSource();page.PrintAction=_=>release.Task;
            UiThread.Click(w,"PrintRoster");Assert.True(page.IsBusy);w.Navigate("Workers");Assert.Same(page,((ContentControl)w.FindName("PageHost")).Content);w.Close();Assert.True(w.IsVisible);release.SetResult();await page.LastOperation;Assert.False(page.IsBusy);
        }finally{w.Close();}
    });
}
