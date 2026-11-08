using ClosedXML.Excel;
namespace DutySetter.Output;
public static class XlsxRenderer
{
    public static void Save(string path)
    {
        using var book = new XLWorkbook(); var sheet = book.AddWorksheet("한글 샘플");
        string[][] rows = [["날짜", "근무자", "근무 유형"], ["2026-12-01", "김하늘", "평일당직"], ["2026-12-05", "최경태", "토요일당직"]];
        for (int r = 0; r < rows.Length; r++) for (int c = 0; c < rows[r].Length; c++) sheet.Cell(r + 1, c + 1).Value = rows[r][c];
        sheet.Style.Font.FontName = "맑은 고딕"; sheet.Style.Font.FontSize = 12;
        sheet.Range("A1:C1").Style.Fill.BackgroundColor = XLColor.LightBlue;
        sheet.Columns(1, 3).Width = 24;
        sheet.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        sheet.PageSetup.PaperSize = XLPaperSize.A4Paper;
        sheet.PageSetup.FitToPages(1, 1); book.SaveAs(path);
    }
}
