using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;

namespace DutySetter.App.Simple;

public sealed class UiGlyph : TextBlock
{
    private static readonly (FontFamily Family, GlyphTypeface? Typeface)[] IconFonts =
        new[] { "Segoe Fluent Icons", "Segoe MDL2 Assets" }.Select(name =>
        {
            var family = new FontFamily(name);
            // Typeface can silently substitute another font. Look up the installed family first.
            var available = Fonts.SystemFontFamilies.FirstOrDefault(f => f.Source.Equals(name, StringComparison.OrdinalIgnoreCase));
            return (family, available is not null && new Typeface(available, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal)
                .TryGetGlyphTypeface(out var typeface) ? typeface : null);
        }).ToArray();

    public static readonly DependencyProperty GlyphProperty = DependencyProperty.Register(nameof(Glyph), typeof(string), typeof(UiGlyph),
        new PropertyMetadata("", (value, _) => ((UiGlyph)value).UpdateGlyph()));
    public static readonly DependencyProperty FallbackProperty = DependencyProperty.Register(nameof(Fallback), typeof(string), typeof(UiGlyph),
        new PropertyMetadata("•", (value, _) => ((UiGlyph)value).UpdateGlyph()));

    public string Glyph { get => (string)GetValue(GlyphProperty); set => SetValue(GlyphProperty, value); }
    public string Fallback { get => (string)GetValue(FallbackProperty); set => SetValue(FallbackProperty, value); }

    public UiGlyph()
    {
        Focusable = false;
        IsHitTestVisible = false;
        FontWeight = FontWeights.Normal;
        TextAlignment = TextAlignment.Center;
        UpdateGlyph();
    }

    protected override AutomationPeer? OnCreateAutomationPeer() => null;

    private void UpdateGlyph()
    {
        if (string.IsNullOrEmpty(Glyph)) { Text = ""; return; }
        var codepoint = char.ConvertToUtf32(Glyph, 0);
        foreach (var font in IconFonts)
        {
            if (font.Typeface?.CharacterToGlyphMap.ContainsKey(codepoint) != true) continue;
            FontFamily = font.Family;
            Text = Glyph;
            return;
        }
        SetResourceReference(FontFamilyProperty, "AppFont");
        Text = Fallback != "•" ? Fallback : codepoint switch
        {
            0xE787 or 0xE8BF => "▦", 0xE74D or 0xE711 => "×", 0xE716 => "♟",
            0xE76B => "‹", 0xE76C => "›", 0xE70D => "∨", 0xE70E => "∧",
            0xE710 => "+", 0xE73E or 0xE930 => "✓", 0xE72C or 0xE895 => "↻",
            0xE8FD => "≡", 0xE749 => "▣", 0xE896 => "↓", 0xE7C2 => "↕",
            0xE70F => "✎", 0xE7BA or 0xE946 => "!", 0xE897 => "?", 0xE713 => "⚙",
            _ => Fallback
        };
    }
}

public static class UiChrome
{
    public static readonly DependencyProperty IconProperty = DependencyProperty.RegisterAttached("Icon", typeof(string), typeof(UiChrome), new PropertyMetadata(""));
    public static readonly DependencyProperty IconOnlyProperty = DependencyProperty.RegisterAttached("IconOnly", typeof(bool), typeof(UiChrome), new PropertyMetadata(false));
    public static readonly DependencyProperty SelectedProperty = DependencyProperty.RegisterAttached("Selected", typeof(bool), typeof(UiChrome), new PropertyMetadata(false));
    public static readonly DependencyProperty KindProperty = DependencyProperty.RegisterAttached("Kind", typeof(string), typeof(UiChrome), new PropertyMetadata(""));
    public static string GetIcon(DependencyObject value) => (string)value.GetValue(IconProperty);
    public static void SetIcon(DependencyObject value, string glyph) => value.SetValue(IconProperty, glyph);
    public static bool GetIconOnly(DependencyObject value) => (bool)value.GetValue(IconOnlyProperty);
    public static void SetIconOnly(DependencyObject value, bool iconOnly) => value.SetValue(IconOnlyProperty, iconOnly);
    public static bool GetSelected(DependencyObject value) => (bool)value.GetValue(SelectedProperty);
    public static void SetSelected(DependencyObject value, bool selected)
    {
        value.SetValue(SelectedProperty, selected);
        AutomationProperties.SetItemStatus(value, selected ? "선택됨" : "");
    }
    public static string GetKind(DependencyObject value) => (string)value.GetValue(KindProperty);
    public static void SetKind(DependencyObject value, string kind) => value.SetValue(KindProperty, kind);
}
