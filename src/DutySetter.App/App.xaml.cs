using System.Windows;
using System.Windows.Media;
using DutySetter.App.Simple;
namespace DutySetter.App;
public partial class App : Application
{
    public bool CreateStartupWindow { get; init; } = true;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var dataIndex = Array.IndexOf(e.Args, "--data-dir");
        var root = dataIndex >= 0 && dataIndex + 1 < e.Args.Length ? e.Args[dataIndex + 1] : null;
        var outputIndex = Array.IndexOf(e.Args, "--output");
        var selfTestOutput = outputIndex >= 0 && outputIndex + 1 < e.Args.Length ? e.Args[outputIndex + 1] : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DutySetter", "self-test");
        if (e.Args.Contains("--self-test") && root is null) root = Path.Combine(selfTestOutput, "실제-흐름");
        ApplyHighContrast(SystemParameters.HighContrast);
        SystemParameters.StaticPropertyChanged+=OnSystemParametersChanged;
        Microsoft.Win32.SystemEvents.UserPreferenceChanged+=OnUserPreferenceChanged;
        if (!CreateStartupWindow) return;
        var window = new MainWindow(root, !e.Args.Contains("--self-test")); MainWindow = window; window.Show();
        if (e.Args.Contains("--self-test"))
        {
            var index = Array.IndexOf(e.Args, "--output");
            var output = index >= 0 && index + 1 < e.Args.Length ? e.Args[index + 1] : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DutySetter", "self-test");
            window.Loaded += async (_, _) =>
            {
                try { await SelfTest.PackagedSelfTest.RunAsync(window, output); Shutdown(0); }
                catch (Exception ex) { Directory.CreateDirectory(output); File.WriteAllText(Path.Combine(output, "error.txt"), ex.ToString()); Shutdown(1); }
            };
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SystemParameters.StaticPropertyChanged-=OnSystemParametersChanged;
        Microsoft.Win32.SystemEvents.UserPreferenceChanged-=OnUserPreferenceChanged;
        base.OnExit(e);
    }

    private void OnSystemParametersChanged(object? sender,System.ComponentModel.PropertyChangedEventArgs e)
    {
        if(e.PropertyName is nameof(SystemParameters.HighContrast) or null)
            _=Dispatcher.InvokeAsync(()=>ApplyHighContrast(SystemParameters.HighContrast));
    }

    private void OnUserPreferenceChanged(object sender,Microsoft.Win32.UserPreferenceChangedEventArgs e)
    {
        if(e.Category is Microsoft.Win32.UserPreferenceCategory.Color or Microsoft.Win32.UserPreferenceCategory.VisualStyle)
            _=Dispatcher.InvokeAsync(()=>ApplyHighContrast(SystemParameters.HighContrast));
    }

    private ResourceDictionary? highContrastColors;
    private void ApplyHighContrast(bool enabled)
    {
        if(highContrastColors is not null){Resources.MergedDictionaries.Remove(highContrastColors);highContrastColors=null;}
        if(!enabled){SimpleUi.RefreshTones();return;}
        var colors=new ResourceDictionary();
        Brush ColorFor(ResourceKey key,Brush fallback)=>(Brush)(TryFindResource(key)??fallback);
        var window=ColorFor(SystemColors.WindowBrushKey,SystemColors.WindowBrush);
        var windowText=ColorFor(SystemColors.WindowTextBrushKey,SystemColors.WindowTextBrush);
        var highlight=ColorFor(SystemColors.HighlightBrushKey,SystemColors.HighlightBrush);
        var highlightText=ColorFor(SystemColors.HighlightTextBrushKey,SystemColors.HighlightTextBrush);
        foreach (var key in new[] { "AppBackground", "Surface", "NavigationBackground", "TableHeader", "Track", "SegmentBackground", "GhostHover", "ControlHover", "ControlPressed", "SaturdaySurface", "SundaySurface", "PaperWell", "InfoBackground", "WarningBackground", "ErrorBackground", "SuccessBackground", "DraftBackground", "PendingBackground", "UnfilledBackground", "DayShiftBackground", "EveningShiftBackground", "NightShiftBackground", "DutyShiftBackground" })
            colors[key] = window;
        foreach (var key in new[] { "TextPrimary", "TextControl", "TextSecondary", "Placeholder", "BorderInput", "BorderDefault", "SaturdayText", "SundayText", "InfoText", "InfoDetail", "WarningText", "WarningDetail", "ErrorText", "SuccessText", "DraftText", "PendingText", "UnfilledText", "DayShiftText", "EveningShiftText", "NightShiftText", "DutyShiftText", "MutedText", "ControlHoverBorder", "InfoBorder", "WarningBorder", "SuccessBorder", "ErrorBorder" })
            colors[key] = windowText;
        foreach (var key in new[] { "Accent", "AccentHover", "AccentPressed", "Bar", "NavigationSelected", "ScrollThumb", "ScrollThumbHover", "DayShiftLine", "EveningShiftLine", "NightShiftLine", "DutyShiftLine" })
            colors[key] = highlight;
        foreach (var key in new[] { "CalendarHeader", "SummarySurface", "TableFooter", "FieldSurface", "FieldHover", "FieldFocused", "SecondarySurface", "RowHover", "CheckOff", "HelpBackground", "Overlay" })
            colors[key] = window;
        foreach (var key in new[] { "CalendarSelected", "CalendarHover", "RowSelected", "RowDragging" })
            colors[key] = highlight;
        colors["CalendarSelectedText"] = highlightText;
        colors["CalendarHoverText"] = colors["CalendarSaturdayHoverText"] = colors["CalendarSundayHoverText"] = highlightText;
        colors["EmptyDateText"] = colors["HelpText"] = windowText;
        colors["DatePopupHover"]=window;
        colors["DatePopupSundayHeading"]=colors["DatePopupSaturdayHeading"]=windowText;
        colors["ChromeBorderThickness"] = new Thickness(1);
        colors["UiHighContrast"] = true;
        colors["AppScrollBar"] = new Style(typeof(System.Windows.Controls.Primitives.ScrollBar));
        colors["ScrollHeaderInset"] = new Thickness(0, 0, SystemParameters.VerticalScrollBarWidth + 12, 0);
        foreach (var key in new[] { "CardShadow", "PopupShadow", "ModalShadow", "ToastShadow", "PaperShadow" })
            colors[key] = new System.Windows.Media.Effects.DropShadowEffect { Opacity = 0 };
        colors["SelectionBackground"] = colors["FocusBorder"] = highlight;
        colors["SelectionText"] = colors["OnAccent"] = colors["NavigationSelectedText"] = highlightText;
        foreach(var kind in new[]{"SingleRestriction","NightRestriction","MultiRestriction"})
        {
            colors[kind+"Background"]=highlight;
            colors[kind+"Text"]=highlightText;
        }
        foreach(var key in new[]{"ShiftCountMorning","ShiftCountAfternoon","ShiftCountNight","ShiftCountOther"})
            colors[key]=highlight;
        colors["DisabledText"] = ColorFor(SystemColors.GrayTextBrushKey,SystemColors.GrayTextBrush);
        Resources.MergedDictionaries.Add(colors);
        highContrastColors=colors;
        SimpleUi.RefreshTones();
    }
}
