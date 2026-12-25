using ClosedXML.Excel;
using System.IO;
using Xunit;
using DutySetter.Domain.Model;
using DutySetter.Output;
using DutySetter.Output.Layout;
using DutySetter.Output.Pdf;
using UglyToad.PdfPig;
using static DutySetter.TestFixtures.RosterFixtures;
namespace DutySetter.Output.Tests;
public class SharedSeatOutputTests
{
    [Fact] public void PairIsOneCalendarEntryAndOneEntryForEachPersonInPdfAndExcel()
    {
        var s=Basic(2) with {Rules=[Rule(RuleKind.WorkRelation,new WorkRelationParams(RelationKind.Together,I("A"),I("B"),D(1),D(31)){SharedSlot=true},Severity.Required)]};
        var d=new DraftRoster("2026-12",[Cell(1,"A"),Cell(1,"B")],new(s,EmptyPositions,[],42,new([],[])),EmptyPositions,[],[],new(OutputLayout.Calendar,PaperKind.A4,PageOrientation.Landscape,null,new Dictionary<string,string>()));var model=OutputModel.Create(d,false);Assert.Equal("A·B",Assert.Single(model.Days[0].Entries).WorkerName);Assert.Single(model.ForPerson(model.Days[0],I("A")));Assert.Single(model.ForPerson(model.Days[0],I("B")));
        var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../artifacts/simple-ui/shared-output"));Directory.CreateDirectory(root);var pdf=Path.Combine(root,"shared-seat.pdf");PdfRenderer.Save(PageLayouter.Layout(model),pdf);using(var doc=PdfDocument.Open(pdf))Assert.Contains("A·B",string.Concat(doc.GetPages().Select(p=>p.Text)));
        var xlsx=Path.Combine(root,"shared-seat.xlsx");XlsxRenderer.Save(model,xlsx);using var wb=new XLWorkbook(xlsx);Assert.Single(wb.Worksheet("달력형").CellsUsed(),c=>c.GetString().Contains("A·B",StringComparison.Ordinal));Assert.Equal("mo",wb.Worksheet("사람별").Cell(4,2).GetString());Assert.Equal("mo",wb.Worksheet("사람별").Cell(5,2).GetString());
    }
}
