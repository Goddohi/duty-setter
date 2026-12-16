using DutySetter.App.Simple;
using DutySetter.Output;
using DutySetter.Output.Pdf;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class PdfQaRegressionTests
{
    [Theory]
    [InlineData(30)]
    [InlineData(100)]
    public void ManyTypesFitAPortraitPersonTableAndHaveVisibleTotals(int count)
    {
        var fixture=PdfMatrixTests.Golden(6);
        var types=Enumerable.Range(1,count).Select(i=>Shift($"qa-type-{i}") with {Name=$"가상유형{i:00}",ShortLabel=$"형{i-1:00}"}).ToArray();
        var settings=fixture.Settings with {ShiftTypes=types,Tracks=[],Rules=[]};
        Assert.Empty(DutySetter.Domain.Validation.SettingsValidator.ValidateStored(settings));
        var cells=types.Take(30).Select((t,index)=>fixture.Draft.Cells.First() with {Date=D(index+1),ShiftTypeId=t.Id,TrackId=null}).ToArray();
        using var pdf=Render(OutputModel.Create(fixture.Draft with {Snapshot=fixture.Draft.Snapshot with {Settings=settings},Cells=cells},false),PdfForm.Person,PageOrientation.Portrait,evidence:$"person-{count}-types");
        var text=PagesInsidePaper(pdf);
        Assert.Contains("가하늘",text);
        Assert.Contains("형00",text);
        Assert.Contains("형29",text);
        for(int i=1;i<=count;i++)Assert.Contains($"가상유형{i:00} {(i<=30?1:0)}회",text);
    }

    [Fact]
    public void CollidingSecondAndLastCharactersStillMapToDistinctVisibleAliases()
    {
        var fixture=PdfMatrixTests.Golden(6);
        string[] names=["가민수","가민지","가수현"];
        var settings=fixture.Settings with {Workers=fixture.Settings.Workers.Take(3).Select((w,i)=>w with {Name=names[i]}).ToArray()};
        using var pdf=Render(OutputModel.Create(fixture.Draft with {Snapshot=fixture.Draft.Snapshot with {Settings=settings},Cells=fixture.Draft.Cells.Take(3).ToArray()},false),PdfForm.Wall,names:PdfNameMode.Surname);
        var text=pdf.GetPage(1).Text;
        Assert.Contains("1가수2가지3가현",text);
        Assert.Contains("가수 = 가민수 · 가지 = 가민지 · 가현 = 가수현",text);
    }

    [Fact]
    public void TwoMissingRolesForAll31DaysArePrintedOnceAndWithinPaper()
    {
        var fixture=PdfMatrixTests.Golden(7);
        var cells=Enumerable.Range(1,31).SelectMany(day=>new[]{0,2}.Select(role=>
            new RosterCell(D(day),null,fixture.Settings.Tracks[role].QueueShiftTypeId,fixture.Settings.Tracks[role].Id,CellState.Unfilled,CellOrigin.Generated))).ToArray();
        using var pdf=Render(OutputModel.Create(fixture.Draft with {Cells=cells},false),PdfForm.Person,evidence:"person-62-shortages");
        var text=PagesInsidePaper(pdf);
        Assert.Contains("가하늘",text);
        Assert.Contains("사나래",text);
        Assert.All(pdf.GetPages().Where(page=>page.Text.Contains("미배정:")),page=>
        {
            Assert.Contains("미배정 내역",page.Text);
            Assert.DoesNotContain("가하늘",page.Text);
        });
        var details=System.Text.RegularExpressions.Regex.Matches(text,@"미배정: 12월 ([0-9]+)일[(][일월화수목금토][)] (주|야) 1자리");
        Assert.Equal(62,details.Count);
        foreach(int day in Enumerable.Range(1,31))
        {
            Assert.Single(details,m=>m.Groups[1].Value==day.ToString()&&m.Groups[2].Value=="주");
            Assert.Single(details,m=>m.Groups[1].Value==day.ToString()&&m.Groups[2].Value=="야");
        }
    }

    [Theory]
    [InlineData(PdfForm.Wall)]
    [InlineData(PdfForm.Calendar)]
    [InlineData(PdfForm.Person)]
    public void LeaveIsShownWithoutAddingAWorkedShift(PdfForm form)
    {
        var fixture=PdfMatrixTests.Golden(6);
        var leave=fixture.Draft.Cells.First() with {State=CellState.LeaveBlank};
        using var pdf=Render(OutputModel.Create(fixture.Draft with {Cells=[leave]},false),form,evidence:$"{form}-leave");
        var page=pdf.GetPage(1);
        if(form==PdfForm.Person)
        {
            var name=page.Letters.First(l=>l.Value=="가");
            Assert.Equal("가하늘휴00",Line(page,name.StartBaseLine.Y,5));
        }
        else
        {
            Assert.Contains("가하늘 (휴가)",page.Text);
            Assert.DoesNotContain("가하늘 1회",page.Text);
        }
    }

    [Theory]
    [InlineData(PdfForm.Wall)]
    [InlineData(PdfForm.Calendar)]
    [InlineData(PdfForm.Person)]
    public void WeekdayAndSaturdayHaveTheirOwnTimes(PdfForm form)
    {
        var mapped=SimpleSettingsMapper.Write(Basic(3),EmptyPositions,
            [SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Three),SimpleSettingsMapper.Preset(SimpleDay.Saturday,ShiftPreset.Two)],
            new(false,false,false),grouping:ScheduleGrouping.Separate);
        var source=PdfMatrixTests.Golden(6).Draft;
        var cells=new[]{(Day:1,Type:0,Worker:"A"),(Day:1,Type:2,Worker:"B"),(Day:5,Type:3,Worker:"A"),(Day:5,Type:4,Worker:"B")}
            .Select(a=>new RosterCell(D(a.Day),I(a.Worker),mapped.Settings.ShiftTypes[a.Type].Id,null,CellState.Shift,CellOrigin.Generated)).ToArray();
        var draft=source with {Snapshot=source.Snapshot with {Settings=mapped.Settings},Cells=cells};
        using var pdf=Render(OutputModel.Create(draft,false),form,evidence:$"{form}-weekday-saturday-times");
        var text=string.Concat(pdf.GetPages().Select(p=>p.Text));
        Assert.Contains("평일 주간 07:00–15:00",text);
        Assert.Contains("토요일 주간 08:00–20:00",text);
        Assert.Contains("평일 야간 23:00–07:00",text);
        Assert.Contains("토요일 야간 20:00–08:00",text);
        if(form==PdfForm.Wall)Assert.Equal(1,pdf.NumberOfPages);
        if(form!=PdfForm.Person)
        {
            Assert.Contains("1주1A야1B",text);
            Assert.Contains("5주2A야2B",text);
        }
        else
        {
            Assert.Contains("A주1주2",text);
            Assert.Contains("B야1야2",text);
        }
    }

    private static string Line(Page page,double baseline,double tolerance)=>
        string.Concat(page.Letters.Where(l=>Math.Abs(l.StartBaseLine.Y-baseline)<tolerance)
            .OrderBy(l=>l.StartBaseLine.X).Select(l=>l.Value)).Replace(" ","",StringComparison.Ordinal);

    private static string PagesInsidePaper(PdfDocument pdf)
    {
        Assert.True(pdf.NumberOfPages>1);
        foreach(var page in pdf.GetPages())
        {
            Assert.All(page.Letters,l=>Assert.True(l.GlyphRectangle.Left>=0&&l.GlyphRectangle.Right<=page.Width
                &&l.GlyphRectangle.Bottom>=0&&l.GlyphRectangle.Top<=page.Height));
        }
        return string.Concat(pdf.GetPages().Select(page=>page.Text));
    }

    private static PdfDocument Render(OutputModel model,PdfForm form,PageOrientation orientation=PageOrientation.Landscape,
        PdfNameMode names=PdfNameMode.Full,string? evidence=null)
    {
        var bytes=PdfRenderer.Render(PdfPrintComposer.Compose(model,new(form,PaperKind.A4,orientation,names,new(2026,12,17))).Document);
        if(evidence is not null)
        {
            var folder=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../../artifacts/qa-2026-12-17/pdf",evidence));
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder,"근무표.pdf"),bytes);
            var pages=WindowsPdfRasterizer.Render(bytes,1);
            for(int i=0;i<pages.Count;i++)File.WriteAllBytes(Path.Combine(folder,$"page-{i+1:00}.png"),pages[i].Png);
        }
        return PdfDocument.Open(bytes);
    }
}
