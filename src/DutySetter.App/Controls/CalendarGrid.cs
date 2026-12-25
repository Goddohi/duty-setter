using System.Windows;
using System.Windows.Controls;
using DutySetter.App.Views;
using DutySetter.Domain.Calendar;
using DutySetter.Domain.Model;
namespace DutySetter.App.Controls;
public sealed class CalendarGrid : RosterGridBase
{
    private readonly Dictionary<DateOnly, StackPanel> dayPanels = [];
    private readonly Action<DateOnly, RosterCell?> select;
    public Settings Settings { get; }
    private DateOnly? selectedDate;
    public void Highlight(DateOnly date)
    {
        if (selectedDate is { } old && dayPanels.GetValueOrDefault(old)?.Parent is System.Windows.Controls.Border oldBox) oldBox.Background = DayColor(old, Settings);
        selectedDate = date;
        if (dayPanels.GetValueOrDefault(date)?.Parent is System.Windows.Controls.Border box) box.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(233, 240, 250));
    }
    public CalendarGrid(DraftRoster draft, IReadOnlyList<Violation> violations, Action<DateOnly, RosterCell?> select)
    {
        this.select = select; Settings = draft.Snapshot.Settings;
        FlowUi.Id(this, "CalendarGrid"); var grid = new Grid(); Content = grid;
        var s = draft.Snapshot.Settings; var first = DayResolver.MonthStart(draft.YearMonth);
        int offset = ((int)first.DayOfWeek - (int)s.WeekStart + 7) % 7;
        int length = DateTime.DaysInMonth(first.Year, first.Month); int rows = (offset + length + 6) / 7;
        for (int col = 0; col < 7; col++) grid.ColumnDefinitions.Add(new());
        for (int row = 0; row <= rows; row++) grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
        string[] days = ["일", "월", "화", "수", "목", "금", "토"];
        for (int col = 0; col < 7; col++) { var title = Box(FlowUi.Text(days[((int)s.WeekStart + col) % 7], 12)); Grid.SetColumn(title, col); grid.Children.Add(title); }
        for (int day = 1; day <= length; day++)
        {
            var date = first.AddDays(day - 1); var stack = new StackPanel { MinHeight = 82 };
            dayPanels[date] = stack;
            int warningCount = violations.Count(v => v.Dates.Contains(date));
            stack.Children.Add(DateButton(date, select, day.ToString(System.Globalization.CultureInfo.InvariantCulture) + (warningCount > 0 ? $" · 주의 {warningCount}" : "")));
            var cells = draft.Cells.Where(c => c.Date == date).ToArray();
            foreach (var cell in cells) stack.Children.Add(CellButton(cell, s, violations, select, false));
            if (cells.Length == 0) stack.Children.Add(FlowUi.Text(DayResolver.Resolve(date, s).Working ? "배정 없음" : "근무 없음", 12));
            var box = Box(stack, DayColor(date, s)); Grid.SetRow(box, 1 + (offset + day - 1) / 7); Grid.SetColumn(box, (offset + day - 1) % 7); grid.Children.Add(box);
        }
        EnableArrowKeys();
    }
    public void UpdateRoster(DraftRoster draft, IReadOnlyList<Violation> violations)
    {
        var s = draft.Snapshot.Settings;
        foreach (var (date, panel) in dayPanels)
        {
            var existing = panel.Children.OfType<Button>().Where(b => b.Tag is RosterCell).ToArray();
            var cells = draft.Cells.Where(c => c.Date == date).ToArray();
            var dateButton = (Button)panel.Children[0];
            int count = violations.Count(v => v.Dates.Contains(date)); var label = date.Day.ToString(System.Globalization.CultureInfo.InvariantCulture) + (count > 0 ? $" · 주의 {count}" : "");
            if (!Equals(dateButton.Content, label)) dateButton.Content = label;
            if (existing.Select(b => CellId((RosterCell)b.Tag)).SequenceEqual(cells.Select(CellId)))
            { for (int i = 0; i < cells.Length; i++) UpdateCell(existing[i], cells[i], s, violations, false); }
            else
            {
                foreach (var button in existing) cellButtons.Remove(button);
                while (panel.Children.Count > 1) panel.Children.RemoveAt(1);
                foreach (var cell in cells) panel.Children.Add(CellButton(cell, s, violations, select, false));
                if (cells.Length == 0) panel.Children.Add(FlowUi.Text(DayResolver.Resolve(date, s).Working ? "배정 없음" : "근무 없음", 12));
            }
        }
    }
}
