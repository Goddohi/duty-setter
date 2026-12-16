using DutySetter.Output;
using DutySetter.Output.Pdf;
using UglyToad.PdfPig;
using Xunit.Sdk;

namespace DutySetter.App.UiTests;

public class PdfOracleMutationTests
{
    [Theory]
    [InlineData(PdfForm.Wall)]
    [InlineData(PdfForm.Calendar)]
    [InlineData(PdfForm.Person)]
    public void SameDayShiftSwapOrSwappedPersonTitlesFailVerification(PdfForm form)
    {
        var fixture=PdfMatrixTests.Golden(7);
        var options=new PdfPrintSettings(form,PaperKind.A4,PageOrientation.Landscape,PdfNameMode.Full,new(2026,12,17));
        string solo=fixture.Settings.Workers[1].Id,night=fixture.Settings.Workers[5].Id;
        var draft=form==PdfForm.Person?fixture.Draft:fixture.Draft with {Cells=fixture.Draft.Cells.Select(cell=>
            cell.Date.Day==1?cell with {WorkerId=cell.WorkerId==solo?night:cell.WorkerId==night?solo:cell.WorkerId}:cell).ToArray()};
        var layout=PdfPrintComposer.Compose(OutputModel.Create(draft,false),options);
        TextPrim Swap(TextPrim text)
        {
            bool matches=form==PdfForm.Person&&text.Text is "나도윤" or "바지우";
            if(!matches)return text;
            return text with {Text=text.Text.Replace("나도윤","임시",StringComparison.Ordinal)
                .Replace("바지우","나도윤",StringComparison.Ordinal).Replace("임시","바지우",StringComparison.Ordinal)};
        }
        var mutated=new OutputDocument(layout.Document.Pages.Select(p=>p with {Texts=p.Texts.Select(Swap).ToArray()}).ToArray());
        using var pdf=PdfDocument.Open(PdfRenderer.Render(mutated));
        Assert.Throws<EqualException>(()=>PdfGoldenOracle.Verify(pdf,form,fixture,PdfNameMode.Full));
    }
}
