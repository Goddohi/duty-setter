using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using DutySetter.Domain.Model;
using DutySetter.App.ViewModels;

namespace DutySetter.App.Views;

public class SettingsPage : UserControl, ISettingsEditor
{
    protected SettingsViewModel Vm = null!;
    protected StackPanel Body = null!;
    private TextBlock feedback = null!;
    private bool rendering;
    private bool selecting;
    private Action? applyInputs;
    private bool lastApplySucceeded;
    protected bool ApplyingInputs { get; private set; }
    private int generation;
    private readonly HashSet<DatePicker> invalidDates = [];
    protected bool LoadingInputs => rendering || selecting;
    protected void LoadSelection(Action action) { var previous = selecting; selecting = true; try { action(); } finally { selecting = previous; } }
    public bool HasPendingInputs { get; private set; }
    public void DiscardInputs() { HasPendingInputs = false; invalidDates.Clear(); if(feedback is not null)feedback.Text=""; }
    public bool TryApplyInputs()
    {
        if (!HasPendingInputs) return true;
        if (!ValidateDateInputs()) return false;
        if (applyInputs is null) { Vm.Inform("입력 내용을 반영할 항목을 선택해 주세요."); return false; }
        lastApplySucceeded = false;
        try { ApplyingInputs=true; applyInputs(); }
        catch (Exception ex) when (ex is FormatException or OverflowException or ArgumentException)
        { Vm.Inform("입력값을 확인해 주세요. " + ex.Message); feedback.Text = Vm.Message; }
        finally { ApplyingInputs=false; }
        return lastApplySucceeded && !HasPendingInputs;
    }
    private void MarkInput()
    {
        if (rendering || selecting) return;
        HasPendingInputs = true; Vm.InputChanged();
    }
    protected void Refresh()
    {
        rendering = true;
        try { Render(); }
        finally { rendering = false; Vm.InputChanged(); }
    }
    protected virtual void Render() { }
    protected void Begin(string title, string description)
    {
        generation++; invalidDates.Clear(); HasPendingInputs = false; applyInputs = null; Vm.AttachEditor(this);
        Body = new() { Margin = new Thickness(0, 0, 0, 24) }; Content = Body;
        Body.Children.Add(new TextBlock { Text = title, FontSize = 24, FontWeight = FontWeights.Bold, Margin = new(0, 0, 0, 8) });
        Note(description);
        feedback = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = (Brush)new BrushConverter().ConvertFrom("#A52A32")!, Margin = new(0, 0, 0, 12) };
        AutomationProperties.SetAutomationId(feedback, "InlineValidation"); Body.Children.Add(feedback);
    }
    protected void Note(string text) => Body.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Foreground = (Brush)new BrushConverter().ConvertFrom("#596574")!, Margin = new(0, 0, 0, 16) });
    protected T Id<T>(T control, string id) where T : DependencyObject
    {
        AutomationProperties.SetAutomationId(control, id);
        if (control is TextBox text) text.TextChanged += (_, _) => MarkInput();
        if (control is ComboBox combo) combo.SelectionChanged += (_, _) => MarkInput();
        if (control is CheckBox check) { check.Checked += (_, _) => MarkInput(); check.Unchecked += (_, _) => MarkInput(); }
        if (control is DatePicker date)
        {
            date.SelectedDateChanged += (_, _) => { invalidDates.Remove(date); MarkInput(); };
            date.DateValidationError += (_, _) => { invalidDates.Add(date); MarkInput(); ValidateDateInputs(); };
            date.AddHandler(System.Windows.Controls.Primitives.TextBoxBase.TextChangedEvent, new TextChangedEventHandler((_, e) => {
                if (date.IsKeyboardFocusWithin) { if (e.OriginalSource is TextBox text && (string.IsNullOrWhiteSpace(text.Text) || DateTime.TryParse(text.Text,out var parsedDate))) invalidDates.Remove(date); MarkInput(); }
            }));
        }
        return control;
    }
    protected TextBox Text(string id, string value = "") => Id(new TextBox { Text = value, MinWidth = 180, MinHeight = 36, Margin = new(0, 4, 12, 12) }, id);
    protected ComboBox Select<T>(string id, IEnumerable<T> values, T? selected = default)
    {
        var combo = Id(new ComboBox { MinWidth = 180, MinHeight = 36, Margin = new(0, 4, 12, 12), ItemsSource = values.ToArray() }, id);
        combo.SelectedItem = selected; if (combo.SelectedIndex < 0 && combo.Items.Count > 0) combo.SelectedIndex = 0; return combo;
    }
    protected ComboBox Choice(string id, IEnumerable<(string Id, string Name)> values, string? selected = null)
    {
        var result = Id(new ComboBox { MinWidth = 180, MinHeight = 36, Margin = new(0, 4, 12, 12), DisplayMemberPath = nameof(Option.Name), SelectedValuePath = nameof(Option.Id) }, id);
        result.ItemsSource = values.Select(v => new Option(v.Id, v.Name)).ToArray();
        if (selected is not null) result.SelectedValue = selected;
        else if (result.Items.Count > 0) result.SelectedIndex = 0;
        return result;
    }
    protected static string? Value(ComboBox combo) => combo.SelectedItem is Option o ? o.Id : null;
    protected CheckBox Check(string id, string label, bool value) => Id(new CheckBox { Content = label, IsChecked = value, Margin = new(0, 8, 20, 12), VerticalContentAlignment = VerticalAlignment.Center }, id);
    protected DatePicker Date(string id, DateOnly? value = null) => Id(new DatePicker { SelectedDate = value?.ToDateTime(TimeOnly.MinValue), MinWidth = 170, MinHeight = 36, Margin = new(0, 4, 12, 12) }, id);
    protected static DateOnly? Value(DatePicker date) => date.SelectedDate is { } selected ? DateOnly.FromDateTime(selected) : null;
    protected FrameworkElement Field(string label, FrameworkElement input)
    {
        var panel = new StackPanel(); panel.Children.Add(new TextBlock { Text = label }); panel.Children.Add(input); return panel;
    }
    protected void Row(params UIElement[] children) { var row = new WrapPanel(); foreach (var child in children) row.Children.Add(child); Body.Children.Add(row); }
    protected Button Button(string id, string text, Action action)
    {
        var button = Id(new Button { Content = text, MinHeight = 36, Padding = new(14, 6, 14, 6), Margin = new(0, 4, 8, 12) }, id);
        if (id.StartsWith("Apply", StringComparison.Ordinal)) applyInputs = action;
        button.Click += (_, _) => {
            try
            {
                if ((id.StartsWith("Wizard", StringComparison.Ordinal) || id == "CreateDefaultQueues") && !Vm.ApplyInputs()) return;
                var before = generation; action();
                if (generation == before && id is ("QueueUp" or "QueueDown" or "AddStep" or "UpdateStep" or "RemoveStep" or "StepUp" or "AddDemand" or "RemoveDemand" or "AddExceptionDemand" or "RemoveExceptionDemand")) MarkInput();
            }
            catch (Exception ex) when (ex is FormatException or OverflowException or ArgumentException) { Vm.Inform("입력값을 확인해 주세요. " + ex.Message); feedback.Text = Vm.Message; }
        };
        return button;
    }
    private bool ValidateDateInputs()
    {
        if (invalidDates.Count == 0) return true;
        Vm.Inform("날짜는 yyyy-MM-dd 형식 또는 날짜 선택기로 입력해 주세요."); feedback.Text = Vm.Message; return false;
    }
    protected void Apply(Func<bool> action) { lastApplySucceeded = ValidateDateInputs() && action(); if (lastApplySucceeded) Refresh(); else feedback.Text = Vm.Message; }
    protected ListBox List<T>(string id, IEnumerable<T> items, Func<T, string> display, Action<T> selected)
    {
        var list = Id(new ListBox { MinHeight = 70, MaxHeight = 220, Margin = new(0, 8, 0, 20) }, id);
        foreach (var item in items) list.Items.Add(new ListBoxItem { Content = display(item), Tag = item, MinHeight = 36 });
        ListBoxItem? accepted=null;bool restoring=false;
        list.SelectionChanged += (_, _) => {
            if(restoring||ReferenceEquals(list.SelectedItem,accepted))return;
            if(list.SelectedItem is not ListBoxItem { Tag: T item } target)return;
            if(HasPendingInputs&&!Vm.ConfirmDiscardPendingInputs("반영 전 입력이 있습니다. 입력을 버리고 다른 항목을 선택할까요? 저장하려면 취소 후 ‘변경 내용 저장’을 누르세요."))
            {
                restoring=true;try{list.SelectedItem=accepted;}finally{restoring=false;}return;
            }
            accepted=target;LoadSelection(()=>selected(item));
        };
        Body.Children.Add(list); return list;
    }
    protected IEnumerable<(string Id, string Name)> Workers => Vm.Current.Workers.Where(w => !w.Archived).OrderBy(w => w.DisplayOrder).Select(w => (w.Id, $"{w.Name} ({w.DisplayOrder + 1})"));
    protected IEnumerable<(string Id, string Name)> Shifts => Vm.Current.ShiftTypes.Where(s => !s.Archived).Select(s => (s.Id, s.Name));
    protected IEnumerable<(string Id, string Name)> Tracks => Vm.Current.Tracks.Select(t => (t.Id, t.Name));
    protected static int Int(TextBox input) => int.Parse(input.Text, CultureInfo.CurrentCulture);
    protected static decimal Decimal(TextBox input) => decimal.Parse(input.Text, CultureInfo.CurrentCulture);
    protected static string Day(DayClass day) => day switch { DayClass.Weekday => "평일", DayClass.Saturday => "토요일", DayClass.Sunday => "일요일", _ => "공휴일" };
    protected static string Kind(RuleKind kind) => kind switch { RuleKind.DailyStaffing => "필요 인원", RuleKind.Fairness => "공평한 배정", RuleKind.Unavailable => "휴가·근무 불가일", RuleKind.MaxConsecutiveWork => "연속 근무 상한", RuleKind.PatternOrder => "패턴 근무 순서", RuleKind.PatternRunLength => "패턴 구간 길이", RuleKind.MinRestHours => "최소 휴식 (분)", RuleKind.DayBalance => "누적 배정 균형", RuleKind.WorkRelation => "같이 / 분리 근무", _ => "유형별 규칙" };
    public sealed record Option(string Id, string Name);
}
