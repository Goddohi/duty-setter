using ClosedXML.Excel;
using DutySetter.Domain.Model;
using DutySetter.Output.Layout;
namespace DutySetter.Output;
public static class XlsxRenderer
{
    public static void Save(OutputModel model, string path, DutySetter.Output.Pdf.MalgunFontResolver? fontResolver = null)
    {
        using var book = new XLWorkbook(); using var fitter = new TextFitter(fontResolver);
        var calendar = book.AddWorksheet("달력형"); var people = book.AddWorksheet("사람별");
        void Setup(IXLWorksheet sheet)
        {
            sheet.Style.Font.FontName = "맑은 고딕"; sheet.Style.Font.FontSize = 9;
            sheet.Style.Alignment.WrapText = true; sheet.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
            sheet.PageSetup.PageOrientation = model.Options.Orientation == PageOrientation.Landscape ? XLPageOrientation.Landscape : XLPageOrientation.Portrait;
            sheet.PageSetup.PaperSize = model.Options.Paper == PaperKind.A4 ? XLPaperSize.A4Paper : XLPaperSize.A3Paper;
            sheet.PageSetup.Margins.Top = sheet.PageSetup.Margins.Bottom = sheet.PageSetup.Margins.Left = sheet.PageSetup.Margins.Right = 10 / 25.4;
            sheet.PageSetup.FitToPages(1, 1); sheet.PageSetup.SetRowsToRepeatAtTop(1, 3);
        }
        void Fill(IXLCell cell, string color) { cell.Style.Fill.BackgroundColor = XLColor.FromHtml(color); cell.Style.Font.FontColor = XLColor.FromHtml(OutputModel.Foreground(color)); }
        void Header(IXLWorksheet sheet, int columns)
        {
            Setup(sheet); sheet.Range(1, 1, 1, columns).Merge().FirstCell().Value = model.Title;
            sheet.Row(1).Height = Math.Max(30, fitter.Wrap(model.Title, 720, 18).Length * 24); sheet.Cell(1, 1).Style.Font.FontSize = 18;
            sheet.Range(2, 1, 2, columns).Merge().FirstCell().Value = model.Status; sheet.Row(2).Height = 20;
        }
        int Legend(IXLWorksheet sheet, int row, int columns)
        {
            foreach (var type in model.Legend)
            {
                sheet.Range(row, 1, row, columns).Merge(); sheet.Cell(row, 1).Value = type.Label + " · " + type.Name;
                Fill(sheet.Cell(row, 1), type.Color); sheet.Row(row).Height = fitter.Wrap(type.Label + " · " + type.Name, columns * 90, 9).Length * 13 + 3; row++;
            }
            return row;
        }
        Header(calendar, 7); calendar.Columns(1, 7).Width = 26;
        string[] weekNames = ["일", "월", "화", "수", "목", "금", "토"];
        for (int c = 0; c < 7; c++) { calendar.Cell(3, c + 1).Value = weekNames[((int)model.WeekStart + c) % 7]; Fill(calendar.Cell(3, c + 1), OutputModel.NeutralColor); }
        int offset = ((int)model.Days[0].Date.DayOfWeek - (int)model.WeekStart + 7) % 7;
        int row = 4; var breaks = new List<int>();
        for (int w = 0; w < (offset + model.Days.Count + 6) / 7; w++)
        {
            var days = Enumerable.Range(0, 7).Select(c => w * 7 + c - offset).Select(i => i >= 0 && i < model.Days.Count ? model.Days[i] : null).ToArray();
            int count = Math.Max(1, days.Max(d => d?.Entries.Count ?? 0)); int firstRow = row;
            for (int c = 0; c < 7; c++)
            {
                var day = days[c]; var dateCell = calendar.Cell(row, c + 1); if (day is null) continue;
                dateCell.Value = day.Date.ToDateTime(TimeOnly.MinValue); dateCell.Style.DateFormat.Format = "yyyy-mm-dd";
                if(day.StatutoryNameOnly)
                {
                    dateCell.Clear(XLClearOptions.Contents);
                    dateCell.CreateRichText().AddText(day.Date.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture)+"\n")
                        .SetFontSize(9);
                    dateCell.GetRichText().AddText(day.HolidayName).SetFontSize(7);
                    calendar.Row(row).Height=Math.Max(calendar.Row(row).Height,30);
                }
                Fill(dateCell, day.Working ? OutputModel.NeutralColor : OutputModel.OffColor);
                for (int i = 0; i < count; i++)
                {
                    var cell = calendar.Cell(row + 1 + i, c + 1);
                    if (i < day.Entries.Count)
                    {
                        var e = day.Entries[i]; cell.Value = e.WorkerName + "\n" + e.ShiftName + (e.State == CellState.LeaveBlank ? " · 휴가" : e.IsFixedWeekday ? " · 고정" : "");
                        Fill(cell, e.State == CellState.LeaveBlank ? OutputModel.NeutralColor : e.Color);
                        calendar.Row(row + 1 + i).Height = Math.Max(calendar.Row(row + 1 + i).Height, fitter.Wrap(cell.GetString(), 130, 9).Length * 12 + 4);
                    }
                    else if (!day.Working) { Fill(cell, OutputModel.OffColor); if (i == 0) cell.Value = day.HolidayName + " 근무 없음"; }
                }
            }
            row += count + 1; breaks.Add(row - 1);
            calendar.Range(firstRow, 1, row - 1, 7).Style.Border.InsideBorder = XLBorderStyleValues.Hair;
        }
        row = Legend(calendar, row + 1, 7); calendar.PageSetup.PrintAreas.Add(1, 1, row - 1, 7);
        if (row - 1 > 60) { calendar.PageSetup.FitToPages(1, 0); foreach (var after in breaks.SkipLast(1)) calendar.PageSetup.AddHorizontalPageBreak(after); }
        Header(people, model.Days.Count + 1); people.Column(1).Width = 21; people.Columns(2, model.Days.Count + 1).Width = 4.5;
        people.Cell(3, 1).Value = "근무자";
        for (int d = 0; d < model.Days.Count; d++)
        {
            var day=model.Days[d];var dateCell=people.Cell(3,d+2);
            dateCell.Value=day.Date.ToDateTime(TimeOnly.MinValue);dateCell.Style.DateFormat.Format="dd";
            if(!day.StatutoryNameOnly)continue;
            dateCell.Clear(XLClearOptions.Contents);
            var text=dateCell.CreateRichText();text.AddText(day.Date.Day.ToString(System.Globalization.CultureInfo.InvariantCulture)+"\n").SetFontSize(9);
            text.AddText(day.HolidayName).SetFontSize(7);
            people.Row(3).Height=Math.Max(people.Row(3).Height,16+fitter.Wrap(day.HolidayName,22,7).Length*9);
        }
        row = 4;
        foreach (var person in model.People)
        {
            people.Cell(row, 1).Value = person.TableName;
            // The name column wraps too, including workers with no assignments this month.
            // Reserve a conservative 105pt inside the 21-character Excel column.
            double h = Math.Max(18, fitter.Wrap(person.TableName,105,9).Length * 12 + 4);
            for (int d = 0; d < model.Days.Count; d++)
            {
                var day = model.Days[d]; var entries = model.ForPerson(day, person.Id); var cell = people.Cell(row, d + 2);
                if (entries.Count > 0) cell.Value = string.Join("/", entries.Select(e => e.State == CellState.LeaveBlank ? "휴" : e.Label+(e.IsFixedWeekday?"·고정":""))); cell.Style.Font.FontSize = 7;
                Fill(cell, entries.Count == 1 ? entries[0].State == CellState.LeaveBlank ? OutputModel.NeutralColor : entries[0].Color : entries.Count > 1 ? OutputModel.NeutralColor : day.Working ? "#FFFFFF" : OutputModel.OffColor);
                cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
                h = Math.Max(h, fitter.Wrap(cell.GetString(), 22, 7).Length * 10 + 4);
            }
            people.Row(row).Height = h; row++;
        }
        row = Legend(people, row + 1, model.Days.Count + 1); people.PageSetup.PrintAreas.Add(1, 1, row - 1, model.Days.Count + 1);
        (model.Options.Layout == OutputLayout.Calendar ? calendar : people).SetTabActive();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".xlsx";
        try { book.SaveAs(temporary); File.Move(temporary, path, true); }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}
