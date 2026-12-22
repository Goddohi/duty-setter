using System.IO;
using ClosedXML.Excel;
using DutySetter.Domain.Model;
using DutySetter.Output.Pdf;
using UglyToad.PdfPig;
using Xunit;
using static DutySetter.TestFixtures.RosterFixtures;

namespace DutySetter.Output.Tests;

public class WeekdayOutputTests
{
    [Fact]
    public void ShiftLimitsDoNotChangeSavedAssignmentsInPdfOrExcel()
    {
        var pm=Shift("오후",8,"14:00","22:00");
        var am=Shift("오전");
        var worker=Worker("가상보라") with {AvailableShiftTypeIds=[pm.Id]};
        var settings=Basic(0) with {Workers=[worker],ShiftTypes=[am,pm]};
        // The saved morning cell was manually kept despite the restriction.
        var cells=new[]{new RosterCell(D(4),worker.Id,am.Id,null,CellState.Shift,CellOrigin.Manual),
            new RosterCell(D(7),worker.Id,pm.Id,null,CellState.Shift,CellOrigin.Generated)};
        var draft=new DraftRoster("2026-12",cells,new(settings,EmptyPositions,[],42,new([],[])),EmptyPositions,[],[],
            new(OutputLayout.Calendar,PaperKind.A4,PageOrientation.Landscape,null,new Dictionary<string,string>()));
        var model=OutputModel.Create(draft,true);
        Assert.Single(model.Days.Single(day=>day.Date==D(4)).Entries);
        Assert.Single(model.Days.Single(day=>day.Date==D(7)).Entries);
        var folder=Path.Combine(Path.GetTempPath(),"가상-출력",Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var xlsx=Path.Combine(folder,"가능근무.xlsx");
        XlsxRenderer.Save(model,xlsx);
        using(var book=new XLWorkbook(xlsx))
        {
            var row=book.Worksheet("사람별").RowsUsed().Single(row=>row.Cell(1).GetString()=="가상보라");
            Assert.Equal("오전",row.Cell(5).GetString());
            Assert.Equal("오후",row.Cell(8).GetString());
        }
        foreach(var form in Enum.GetValues<PdfForm>())
        {
            var layout=PdfPrintComposer.Compose(model,new(form,PaperKind.A4,PageOrientation.Landscape,PdfNameMode.Full,D(31)));
            var path=Path.Combine(folder,form+".pdf");
            PdfRenderer.Save(layout.Document,path);
            using var pdf=PdfDocument.Open(path);
            var text=string.Concat(pdf.GetPages().Select(page=>page.Text));
            Assert.Contains("가상보라",text);
            Assert.Contains("오전",text);
            Assert.Contains("오후",text);
        }
    }

    [Theory]
    [InlineData(PdfForm.Wall,5)]
    [InlineData(PdfForm.Calendar,5)]
    [InlineData(PdfForm.Person,10)]
    public void SharedFixedSeatMarksOneSeatOrBothPeople(PdfForm form,int labels)
    {
        var a=Worker("가상가람");var b=Worker("가상나래") with {DisplayOrder=1};
        var shift=Shift("당직") with {ShortLabel="당"};
        var settings=Basic(0) with {Workers=[a,b],ShiftTypes=[shift],
            Rules=[Rule(RuleKind.WorkRelation,new WorkRelationParams(RelationKind.Together,a.Id,b.Id,null,null){SharedSlot=true},Severity.Required)]};
        var cells=new[]{2,9,16,23,30}.SelectMany(day=>new[]{a,b}.Select(w=>
            new RosterCell(D(day),w.Id,shift.Id,null,CellState.Shift,CellOrigin.Generated){IsFixedWeekday=true})).ToArray();
        var draft=new DraftRoster("2026-12",cells,new(settings,EmptyPositions,[],42,new([],[])),EmptyPositions,[],[],
            new(OutputLayout.Calendar,PaperKind.A4,PageOrientation.Landscape,null,new Dictionary<string,string>()));
        var layout=PdfPrintComposer.Compose(OutputModel.Create(draft,true),new(form,PaperKind.A4,PageOrientation.Landscape,PdfNameMode.Full,D(31)));
        var folder=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../artifacts/v2-output"));
        Directory.CreateDirectory(folder);
        var pdfPath=Path.Combine(folder,"Shared-"+form+".pdf");
        PdfRenderer.Save(layout.Document,pdfPath);
        using var document=PdfDocument.Open(pdfPath);
        var text=string.Concat(document.GetPages().Select(p=>p.Text));
        Assert.Contains("가상가람",text);Assert.Contains("가상나래",text);
        Assert.Equal(labels,System.Text.RegularExpressions.Regex.Matches(text,"고정").Count);
    }

    [Fact]
    public void FixedHolidayAssignmentShowsItsNameAndStatusInBothFormats()
    {
        var person = Worker("가상가람") with {AvailableDays=[DayOfWeek.Friday]};
        var shift = Shift("당직") with {ShortLabel="당"};
        var settings = Basic(0) with
        {
            Workers=[person],ShiftTypes=[shift],IgnoreStatutoryHolidays=true,
            DayClasses=Enum.GetValues<DayClass>().Select(d=>new DayClassConfig(d,d==DayClass.Weekday)).ToArray(),
            Holidays=[new(D(25),"성탄절",HolidaySource.Statutory,[],false,false),new(D(26),"가상 창립일",HolidaySource.User,[],true,false)]
        };
        var draft = new DraftRoster("2026-12",
            [new(D(25),person.Id,shift.Id,null,CellState.Shift,CellOrigin.Generated){IsFixedWeekday=true}],
            new(settings,EmptyPositions,[],42,new([],[])),EmptyPositions,[],[],
            new(OutputLayout.Calendar,PaperKind.A4,PageOrientation.Landscape,null,new Dictionary<string,string>()));
        var model = OutputModel.Create(draft,true);
        var day = model.Days.Single(day=>day.Date==D(25));
        Assert.True(day.Working);Assert.True(day.StatutoryNameOnly);
        Assert.Equal("성탄절",day.HolidayName);
        Assert.True(Assert.Single(day.Entries).IsFixedWeekday);
        Assert.False(model.Days.Single(day=>day.Date==D(26)).Working);
        var path=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../artifacts/v2-output"));
        Directory.CreateDirectory(path);
        var xlsx=Path.Combine(path,"weekdays.xlsx");
        XlsxRenderer.Save(model,xlsx);
        using(var book=new XLWorkbook(xlsx))
        {
            var calendar=book.Worksheet("달력형");
            Assert.Equal("2026-12-25\n성탄절",calendar.Cell("F10").GetRichText().Text.Replace("\r",""));
            Assert.Equal("가상가람\n당직 · 고정",calendar.Cell("F11").GetString().Replace("\r",""));
            Assert.Equal("25\n성탄절",book.Worksheet("사람별").Cell("Z3").GetRichText().Text.Replace("\r",""));
            Assert.Equal("당·고정",book.Worksheet("사람별").Cell(4,26).GetString());
        }
        foreach(var form in Enum.GetValues<PdfForm>())
        {
            var layout=PdfPrintComposer.Compose(model,new(form,PaperKind.A4,PageOrientation.Landscape,PdfNameMode.Full,D(31)));
            var pdfPath=Path.Combine(path,form+".pdf");
            PdfRenderer.Save(layout.Document,pdfPath);
            using var pdf=PdfDocument.Open(pdfPath);
            var text=string.Concat(pdf.GetPages().Select(page=>page.Text));
            Assert.Contains("성탄절",text);
            Assert.Contains("가상가람",text);
            Assert.Contains("고정",text);
        }
    }
}
