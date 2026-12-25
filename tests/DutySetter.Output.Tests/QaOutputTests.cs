using System.Diagnostics;
using System.IO;
using System.Text.Json;
using ClosedXML.Excel;
using DutySetter.Domain.Defaults;
using DutySetter.Domain.Model;
using DutySetter.Output;
using DutySetter.Output.Layout;
using DutySetter.Output.Pdf;
using UglyToad.PdfPig;
using Xunit;
using static DutySetter.TestFixtures.RosterFixtures;
namespace DutySetter.Output.Tests;
public class QaOutputTests
{
    private static string Root(){var root=Path.Combine(Path.GetTempPath(),"출력-QA",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);return root;}
    private static MalgunFontResolver Missing()=>new(Path.Combine(Root(),"없는-글꼴.ttf"));
    [Fact] public void P2_Name50WithNoAssignmentsStillHasFiveLinesOfRowHeight()
    {
        var d=OutputTests.Dense(3,1);d=d with {Snapshot=d.Snapshot with {Settings=d.Snapshot.Settings with {Workers=d.Snapshot.Settings.Workers.Select((w,i)=>i==2?w with {Name=new string('한',50)}:w).ToArray()}},Cells=d.Cells.Where(c=>c.WorkerId!=d.Snapshot.Settings.Workers[2].Id).ToArray()};
        var path=Path.Combine(Root(),"긴-이름.xlsx");XlsxRenderer.Save(OutputModel.Create(d,false),path);using var wb=new XLWorkbook(path);
        Assert.Equal(new string('한',50),wb.Worksheet("사람별").Cell(6,1).GetString());Assert.True(wb.Worksheet("사람별").Row(6).Height>=64,"50 Korean characters at 9pt in the name column require at least 5 lines (64pt including padding).");
    }
    [Fact] public void P2_MissingMalgunExcelStillSaves()
    {var path=Path.Combine(Root(),"글꼴-없음.xlsx");XlsxRenderer.Save(OutputModel.Create(OutputTests.Dense(3,1),false),path,Missing());using var book=new XLWorkbook(path);Assert.Equal(2,book.Worksheets.Count);Assert.Equal("맑은 고딕",book.Worksheet("사람별").Cell(4,1).Style.Font.FontName);}
    [Fact] public void P2_MissingMalgunPrintUsesFallbackLayoutAndXps()
    {
        var model=OutputModel.Create(OutputTests.Dense(3,1),false);var pages=PageLayouter.Layout(model,fontResolver:Missing());Assert.NotEmpty(pages.Pages);var path=Path.Combine(Root(),"대체-인쇄.xps");Sta(()=>FixedDocumentRenderer.Save(FixedDocumentRenderer.Create(pages),path));Assert.True(new FileInfo(path).Length>100);
    }
    [Fact] public void P2_MissingMalgunPdfIsBlockedBeforeReplacingPreviousFile()
    {var path=Path.Combine(Root(),"직전.pdf");File.WriteAllText(path,"previous");var pages=PageLayouter.Layout(OutputModel.Create(OutputTests.Dense(3,1),false));Assert.Throws<FileNotFoundException>(()=>PdfRenderer.Save(pages,path,Missing()));Assert.Equal("previous",File.ReadAllText(path));}
    // Plan F-MULTI: 3 people, open/close 2 each, every one of 31 days = 124 slots.
    [Fact] public void AC16_T34_FMulti124SlotsTwoLabelsOneA4LandscapePage()
    {
        var s=Basic(3) with {ShiftTypes=[Shift("오픈",8,"06:00","14:00") with {ShortLabel="오"},Shift("마감",8,"14:00","22:00") with {ShortLabel="마"}],DayClasses=Enum.GetValues<DayClass>().Select(c=>new DayClassConfig(c,true)).ToArray(),AllowMultipleShiftsPerDay=true,MaxShiftsPerDay=2};
        var cells=Enumerable.Range(1,31).SelectMany(day=>new[]{new RosterCell(D(day),s.Workers[0].Id,s.ShiftTypes[0].Id,null,CellState.Shift,CellOrigin.Generated),new(D(day),s.Workers[1].Id,s.ShiftTypes[0].Id,null,CellState.Shift,CellOrigin.Generated),new(D(day),s.Workers[0].Id,s.ShiftTypes[1].Id,null,CellState.Shift,CellOrigin.Generated),new(D(day),s.Workers[2].Id,s.ShiftTypes[1].Id,null,CellState.Shift,CellOrigin.Generated)}).ToArray();
        Assert.Equal(124,cells.Length);var d=new DraftRoster("2026-12",cells,new(s,EmptyPositions,[],42,new([],[])),EmptyPositions,[],[],new(OutputLayout.PersonDay,PaperKind.A4,PageOrientation.Landscape,null,new Dictionary<string,string>()));var model=OutputModel.Create(d,true);var doc=PageLayouter.Layout(model);var page=Assert.Single(doc.Pages);Assert.Equal(841.89,page.Width,2);Assert.Equal(595.276,page.Height,2);
        // First person's Dec1 has two separate visible baselines, not a clipped slash string.
        var first=page.Texts.Where(t=>t.X>110&&t.X<130&&t.Text is "오" or "마").OrderBy(t=>t.Baseline).Take(2).ToArray();Assert.Equal(2,first.Length);Assert.Equal(new[]{"오","마"},first.Select(t=>t.Text));Assert.True(first[1].Baseline-first[0].Baseline>=9);
        Assert.Single(PageLayouter.Layout(model with {Options=model.Options with {Layout=OutputLayout.Calendar}}).Pages);
        var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../artifacts/step6/qa-fmulti"));Directory.CreateDirectory(root);PdfRenderer.Save(doc,Path.Combine(root,"F-MULTI.pdf"));XlsxRenderer.Save(model,Path.Combine(root,"F-MULTI.xlsx"));using var pdf=PdfDocument.Open(Path.Combine(root,"F-MULTI.pdf"));Assert.Equal(1,pdf.NumberOfPages);using var book=new XLWorkbook(Path.Combine(root,"F-MULTI.xlsx"));Assert.Equal("오/마",book.Worksheet("사람별").Cell(4,2).GetString());
    }
    [Theory][InlineData(false)][InlineData(true)] public void T52_VerifierRejectsWrongDec1EvenWhenNamesAndPageManifestAgree(bool personOnly)
    {
        var root=Root();var s=DefaultSettings.Create() with {Workers=new[]{"김하늘","박지훈","이서연","최유진","정하늘"}.Select((name,i)=>new Worker(new Guid(i+1,0,0,new byte[8]).ToString(),name,i,false,[],null,null)).ToArray()};
        var cells=Enumerable.Range(1,26).Select(day=>new RosterCell(D(day==25?27:day==26?28:day),s.Workers[(day-1)%5].Id,Guid.NewGuid().ToString(),null,CellState.Shift,CellOrigin.Generated)).ToArray();
        // Build the original fixed golden scenario, then deliberately swap just Dec1's rendered name.
        s=s with {ShiftTypes=[new(new Guid(1001,0,0,new byte[8]).ToString(),"평일당직","평",8,new(9,0),new(17,0),"#CDE8FA",false),new(new Guid(1002,0,0,new byte[8]).ToString(),"토요일당직","토",8,new(9,0),new(17,0),"#DCEBDE",false)]};
        int[] days=[1,2,3,4,7,8,9,10,11,14,15,16,17,18,21,22,23,24,28,29,30,31,5,12,19,26];
        cells=days.Select((day,i)=>new RosterCell(D(day),s.Workers[day==2?2:i<22?i%5:(i-22+3)%5].Id,s.ShiftTypes[i<22?0:1].Id,null,CellState.Shift,day==2?CellOrigin.Manual:CellOrigin.Generated)).ToArray();
        if(!personOnly)cells=cells.Select(c=>c.Date==D(1)?c with {WorkerId=s.Workers[1].Id}:c).ToArray();
        var d=new DraftRoster("2026-12",cells,new(s,EmptyPositions,[],42,new([],[])),EmptyPositions,[],[],new(OutputLayout.Calendar,PaperKind.A4,PageOrientation.Landscape,null,new Dictionary<string,string>()));
        var doc=PageLayouter.Layout(OutputModel.Create(d,true));PdfRenderer.Save(doc,Path.Combine(root,"한글-근무표.pdf"));Sta(()=>FixedDocumentRenderer.Save(FixedDocumentRenderer.Create(doc),Path.Combine(root,"한글-미리보기.xps")));File.WriteAllText(Path.Combine(root,"page.json"),JsonSerializer.Serialize(doc));File.WriteAllText(Path.Combine(root,"confirmed.json"),JsonSerializer.Serialize(new ConfirmedRoster(d.YearMonth,d.Cells,d.Snapshot,d.EndPositions,d.Baselines,d.TurnEvents,[],d.Output),new JsonSerializerOptions{PropertyNamingPolicy=JsonNamingPolicy.CamelCase}));
        // The current verifier also checks the second PDF; use an identical valid format copy so that only golden date validation can reject this case.
        var person=d with {Cells=personOnly?d.Cells.Select(c=>c.Date==D(1)?c with {WorkerId=s.Workers[1].Id}:c).ToArray():d.Cells,Output=d.Output with {Layout=OutputLayout.PersonDay}};var personPages=PageLayouter.Layout(OutputModel.Create(person,true));PdfRenderer.Save(personPages,Path.Combine(root,"사람별-근무표.pdf"));Sta(()=>FixedDocumentRenderer.Save(FixedDocumentRenderer.Create(personPages),Path.Combine(root,"사람별-미리보기.xps")));File.WriteAllText(Path.Combine(root,"사람별-page.json"),JsonSerializer.Serialize(personPages));
        var exe=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../DutySetter.PackageVerifier/bin/Release/net10.0-windows/DutySetter.PackageVerifier.exe"));using var process=Process.Start(new ProcessStartInfo(exe){ArgumentList={root},RedirectStandardOutput=true,RedirectStandardError=true,UseShellExecute=false,CreateNoWindow=true})!;var error=process.StandardError.ReadToEnd();process.WaitForExit();Assert.NotEqual(0,process.ExitCode);Assert.Contains("golden date",error,StringComparison.OrdinalIgnoreCase);
    }
    private static void Sta(Action action){Exception? error=null;var thread=new Thread(()=>{try{action();}catch(Exception ex){error=ex;}});thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();if(error is not null)System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();}
}
