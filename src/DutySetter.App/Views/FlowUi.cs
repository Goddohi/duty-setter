using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace DutySetter.App.Views;

internal static class FlowUi
{
    private sealed record Option(string Id, string Name);
    public static T Id<T>(T control, string id) where T : DependencyObject { AutomationProperties.SetAutomationId(control, id); return control; }
    public static TextBlock Text(string value, int size = 14) => new() { Text = value, TextWrapping = TextWrapping.Wrap, FontSize = size, Margin = new(0, 0, 0, 8) };
    public static Button Button(string id, string caption, Action action, bool primary = false)
    {
        var b = Id(new Button { Content = caption, MinHeight = 36, Padding = new(12, 6, 12, 6), Margin = new(0, 0, 8, 8) }, id);
        if (primary) b.SetResourceReference(FrameworkElement.StyleProperty, "PrimaryButton");
        b.Click += (_, _) => action(); return b;
    }
    public static ComboBox Choice(string id, IEnumerable<(string Id, string Name)> values, string? selected = null)
    {
        var box = Id(new ComboBox { MinWidth = 130, MinHeight = 36, Margin = new(0, 0, 8, 8), DisplayMemberPath = nameof(Option.Name), SelectedValuePath = nameof(Option.Id) }, id);
        box.ItemsSource = values.Select(v => new Option(v.Id, v.Name)).ToArray();
        if (selected is not null) box.SelectedValue = selected; else if (box.Items.Count > 0) box.SelectedIndex = 0;
        return box;
    }
    public static string? Value(ComboBox box) => box.SelectedValue as string;
}
