using System.Printing;
using System.Windows.Controls;
using System.Windows.Documents;
using Microsoft.Win32;
using DutySetter.Domain.Model;
using DutySetter.Output;
using DutySetter.Output.Layout;
using DutySetter.Output.Pdf;
namespace DutySetter.App.Views;

public sealed record PrintDestination(string Name,OutputOptions Options,PageMargins Margins,Action<FixedDocument> Send)
{
    public string? DriverName {get;init;}
    public bool WritesPdf=>string.Equals(DriverName,"Microsoft Print To PDF",StringComparison.OrdinalIgnoreCase)
        ||string.Equals(DriverName,"Hancom PDF",StringComparison.OrdinalIgnoreCase);
}

/// <summary>Only the native dialogs are replaceable; layout and export use the production renderers.</summary>
public sealed class PrintOutputService
{
    public Func<OutputModel,PrintDestination?> SelectPrinter {get;set;}=ChoosePrinter;
    public Func<OutputModel,string?> SelectPdfPath {get;set;}=ChoosePdfPath;
    public Func<OutputModel,OutputDocument> LayoutOperation {get;set;}=model=>PageLayouter.Layout(model);
    public event Action<string>? PdfSaved;
    public async Task PrintAsync(OutputModel model)
    {
        var destination=SelectPrinter(model);if(destination is null)return;
        var actual=model with {Options=destination.Options};
        // Virtual PDF drivers may discard WPF drawing-text runs (including their fonts).
        // Use the same embedded-font writer as PDF export instead of that lossy conversion.
        if(destination.WritesPdf){await SavePdfAsync(actual);return;}
        var m=destination.Margins;
        var pages=await Task.Run(()=>PageLayouter.Layout(actual,PageMargins.ForPrinter(m.Left,m.Top,m.Right,m.Bottom)));
        destination.Send(FixedDocumentRenderer.Create(pages));
    }
    public async Task SavePdfAsync(OutputModel model)
    {
        var path=SelectPdfPath(model);if(path is null)return;
        var pages=await Task.Run(()=>LayoutOperation(model));await Task.Run(()=>PdfRenderer.Save(pages,path));PdfSaved?.Invoke(path);
    }
    public async Task SavePreparedPdfAsync(OutputModel model,byte[] bytes)
    {
        var path=SelectPdfPath(model);if(path is null)return;
        await Task.Run(()=>PdfRenderer.SaveBytes(bytes,path));PdfSaved?.Invoke(path);
    }
    public async Task PrintPreparedAsync(OutputModel model,PreparedPdf prepared)
    {
        var destination=SelectMatchingPrinter(model);if(destination is null)return;
        if(destination.WritesPdf){await SavePreparedPdfAsync(model,prepared.Bytes);return;}
        destination.Send(FixedDocumentRenderer.CreateFromPdfPages(prepared.Layout.Document,prepared.Pages,destination.Margins));
    }
    public async Task PrintWithFallbackFontAsync(OutputModel model,PdfPrintSettings settings)
    {
        var destination=SelectMatchingPrinter(model);if(destination is null)return;
        if(destination.WritesPdf)throw new InvalidOperationException("이 PDF 프린터에는 맑은 고딕이 필요합니다. 일반 프린터를 선택해 주세요.");
        var layout=await Task.Run(()=>PdfPrintComposer.Compose(model,settings));
        destination.Send(FixedDocumentRenderer.Create(layout.Document,destination.Margins));
    }
    private PrintDestination? SelectMatchingPrinter(OutputModel model)
    {
        var destination=SelectPrinter(model);
        if(destination is not null&&(destination.Options.Paper!=model.Options.Paper||destination.Options.Orientation!=model.Options.Orientation))
            throw new InvalidOperationException("용지와 방향은 미리보기에서 바꾼 뒤 인쇄해 주세요.");
        return destination;
    }
    private static string? ChoosePdfPath(OutputModel model)
    {
        var dialog=new SaveFileDialog{Title="PDF 저장",FileName=model.Title+".pdf",Filter="PDF 파일|*.pdf",DefaultExt=".pdf",OverwritePrompt=true};
        return dialog.ShowDialog()==true?dialog.FileName:null;
    }
    private static PrintDestination? ChoosePrinter(OutputModel model)
    {
        var dialog=new PrintDialog{PrintTicket=new PrintTicket{PageMediaSize=new(model.Options.Paper==PaperKind.A4?PageMediaSizeName.ISOA4:PageMediaSizeName.ISOA3),PageOrientation=model.Options.Orientation==DutySetter.Domain.Model.PageOrientation.Landscape?System.Printing.PageOrientation.Landscape:System.Printing.PageOrientation.Portrait}};
        if(dialog.ShowDialog()!=true)return null;
        var ticket=dialog.PrintTicket;var name=ticket.PageMediaSize?.PageMediaSizeName;
        if(name is not (PageMediaSizeName.ISOA4 or PageMediaSizeName.ISOA3))throw new InvalidOperationException("A4 또는 A3 용지를 선택해 주세요.");
        var options=model.Options with {Paper=name==PageMediaSizeName.ISOA3?PaperKind.A3:PaperKind.A4,Orientation=ticket.PageOrientation==System.Printing.PageOrientation.Portrait?DutySetter.Domain.Model.PageOrientation.Portrait:DutySetter.Domain.Model.PageOrientation.Landscape};
        var (width,height)=PageLayouter.PaperSize(options.Paper,options.Orientation);
        var area=dialog.PrintQueue.GetPrintCapabilities(ticket).PageImageableArea;
        var margins=area is null?PageMargins.Default:new PageMargins(
            Math.Max(0,area.OriginWidth*.75),Math.Max(0,area.OriginHeight*.75),
            Math.Max(0,width-(area.OriginWidth+area.ExtentWidth)*.75),Math.Max(0,height-(area.OriginHeight+area.ExtentHeight)*.75));
        return new(dialog.PrintQueue.Name,options,margins,document=>dialog.PrintDocument(document.DocumentPaginator,model.Title))
            {DriverName=dialog.PrintQueue.QueueDriver?.Name};
    }
}
