using DutySetter.Domain.Model;
using DutySetter.Output.Pdf;

namespace DutySetter.Output.Layout;

public sealed record PageMargins(double Left, double Top, double Right, double Bottom)
{
    public const double Minimum = 72.0 * 10 / 25.4;
    public static PageMargins Default => new(Minimum, Minimum, Minimum, Minimum);
    public static PageMargins ForPrinter(double left, double top, double right, double bottom) =>
        new(Math.Max(Minimum, left), Math.Max(Minimum, top), Math.Max(Minimum, right), Math.Max(Minimum, bottom));
}
public static class PageLayouter
{
    public static (double Width,double Height) PaperSize(PaperKind paper,PageOrientation orientation)
    {
        double width=paper==PaperKind.A4?595.276:841.89,height=paper==PaperKind.A4?841.89:1190.551;
        return orientation==PageOrientation.Landscape?(height,width):(width,height);
    }
    public static OutputDocument Layout(OutputModel model, PageMargins? margins = null, MalgunFontResolver? fontResolver = null)
    {
        using var fitter = new TextFitter(fontResolver); var m = margins ?? PageMargins.Default;
        var (width,height)=PaperSize(model.Options.Paper,model.Options.Orientation);
        double usable = width - m.Left - m.Right;
        if (usable < 180 || height - m.Top - m.Bottom < 180) throw new ArgumentException("프린터의 인쇄 가능 영역이 너무 작습니다.");
        var pages = new List<OutputPageData>(); var texts = new List<TextPrim>(); var rects = new List<RectPrim>();
        double y = 0; double bottom = height - m.Bottom - 14;
        void Text(string value, double x, double baseline, double size, string color = "#20262E") => texts.Add(new(value, x, baseline, size, color));
        void Rect(double x, double top, double w, double h, string fill) => rects.Add(new(x, top, w, h, fill));
        double Header()
        {
            double top = m.Top;
            foreach (var line in fitter.Wrap(model.Title, usable, 18)) { Text(line, m.Left, top + 18, 18); top += 22; }
            Text(model.Status, m.Left, top + 11, 9, model.Confirmed ? "#246346" : "#855000");
            return top + 22;
        }
        void Finish()
        {
            Text($"{model.YearMonth} · {pages.Count + 1}", m.Left, height - m.Bottom, 8);
            pages.Add(new(width, height, texts.ToArray(), rects.ToArray())); texts.Clear(); rects.Clear();
        }
        y = Header();
        if (model.Options.Layout == OutputLayout.Calendar)
        {
            double column = usable / 7;
            int offset = ((int)model.Days[0].Date.DayOfWeek - (int)model.WeekStart + 7) % 7;
            var weeks = Enumerable.Range(0, (offset + model.Days.Count + 6) / 7).Select(w =>
                Enumerable.Range(0, 7).Select(c => w * 7 + c - offset).Select(i => i >= 0 && i < model.Days.Count ? model.Days[i] : null).ToArray()).ToArray();
            double legendReserve = 10 + model.Legend.Sum(l => fitter.Wrap($"{l.Label} · {l.Name}", usable - 20, 8).Length * 10 + 3);
            double minimumWeekHeight = Math.Max(32, Math.Min(72, (bottom - y - 18 - legendReserve - 2) / weeks.Length));
            string Entry(OutputEntry e) => e.State switch { CellState.Unfilled => "미배정", CellState.LeaveBlank => e.WorkerName + " · 휴가", _ => e.WorkerName+(e.IsFixedWeekday?" (고정)":"") };
            (int Columns, double Height) DayMeasure(OutputDay? day, double size)
            {
                if (day is null) return (1, minimumWeekHeight);
                if (day.Entries.Count == 0) return (1, Math.Max(minimumWeekHeight, 18 + fitter.Wrap(day.Working ? "배정 없음" : day.HolidayName + " · 근무 없음", column - 6, 7).Length * 9));
                var widest = day.Entries.Max(e => fitter.Width(Entry(e), size)) + 5;
                int columns = Math.Clamp((int)Math.Floor((column - 4) / widest), 1, Math.Min(4, day.Entries.Count));
                double h = 12;
                foreach (var row in day.Entries.Chunk(columns)) h += row.Max(e => fitter.Wrap(Entry(e), (column - 4) / columns - 3, size).Length) * (size + 1) + 1;
                return (columns, Math.Max(minimumWeekHeight, h));
            }
            double size = 9;
            while (size > 7 && weeks.Sum(w => w.Max(d => DayMeasure(d, size).Height)) > bottom - y - 55) size--;
            void WeekHeader()
            {
                string[] labels = ["일", "월", "화", "수", "목", "금", "토"];
                for (int c = 0; c < 7; c++) { Rect(m.Left + c * column, y, column, 18, OutputModel.NeutralColor); Text(labels[((int)model.WeekStart + c) % 7], m.Left + c * column + 4, y + 12, 8); }
                y += 18;
            }
            WeekHeader();
            foreach (var week in weeks)
            {
                var rowHeight = week.Max(d => DayMeasure(d, size).Height);
                if (rowHeight > bottom - y) { Finish(); y = Header(); WeekHeader(); }
                if (rowHeight > bottom - y) throw new InvalidOperationException("한 주를 용지에 배치할 수 없습니다. 더 큰 용지를 선택해 주세요.");
                for (int c = 0; c < 7; c++)
                {
                    double x = m.Left + c * column; var day = week[c];
                    var background = day is null || !day.Working ? OutputModel.OffColor : day.Entries.Count == 1 ? day.Entries[0].State == CellState.LeaveBlank ? OutputModel.NeutralColor : day.Entries[0].Color : "#FFFFFF";
                    Rect(x, y, column, rowHeight, background);
                    if (day is null) continue;
                    Text(day.Date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), x + 3, y + 11, 8, OutputModel.Foreground(background));
                    if (day.Entries.Count == 0)
                    {
                        var empty = day.Working ? "배정 없음" : string.IsNullOrEmpty(day.HolidayName) ? "근무 없음" : day.HolidayName + " · 근무 없음";
                        double yy = y + 23; foreach (var line in fitter.Wrap(empty, column - 6, 7)) { Text(line, x + 3, yy, 7, "#596574"); yy += 9; }
                        continue;
                    }
                    int cols = DayMeasure(day, size).Columns; double entryWidth = (column - 4) / cols; double lineY = y + 12;
                    foreach (var row in day.Entries.Chunk(cols))
                    {
                        var wrapped = row.Select(e => fitter.Wrap(Entry(e), entryWidth - 3, size)).ToArray(); double h = wrapped.Max(a => a.Length) * (size + 1) + .5;
                        for (int i = 0; i < row.Length; i++)
                        {
                            var e = row[i]; double xx = x + 2 + i * entryWidth;
                            Rect(xx, lineY, entryWidth, h, e.State == CellState.LeaveBlank ? OutputModel.NeutralColor : e.Color);
                            double yy = lineY + size + .25;
                            foreach (var line in wrapped[i]) { Text(line, xx + 1.5, yy, size, OutputModel.Foreground(e.State == CellState.LeaveBlank ? OutputModel.NeutralColor : e.Color)); yy += size + 1; }
                        }
                        lineY += h + .5;
                    }
                }
                y += rowHeight;
            }
        }
        else
        {
            double nameWidth = Math.Min(85.04, usable * .22); double column = (usable - nameWidth) / model.Days.Count;
            string[] Labels(OutputDay day, OutputPerson person) => model.ForPerson(day, person.Id).Select(e => e.State == CellState.LeaveBlank ? "휴" : e.Label).ToArray();
            double size = 9;
            foreach (var day in model.Days) foreach (var person in model.People) foreach (var label in Labels(day, person)) size = Math.Min(size, fitter.Fit(label, column - 1.2));
            double TotalHeight(double font) => model.People.Sum(p => Math.Max(fitter.Wrap(p.TableName, nameWidth - 6, font).Length,
                Math.Max(1, model.Days.Max(d => Labels(d, p).Sum(label => fitter.Wrap(label, column - 1.2, font).Length)))) * (font + 2) + 3);
            double legendHeight = 10 + model.Legend.Sum(l => fitter.Wrap($"{l.Label} · {l.Name}", usable - 20, 8).Length * 10 + 3);
            while (size > 7 && TotalHeight(size) + legendHeight + 18 > bottom - y) size -= .5;
            void TableHeader()
            {
                Rect(m.Left, y, nameWidth, 18, OutputModel.NeutralColor); Text("근무자", m.Left + 3, y + 12, 8);
                for (int i = 0; i < model.Days.Count; i++) { double x = m.Left + nameWidth + i * column; Rect(x, y, column, 18, model.Days[i].Working ? OutputModel.NeutralColor : OutputModel.OffColor); Text(model.Days[i].Date.Day.ToString(System.Globalization.CultureInfo.InvariantCulture), x + 1, y + 12, 7); }
                y += 18;
            }
            TableHeader();
            foreach (var person in model.People)
            {
                var nameLines = fitter.Wrap(person.TableName, nameWidth - 6, size);
                var labels = model.Days.Select(d => Labels(d, person).SelectMany(label => fitter.Wrap(label, column - 1.2, size)).ToArray()).ToArray();
                double h = Math.Max(nameLines.Length, Math.Max(1, labels.Max(a => a.Length))) * (size + 2) + 3;
                if (y + h > bottom) { Finish(); y = Header(); TableHeader(); }
                Rect(m.Left, y, nameWidth, h, "#FFFFFF");
                for (int i = 0; i < nameLines.Length; i++) Text(nameLines[i], m.Left + 3, y + size + 1 + i * (size + 2), size);
                for (int d = 0; d < model.Days.Count; d++)
                {
                    var entries = model.ForPerson(model.Days[d], person.Id); double x = m.Left + nameWidth + d * column;
                    var color = entries.Count == 1 ? entries[0].State == CellState.LeaveBlank ? OutputModel.NeutralColor : entries[0].Color : entries.Count > 1 ? OutputModel.NeutralColor : !model.Days[d].Working ? OutputModel.OffColor : "#FFFFFF";
                    Rect(x, y, column, h, color);
                    for (int i = 0; i < labels[d].Length; i++) Text(labels[d][i], x + .6, y + size + 1 + i * (size + 2), size, OutputModel.Foreground(color));
                }
                y += h;
            }
        }
        y += 10;
        // The full legend is never omitted or clipped, even with 100 long shift names.
        foreach (var legend in model.Legend)
        {
            var lines = fitter.Wrap($"{legend.Label} · {legend.Name}", usable - 20, 8);
            var h = lines.Length * 10 + 3;
            if (y + h > bottom) { Finish(); y = Header(); }
            Rect(m.Left, y, 10, 9, legend.Color);
            for (int i = 0; i < lines.Length; i++) Text(lines[i], m.Left + 16, y + 8 + i * 10, 8);
            y += h;
        }
        Finish(); return new(pages);
    }
}
