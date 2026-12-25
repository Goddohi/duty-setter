using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using DutySetter.App.Views;
using DutySetter.Domain.Calendar;
using DutySetter.Domain.Model;

namespace DutySetter.App.Controls;

public abstract class RosterGridBase : UserControl
{
    public static string CellId(RosterCell cell) => $"{cell.Date:yyyy-MM-dd}_{cell.WorkerId ?? "미배정"}_{cell.ShiftTypeId ?? "휴무"}";
    protected readonly List<Button> cellButtons = [];
    protected override AutomationPeer OnCreateAutomationPeer() => new RosterGridPeer(this);
    private sealed class RosterGridPeer(RosterGridBase owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override string GetClassNameCore() => owner.GetType().Name;
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Table;
        protected override List<AutomationPeer> GetChildrenCore() => owner.cellButtons.Select(b => UIElementAutomationPeer.CreatePeerForElement(b)).OfType<AutomationPeer>().ToList();
    }
    protected Button CellButton(RosterCell cell, Settings settings, IReadOnlyList<Violation> violations, Action<DateOnly, RosterCell?> select, bool compact)
    {
        var button = FlowUi.Button(CellId(cell), "", () => { });
        button.Tag = cell; button.Click += (_, _) => select(cell.Date, (RosterCell)button.Tag);
        button.Margin = new(0, 1, 0, 1); button.Padding = new(3); button.HorizontalContentAlignment = HorizontalAlignment.Left;
        button.Content = new TextBlock { TextWrapping = TextWrapping.Wrap };
        UpdateCell(button, cell, settings, violations, compact);
        cellButtons.Add(button); return button;
    }
    protected static void UpdateCell(Button button, RosterCell cell, Settings settings, IReadOnlyList<Violation> violations, bool compact)
    {
        var worker = settings.Workers.FirstOrDefault(w => w.Id == cell.WorkerId);
        var shift = settings.ShiftTypes.FirstOrDefault(s => s.Id == cell.ShiftTypeId);
        var warning = violations.Any(v => v.Cells.Any(c => c.Date == cell.Date && (c.WorkerId is null || c.WorkerId == cell.WorkerId) && (c.ShiftTypeId is null || c.ShiftTypeId == cell.ShiftTypeId)));
        var name = worker is null ? "미배정" : settings.Workers.Count(w => w.Name == worker.Name) > 1 ? $"{worker.Name} ({worker.DisplayOrder + 1})" : worker.Name;
        var state = cell.State switch { CellState.PatternOff => "휴무", CellState.LeaveBlank => "휴가·빈칸", CellState.Unfilled => "미배정", _ => shift?.Name ?? "유형 없음" };
        var caption = (compact ? shift?.ShortLabel ?? state : name + " · " + state) + (cell.Origin == CellOrigin.Manual ? " · 수정" : "") + (warning ? " · 주의" : "");
        button.Tag = cell;
        var text = (TextBlock)button.Content; if (text.Text != caption) text.Text = caption;
        var tip = $"{cell.Date:yyyy-MM-dd} {name} {state}"; if (!Equals(button.ToolTip, tip)) button.ToolTip = tip;
        AutomationProperties.SetName(button, $"{cell.Date:yyyy-MM-dd} {name} {state}" + (warning ? " 주의" : ""));
        var thickness = warning ? new Thickness(2, 0, 0, 0) : new Thickness(1);
        if (button.BorderThickness != thickness) { button.BorderThickness = thickness; if (warning) button.BorderBrush = Brushes.DarkGoldenrod; else button.ClearValue(Border.BorderBrushProperty); }
    }
    protected Button DateButton(DateOnly date, Action<DateOnly, RosterCell?> select, string caption)
    {
        var button = FlowUi.Button($"{date:yyyy-MM-dd}_날짜", caption, () => select(date, null));
        button.Padding = new(3); button.Margin = new(0); cellButtons.Add(button); return button;
    }
    protected static Border Box(UIElement content, Brush? background = null) => new() { Child = content, Padding = new(5), BorderThickness = new(0.5), BorderBrush = new SolidColorBrush(Color.FromRgb(215, 221, 227)), Background = background ?? Brushes.White };
    protected static Brush DayColor(DateOnly date, Settings settings) => !DayResolver.Resolve(date, settings).Working
        ? new SolidColorBrush(Color.FromRgb(245, 246, 248)) : date.DayOfWeek == DayOfWeek.Saturday ? new SolidColorBrush(Color.FromRgb(237, 243, 250)) : Brushes.White;
    protected void EnableArrowKeys()
    {
        PreviewKeyDown += (_, e) => {
            if (e.OriginalSource is not Button focused) return;
            var index = cellButtons.IndexOf(focused); var offset = e.Key switch { Key.Left => -1, Key.Right => 1, Key.Up => -7, Key.Down => 7, _ => 0 };
            if (index >= 0 && offset != 0) { cellButtons[Math.Clamp(index + offset, 0, cellButtons.Count - 1)].Focus(); e.Handled = true; }
        };
    }
}
