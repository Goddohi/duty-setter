using DutySetter.Domain.Model;
namespace DutySetter.Output.Pdf;
public enum PdfForm { Wall,Calendar,Person }
public enum PdfNameMode { Full,Surname }
// Runtime print choices deliberately do not extend the persisted Settings/OutputOptions schema.
public sealed record PdfPrintSettings(PdfForm Form,PaperKind Paper,PageOrientation Orientation,PdfNameMode Names,DateOnly PrintedOn);
public sealed record PdfPrintLayout(OutputDocument Document);
public sealed record PdfRasterPage(byte[] Png,int Width,int Height);
