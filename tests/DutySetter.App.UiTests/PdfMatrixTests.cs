using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using DutySetter.App.Simple;
using DutySetter.App.Views;
using DutySetter.Output;
using DutySetter.Output.Pdf;
using DutySetter.Storage;
using UglyToad.PdfPig;
using static DutySetter.App.UiTests.Step5Fixtures;
namespace DutySetter.App.UiTests;

public class PdfMatrixTests
{
    internal sealed record Seat(int Day,int Role,int[] People);
    internal sealed record Case(Settings Settings,StartPositions Positions,DraftRoster Draft,string[] Names,IReadOnlyList<Seat> Seats);
    // Source truth is a fixed duty table and fixed team/start tables, never a product generator/layout.
    internal static Case Golden(int count)
    {
        string[] names=count==30?"가나다라마바사아자차카타파하거너더러머버서어저처커터퍼허고노".Select(c=>c+"가상").ToArray():new[]{"가하늘","나도윤","다서준","라유나","마민재","바지우","사나래"}.Take(count).ToArray();
        var source=Basic(count) with {Workers=Basic(count).Workers.Select((w,i)=>w with {Name=names[i]}).ToArray()};
        var card=SimpleSettingsMapper.Preset(SimpleDay.Weekday,count==6?ShiftPreset.Duty:ShiftPreset.Three);if(count!=6)card=card with {Shifts=card.Shifts.Select(s=>s with {Count=count==7?2:6}).ToArray()};
        var mapped=SimpleSettingsMapper.Write(source,EmptyPositions,[card],new(false,false,false),false,ScheduleGrouping.AllTogether);var s=mapped.Settings;
        if(count==6)s=s with {DayClasses=s.DayClasses.Select(d=>d with {Working=d.Class is DayClass.Weekday or DayClass.Saturday}).ToArray()};
        if(count==7)s=s with {Rules=s.Rules.Append(Rule(RuleKind.WorkRelation,new WorkRelationParams(RelationKind.Together,s.Workers[0].Id,s.Workers[2].Id,new(2026,12,1),new(2027,2,28)){SharedSlot=true},Severity.Required)).ToArray()};
        var seats=new List<Seat>();
        if(count==6)
        {
            int[] duty=[0,1,2,3,4,-1,5,0,1,2,3,4,-1,5,0,1,2,3,4,-1,5,0,1,2,-1,3,-1,4,5,0,1];
            for(int day=1;day<=31;day++)if(duty[day-1]>=0)seats.Add(new(day,0,[duty[day-1]]));Assert.Equal(26,seats.Count);
        }
        else if(count==7)
        {
            for(int day=1;day<=31;day++){seats.Add(new(day,0,[0,2]));seats.Add(new(day,0,[1]));seats.Add(new(day,1,[3]));seats.Add(new(day,1,day==18?[]:[4]));seats.Add(new(day,2,[5]));seats.Add(new(day,2,[6]));}Assert.Equal(186,seats.Count);
        }
        else
        {
            int[] starts=[0,18,6,24,12,0,18,6,24,12,0,18,6,24,12,0,18,6,24,12,0,18,6,24,12,0,18,6,24,12,0];
            for(int day=1;day<=31;day++)for(int slot=0;slot<18;slot++)seats.Add(new(day,slot/6,[(starts[day-1]+slot)%30]));Assert.Equal(558,seats.Count);
        }
        var cells=seats.SelectMany(seat=>seat.People.Length==0?new[]{new RosterCell(D(seat.Day),null,s.Tracks[seat.Role].QueueShiftTypeId,s.Tracks[seat.Role].Id,CellState.Unfilled,CellOrigin.Generated)}:seat.People.Select(i=>new RosterCell(D(seat.Day),s.Workers[i].Id,s.Tracks[seat.Role].QueueShiftTypeId,s.Tracks[seat.Role].Id,CellState.Shift,CellOrigin.Generated))).ToArray();
        return new(s,mapped.Positions,new("2026-12",cells,new(s,mapped.Positions,[],42,new([],[])),mapped.Positions,[],[],new(OutputLayout.Calendar,PaperKind.A4,PageOrientation.Landscape,null,new Dictionary<string,string>())),names,seats);
    }
    public static IEnumerable<object[]> Combinations(){foreach(var form in Enum.GetValues<PdfForm>())foreach(var paper in Enum.GetValues<PaperKind>())foreach(var direction in Enum.GetValues<PageOrientation>())foreach(int count in new[]{6,7,30})foreach(var names in Enum.GetValues<PdfNameMode>())yield return [form,paper,direction,count,names];}
    [Theory][MemberData(nameof(Combinations))]
    public Task ActualPreviewButtonsExportEveryGoldenAssignmentAndRenderAllPages(PdfForm form,PaperKind paper,PageOrientation direction,int count,PdfNameMode names)=>UiThread.Run(async()=>{
        var fixture=Golden(count);var w=await Window(fixture.Settings,fixture.Positions);try{
            await new JsonStore(w.Session.Root).SaveAsync("drafts/2026-12.json",fixture.Draft);Assert.True(await w.Roster.OpenMonthAsync("2026-12"));w.Navigate("Roster");var page=(SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content;await page.Ready;
            var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../../artifacts/pdf-redesign",$"{form}-{paper}-{direction}-{count}-{names}"));Directory.CreateDirectory(root);var path=Path.Combine(root,"근무표.pdf");page.Printing.SelectPdfPath=_=>path;page.Printing.SelectPrinter=_=>null;
            UiThread.Click(w,"PrintRoster");for(int i=0;i<200&&!AppModal.IsOpen(w)&&!page.LastOperation.IsCompleted;i++)await Task.Delay(10);var preview=UiThread.Find<PrintPreviewPanel>(w,"PrintPreviewPanel");
            UiThread.Find<ComboBox>(w,"PdfForm").SelectedValue=form.ToString();UiThread.Find<ComboBox>(w,"PdfPaper").SelectedValue=paper.ToString();UiThread.Find<ComboBox>(w,"PdfOrientation").SelectedValue=direction.ToString();UiThread.Find<ComboBox>(w,"PdfNames").SelectedValue=names.ToString();await preview.LastUpdate;
            Assert.NotNull(preview.Prepared);UiThread.Find<ComboBox>(w,"PdfOutputMethod").SelectedValue="Pdf";UiThread.Click(w,"SavePreviewPdf");await preview.LastOperation;Assert.Equal(preview.Prepared.Bytes,File.ReadAllBytes(path));
            using var pdf=PdfDocument.Open(path);Assert.Equal(preview.Prepared.Pages.Count,pdf.NumberOfPages);
            if(form==PdfForm.Wall&&paper==PaperKind.A4&&direction==PageOrientation.Landscape&&count==6)Assert.Equal(1,pdf.NumberOfPages);
            for(int index=0;index<pdf.NumberOfPages;index++)
            {
                var actual=pdf.GetPage(index+1);Assert.NotEmpty(actual.Letters);Assert.All(actual.Letters,l=>Assert.True(l.GlyphRectangle.Left>=-1&&l.GlyphRectangle.Right<=actual.Width+1&&l.GlyphRectangle.Bottom>=-1&&l.GlyphRectangle.Top<=actual.Height+1));
                File.WriteAllBytes(Path.Combine(root,$"page-{index+1:00}.png"),preview.Prepared.Pages[index].Png);
            }
            PdfGoldenOracle.Verify(pdf,form,fixture,names);UiThread.Click(w,"ClosePrintPreview");await page.LastOperation;
        }finally{if(AppModal.IsOpen(w))UiThread.Click(w,"ClosePrintPreview");w.Close();}
    });
}
