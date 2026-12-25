using System.Windows;
using System.Windows.Controls;
using DutySetter.App.Views;
using DutySetter.Domain.Calendar;
using DutySetter.Domain.Model;
namespace DutySetter.App.Controls;
public sealed class PersonDayGrid : RosterGridBase
{
    public PersonDayGrid(DraftRoster draft, IReadOnlyList<Violation> violations, Action<DateOnly, RosterCell?> select)
    {
        FlowUi.Id(this, "PersonDayGrid"); var grid = new Grid();
        Content = new ScrollViewer { Content = grid, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
        var s = draft.Snapshot.Settings; var first = DayResolver.MonthStart(draft.YearMonth); int length = DateTime.DaysInMonth(first.Year, first.Month);
        var workers = s.Workers.Where(w => !w.Archived || draft.Cells.Any(c => c.WorkerId == w.Id)).OrderBy(w => w.DisplayOrder).ToArray();
        grid.ColumnDefinitions.Add(new() { Width = new(115) });
        for (int i = 0; i < length; i++) grid.ColumnDefinitions.Add(new() { Width = new(90) });
        for (int i = 0; i <= workers.Length; i++) grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
        void Add(UIElement element, int row, int col) { Grid.SetRow(element, row); Grid.SetColumn(element, col); grid.Children.Add(element); }
        Add(Box(FlowUi.Text("근무자")), 0, 0);
        for (int day = 1; day <= length; day++) Add(Box(DateButton(first.AddDays(day - 1), select, day.ToString(System.Globalization.CultureInfo.InvariantCulture))), 0, day);
        for (int w = 0; w < workers.Length; w++)
        {
            Add(Box(FlowUi.Text(workers[w].Name + (workers.Count(x => x.Name == workers[w].Name) > 1 ? $" ({workers[w].DisplayOrder + 1})" : ""))), w + 1, 0);
            for (int day = 1; day <= length; day++)
            {
                var date = first.AddDays(day - 1); var stack = new StackPanel { MinHeight = 40 };
                var cells = draft.Cells.Where(c => c.Date == date && c.WorkerId == workers[w].Id).ToArray();
                foreach (var cell in cells) stack.Children.Add(CellButton(cell, s, violations, select, true));
                if (cells.Length == 0) stack.Children.Add(CellButton(new(date, workers[w].Id, null, null, CellState.PatternOff, CellOrigin.Generated), s, violations, select, true));
                Add(Box(stack, DayColor(date, s)), w + 1, day);
            }
        }
        // Unfilled demand has no person row; keep every such slot reachable.
        var gaps = new StackPanel(); foreach (var cell in draft.Cells.Where(c => c.WorkerId is null)) gaps.Children.Add(CellButton(cell, s, violations, select, false));
        if (gaps.Children.Count > 0) { grid.RowDefinitions.Add(new()); Add(gaps, workers.Length + 1, 0); Grid.SetColumnSpan(gaps, length + 1); }
        EnableArrowKeys();
    }
}
