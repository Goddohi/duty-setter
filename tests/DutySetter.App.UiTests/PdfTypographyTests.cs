using DutySetter.Output;
using DutySetter.Output.Pdf;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class PdfTypographyTests
{
    [Theory]
    [InlineData(PdfForm.Wall,PageOrientation.Landscape)]
    [InlineData(PdfForm.Calendar,PageOrientation.Portrait)]
    public void WrappedSharedSeatKeepsItsCommaIndentAndRoleBaseline(PdfForm form,PageOrientation orientation)
    {
        var model=OutputModel.Create(PdfMatrixTests.Golden(7).Draft,false);
        var layout=Compose(model,form,orientation);
        using var pdf=Open(layout);
        var page=pdf.GetPage(1);
        var day=PdfGoldenOracle.CalendarLetters(page,1);
        var lines=day.Where(NameInk).GroupBy(letter=>Math.Round(letter.StartBaseLine.Y,2)).OrderByDescending(row=>row.Key).ToArray();
        Assert.Equal("가하늘·다서준,",string.Concat(lines[0].Select(l=>l.Value)));
        Assert.Equal("나도윤",string.Concat(lines[1].Select(l=>l.Value)));
        Assert.Equal(lines[0].First().StartBaseLine.X,lines[1].First().StartBaseLine.X,2);
        var tag=Assert.Single(day,l=>l.Value=="주");
        Assert.Equal(lines[0].Key,tag.StartBaseLine.Y,2);
        Assert.True(tag.FontSize<lines[0].First().FontSize);
        var dayWithGap=PdfGoldenOracle.CalendarLetters(page,18).Where(NameInk).ToArray();
        Assert.Contains("라유나, 미배정",string.Join(" ",dayWithGap.GroupBy(l=>l.StartBaseLine.Y).Select(row=>string.Concat(row.Select(l=>l.Value)))));
        Assert.All(dayWithGap,l=>Assert.Equal(lines[0].First().FontSize,l.FontSize));
    }

    [Theory]
    [InlineData(PdfForm.Wall)]
    [InlineData(PdfForm.Calendar)]
    public void LightAndCrowdedDaysUseOneAssignmentFontSize(PdfForm form)
    {
        var model=OutputModel.Create(PdfMatrixTests.Golden(30).Draft,false);
        var days=model.Days.Select(day=>day.Date==D(1)?day with {Entries=[day.Entries[0]]}:day).ToArray();
        var layout=Compose(model with {Days=days},form,PageOrientation.Landscape);
        using var pdf=Open(layout);
        for(int i=0;i<pdf.NumberOfPages;i++)
        {
            var page=pdf.GetPage(i+1);
            var letters=PdfGoldenOracle.CalendarLetters(page).Where(NameInk).ToArray();
            Assert.NotEmpty(letters);
            Assert.Single(letters.Select(l=>l.FontSize).Distinct());
        }
    }

    [Fact]
    public void PersonPageKeepsNamesAtOneSizeWithASevenCharacterName()
    {
        var model=OutputModel.Create(PdfMatrixTests.Golden(7).Draft,false);
        var people=model.People.Select((p,i)=>i==0?p with {Name="가나다라온누리"}:p).ToArray();
        var layout=Compose(model with {People=people},PdfForm.Person,PageOrientation.Landscape);
        using var pdf=Open(layout);
        var page=pdf.GetPage(1);
        var names=PdfGoldenOracle.PersonNameLetters(page).ToArray();
        Assert.Contains("가나다라온누리",string.Concat(names.Select(l=>l.Value)));
        Assert.Contains("나도윤",string.Concat(names.Select(l=>l.Value)));
        Assert.Single(names.Select(l=>l.FontSize).Distinct());
    }

    private static PdfPrintLayout Compose(OutputModel model,PdfForm form,PageOrientation orientation)=>
        PdfPrintComposer.Compose(model,new(form,PaperKind.A4,orientation,PdfNameMode.Full,new(2026,12,20)));

    private static PdfDocument Open(PdfPrintLayout layout)=>PdfDocument.Open(PdfRenderer.Render(layout.Document));

    private static bool NameInk(Letter letter)
    {
        var (r,g,b)=letter.Color.ToRGBValues();
        return Near(r,27)&&Near(g,31)&&Near(b,39)||Near(r,180)&&Near(g,35)&&Near(b,26);
    }

    private static bool Near(double value,int channel)=>Math.Abs(value-channel/255d)<.001;
}
