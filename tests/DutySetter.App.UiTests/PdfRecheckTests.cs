using DutySetter.Output;
using DutySetter.Output.Pdf;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class PdfRecheckTests
{
    [Fact]
    public void GeneratedCodesDoNotReuseExistingCodesOrCombineMissingTypes()
    {
        var fixture=PdfMatrixTests.Golden(6);
        ShiftType[] types=
        [
            Shift("fake-early",8,"07:00","15:00") with {Name="가상 주간",ShortLabel="주"},
            Shift("fake-late",8,"15:00","23:00") with {Name="가상 저녁",ShortLabel="주"},
            Shift("fake-extra",8,"11:00","19:00") with {Name="가상 별도",ShortLabel="주1"}
        ];
        var settings=fixture.Settings with {ShiftTypes=types,Tracks=[],Rules=[]};
        var cells=new List<RosterCell>
        {
            Assigned(1,types[0],0),
            Assigned(1,types[1],1),
            Assigned(1,types[2],2),
            Unfilled(2,types[0]),
            Unfilled(2,types[2])
        };
        using var pdf=Render(Draft(settings,cells),PdfForm.Person,"unique-codes");
        var page=Assert.Single(pdf.GetPages());
        Assert.Contains("주2가상 주간",page.Text);
        Assert.Contains("주3가상 저녁",page.Text);
        Assert.Contains("주1가상 별도",page.Text);
        Assert.Contains("가하늘주2",page.Text);
        Assert.Contains("나도윤주3",page.Text);
        Assert.Contains("다서준주1",page.Text);
        Assert.Contains("미배정: 12월 2일(수) 주2 1자리",page.Text);
        Assert.Contains("미배정: 12월 2일(수) 주1 1자리",page.Text);
        Assert.DoesNotContain("2자리",page.Text);
        CheckPage(page);
    }

    [Fact]
    public void WallShowsTheAppliedDutyCodeEvenOnAnExceptionDate()
    {
        var fixture=PdfMatrixTests.Golden(6);
        ShiftType[] types=[
            Shift("fake-week",24,"09:00","09:00") with {Name="평일 당직",ShortLabel="당"},
            Shift("fake-sat",24,"08:00","08:00") with {Name="토요일 당직",ShortLabel="당"}
        ];
        var weekday=fixture.Settings.Tracks[0] with {Name="평일 당직",DayClasses=[DayClass.Weekday],QueueShiftTypeId=types[0].Id};
        var saturday=weekday with {Id=I("fake-saturday"),Name="토요일 당직",DayClasses=[DayClass.Saturday],QueueShiftTypeId=types[1].Id};
        var settings=fixture.Settings with {ShiftTypes=types,Tracks=[weekday,saturday],Rules=[],
            DateExceptions=[new(D(5),DateExceptionKind.Work,[weekday.Id],[])]};
        using var pdf=Render(Draft(settings,
            [Assigned(5,types[0],0) with {TrackId=weekday.Id},Assigned(12,types[1],1) with {TrackId=saturday.Id}]),PdfForm.Wall,"wall-duty-override");
        var page=Assert.Single(pdf.GetPages());
        Assert.Equal("당1가하늘",Read(PdfGoldenOracle.CalendarLetters(page,5)));
        Assert.Equal("당2나도윤",Read(PdfGoldenOracle.CalendarLetters(page,12)));
        Assert.Contains("당1 평일 당직 09:00–09:00",page.Text);
        Assert.Contains("당2 토요일 당직 08:00–08:00",page.Text);
        CheckPage(page);
    }

    [Fact]
    public void EveryTotalsSheetNamesItsPersonAndKeepsEachTypeWithItsCount()
    {
        var fixture=PdfMatrixTests.Golden(6);
        string prefix="가상상세근무유형"+new string('가',34);
        var types=Enumerable.Range(1,100).Select(i=>Shift($"fake-type-{i:00}") with {Name=$"{prefix}{i:000}",ShortLabel=$"형{i-1:00}"}).ToArray();
        var settings=fixture.Settings with {Workers=fixture.Settings.Workers.Take(2).ToArray(),ShiftTypes=types,Tracks=[],Rules=[]};
        using var pdf=Render(Draft(settings,[Assigned(1,types[0],0),Assigned(30,types[99],1)]),PdfForm.Person,"readable-type-totals");
        var seen=new HashSet<(string Person,int Type)>();
        var personSheets=new Dictionary<string,HashSet<int>>{{"가하늘",[]},{"나도윤",[]}};
        var totals=pdf.GetPages().Where(p=>p.Text.Contains("유형별 근무 횟수",StringComparison.Ordinal)).ToArray();
        Assert.True(totals.Length>=2);
        foreach(var page in totals)
        {
            CheckPage(page);
            string? current=null;int items=0;
            foreach(var row in Lines(page).SkipWhile(l=>!l.Contains("담당자:",StringComparison.Ordinal)))
            {
                if(row.StartsWith("담당자:",StringComparison.Ordinal))
                {
                    current=row.Contains("가하늘",StringComparison.Ordinal)?"가하늘":"나도윤";
                    Assert.Equal($"담당자: {current} · 총 1회",row);
                    continue;
                }
                if(row.Contains("출력",StringComparison.Ordinal))continue;
                Assert.NotNull(current);
                foreach(var item in row.Split(" · ",StringSplitOptions.RemoveEmptyEntries))
                {
                    var match=System.Text.RegularExpressions.Regex.Match(item,$"^{prefix}([0-9]{{3}}) ([01])회$");
                    Assert.True(match.Success,$"Unreadable item on sheet {page.Number}: {item}");
                    int type=int.Parse(match.Groups[1].Value);
                    Assert.InRange(type,1,100);
                    Assert.Equal(current=="가하늘"&&type==1||current=="나도윤"&&type==100?"1":"0",match.Groups[2].Value);
                    Assert.True(seen.Add((current,type)));
                    personSheets[current].Add(page.Number);
                    items++;
                }
            }
            Assert.True(items>0,$"No readable totals on sheet {page.Number}");
        }
        Assert.Equal(200,seen.Count);
        Assert.All(personSheets.Values,sheets=>Assert.True(sheets.Count>=2));
    }

    [Fact]
    public void NinetyMissingSeatsFitOnePersonTableAndPreserveThreeCounts()
    {
        var fixture=PdfMatrixTests.Golden(30);
        ShiftType[] types=[
            Shift("fake-morning") with {ShortLabel="형01"},
            Shift("fake-evening") with {ShortLabel="형02"},
            Shift("fake-night") with {ShortLabel="형03"}
        ];
        var settings=fixture.Settings with {ShiftTypes=types,Tracks=[],Rules=[]};
        var slots=types.SelectMany(t=>Enumerable.Repeat(Unfilled(1,t),30)).ToArray();
        using var pdf=Render(Draft(settings,slots),PdfForm.Person,"ninety-missing-seats",PageOrientation.Landscape);
        Assert.Equal(2,pdf.NumberOfPages);
        var final=pdf.GetPage(2);
        foreach(var page in pdf.GetPages())CheckPage(page);
        Assert.Contains("미배정형01×30/형02×30/형03×3030303090",final.Text);
        Assert.Contains("미배정: 12월 1일(화) 형01 30자리",final.Text);
        Assert.Contains("미배정: 12월 1일(화) 형02 30자리",final.Text);
        Assert.Contains("미배정: 12월 1일(화) 형03 30자리",final.Text);
    }

    [Theory]
    [InlineData(PdfForm.Wall,false)]
    [InlineData(PdfForm.Calendar,true)]
    [InlineData(PdfForm.Person,false)]
    public void HundredCharacterTitleAndStatusFitTogetherOnEverySheet(PdfForm form,bool confirmed)
    {
        var fixture=PdfMatrixTests.Golden(30);
        const string part="가상교대운영기록용";
        string title=string.Concat(Enumerable.Repeat(part,11))+"표";
        Assert.Equal(100,title.Length);
        var model=OutputModel.Create(fixture.Draft with {Output=fixture.Draft.Output with {Title=title}},confirmed);
        using var pdf=Render(model,form,$"{form}-long-title");
        foreach(var page in pdf.GetPages())
        {
            CheckPage(page);
            string status=confirmed?"확정":"초안 · 미확정";
            int titleIndex=page.Text.IndexOf(title,StringComparison.Ordinal);
            Assert.True(titleIndex>=0);
            int statusIndex=page.Text.IndexOf(status,titleIndex+title.Length,StringComparison.Ordinal);
            Assert.True(statusIndex>=0);
            var titleGlyphs=page.Letters.Skip(titleIndex).Take(title.Length).ToArray();
            var statusGlyphs=page.Letters.Skip(statusIndex).Take(status.Length).ToArray();
            Assert.True(titleGlyphs.Select(l=>Math.Round(l.StartBaseLine.Y,2)).Distinct().Count()>1);
            Assert.All(titleGlyphs,l=>Assert.DoesNotContain(statusGlyphs,state=>
            {
                var a=l.GlyphRectangle;var b=state.GlyphRectangle;
                return a.Left<b.Right&&b.Left<a.Right&&a.Bottom<b.Top&&b.Bottom<a.Top;
            }));
        }
    }

    [Theory]
    [InlineData(PdfForm.Wall)]
    [InlineData(PdfForm.Calendar)]
    public void SimilarLongHolidaysKeepTheirFullNamesAndTheirDates(PdfForm form)
    {
        var fixture=PdfMatrixTests.Golden(6);
        const string first="가상공통이름으로시작하는정기점검과운영지원휴일하나",second="가상공통이름으로시작하는정기점검과운영지원휴일둘";
        var model=OutputModel.Create(fixture.Draft,false);
        var days=model.Days.Select(day=>day.Date.Day==5?day with {HolidayName=first}:day.Date.Day==12?day with {HolidayName=second}:day).ToArray();
        using var pdf=Render(model with {Days=days},form,$"{form}-long-holiday");
        var page=Assert.Single(pdf.GetPages());
        Assert.Contains($"12월 5일(토) 휴일: {first}",page.Text);
        Assert.Contains($"12월 12일(토) 휴일: {second}",page.Text);
        Assert.Contains("휴일*",page.Text);
        CheckPage(page);
    }

    [Theory]
    [InlineData(PdfForm.Wall,false)]
    [InlineData(PdfForm.Calendar,false)]
    [InlineData(PdfForm.Wall,true)]
    public void FiftyCharacterNameAndSharedSeatRemainReadableAtSevenPoints(PdfForm form,bool continueOnNextSheet)
    {
        var fixture=PdfMatrixTests.Golden(7);
        string longName=new string('가',48)+"나빛";
        string partner=continueOnNextSheet?new string('다',48)+"별빛":"다서준";
        var settings=fixture.Settings with {Workers=fixture.Settings.Workers.Select((w,i)=>i==0?w with {Name=longName}:i==2?w with {Name=partner}:w).ToArray()};
        var draft=fixture.Draft with {Snapshot=fixture.Draft.Snapshot with {Settings=settings},Cells=fixture.Draft.Cells.Where(c=>c.Date.Day<=2).ToArray()};
        using var pdf=Render(OutputModel.Create(draft,false),form,$"{form}-long-shared-name"+(continueOnNextSheet?"-continued":""),
            continueOnNextSheet?PageOrientation.Landscape:PageOrientation.Portrait);
        if(continueOnNextSheet)Assert.True(pdf.NumberOfPages>=2);
        var lettering=new List<Letter>();
        var members=new List<Letter>();
        foreach(var page in pdf.GetPages())
        {
            CheckPage(page);
            var day=PdfGoldenOracle.CalendarLetters(page,1).ToArray();
            Assert.Contains(day,l=>l.Value is "주" or "저" or "야"&&!PdfGoldenOracle.NameInk(l));
            var names=day.Where(PdfGoldenOracle.NameInk).ToArray();
            Assert.All(names,l=>Assert.True(l.FontSize>=7));
            lettering.AddRange(names);
            foreach(var row in names.GroupBy(l=>Math.Round(l.StartBaseLine.Y,2)))
            {
                var line=row.OrderBy(l=>l.StartBaseLine.X).ToArray();
                if(PdfGoldenOracle.HasSharedSeatMark(page,line[0]))members.AddRange(line);
            }
        }
        var text=Read(lettering);
        Assert.Equal(longName+partner+",",Read(members));
        Assert.Contains(longName+partner,text);
        Assert.Contains("나도윤",text);
    }

    private static RosterCell Assigned(int day,ShiftType type,int index)=>new(D(day),I(((char)('A'+index)).ToString()),type.Id,null,CellState.Shift,CellOrigin.Generated);
    private static RosterCell Unfilled(int day,ShiftType type)=>new(D(day),null,type.Id,null,CellState.Unfilled,CellOrigin.Generated);
    private static OutputModel Draft(Settings settings,IReadOnlyList<RosterCell> cells)
    {
        var draft=PdfMatrixTests.Golden(6).Draft;
        return OutputModel.Create(draft with {Snapshot=draft.Snapshot with {Settings=settings},Cells=cells},false);
    }
    private static string Read(IEnumerable<Letter> letters)=>string.Concat(letters.Select(l=>l.Value));
    private static IEnumerable<string> Lines(Page page)=>page.Letters.GroupBy(l=>Math.Round(l.StartBaseLine.Y,2))
        .OrderByDescending(row=>row.Key).Select(row=>Read(row.OrderBy(l=>l.StartBaseLine.X)).Trim());
    private static void CheckPage(Page page)
    {
        var outside=page.Letters.FirstOrDefault(l=>l.GlyphRectangle.Left<0||l.GlyphRectangle.Right>page.Width||l.GlyphRectangle.Bottom<0||l.GlyphRectangle.Top>page.Height);
        Assert.True(outside is null,$"A glyph is outside sheet {page.Number}: {outside}");
    }
    private static PdfDocument Render(OutputModel model,PdfForm form,string evidence,PageOrientation orientation=PageOrientation.Portrait)
    {
        var bytes=PdfRenderer.Render(PdfPrintComposer.Compose(model,new(form,PaperKind.A4,orientation,PdfNameMode.Full,new(2026,12,17))).Document);
        var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../../artifacts/qa-pdf-recheck",evidence));
        Directory.CreateDirectory(root);
        File.WriteAllBytes(Path.Combine(root,"근무표.pdf"),bytes);
        var pages=WindowsPdfRasterizer.Render(bytes,1);
        for(int i=0;i<pages.Count;i++)File.WriteAllBytes(Path.Combine(root,$"page-{i+1:00}.png"),pages[i].Png);
        return PdfDocument.Open(bytes);
    }
}
