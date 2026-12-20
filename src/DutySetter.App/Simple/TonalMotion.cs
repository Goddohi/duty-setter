using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DutySetter.App.Simple;

public static class TonalMotion
{
    public static readonly DependencyProperty KeyboardInputProperty = DependencyProperty.RegisterAttached(
        "KeyboardInput", typeof(bool), typeof(TonalMotion),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));
    public static bool GetKeyboardInput(DependencyObject element) => (bool)element.GetValue(KeyboardInputProperty);
    public static void SetKeyboardInput(DependencyObject element, bool value) => element.SetValue(KeyboardInputProperty, value);

    public static readonly DependencyProperty EmbeddedFieldProperty = DependencyProperty.RegisterAttached(
        "EmbeddedField", typeof(bool), typeof(TonalMotion), new PropertyMetadata(false));
    public static bool GetEmbeddedField(DependencyObject element) => (bool)element.GetValue(EmbeddedFieldProperty);
    public static void SetEmbeddedField(DependencyObject element, bool value) => element.SetValue(EmbeddedFieldProperty, value);

    public static readonly DependencyProperty PopupDurationProperty = DependencyProperty.RegisterAttached(
        "PopupDuration", typeof(int), typeof(TonalMotion), new PropertyMetadata(0, WatchPopup));
    public static int GetPopupDuration(DependencyObject element) => (int)element.GetValue(PopupDurationProperty);
    public static void SetPopupDuration(DependencyObject element, int value) => element.SetValue(PopupDurationProperty, value);

    private static long pointerAt = -1000;
    private static bool PointerGesture => Environment.TickCount64 - pointerAt < 500;
    private static bool MotionEnabled => SystemParameters.ClientAreaAnimation
        && Application.Current.TryFindResource("UiHighContrast") is not true;

    static TonalMotion()
    {
        EventManager.RegisterClassHandler(typeof(Button), Mouse.PreviewMouseDownEvent, new MouseButtonEventHandler(BeginPress));
        EventManager.RegisterClassHandler(typeof(Button), Mouse.PreviewMouseUpEvent, new MouseButtonEventHandler(EndPress));
        EventManager.RegisterClassHandler(typeof(Button), Mouse.MouseLeaveEvent, new MouseEventHandler(EndPress));
        EventManager.RegisterClassHandler(typeof(Button), Mouse.LostMouseCaptureEvent, new MouseEventHandler(EndPress));
    }

    internal static void ObserveInput(Window window)
    {
        window.AddHandler(UIElement.PreviewMouseDownEvent, new MouseButtonEventHandler((_, e) =>
        {
            if (e.ButtonState != MouseButtonState.Pressed) return;
            pointerAt = Environment.TickCount64;
            SetKeyboardInput(window, false);
        }), true);
        window.AddHandler(UIElement.PreviewKeyDownEvent, new KeyEventHandler((_, _) =>
        {
            pointerAt = -1000;
            SetKeyboardInput(window, true);
        }), true);
    }

    private static void BeginPress(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || e.ButtonState != MouseButtonState.Pressed) return;
        pointerAt = Environment.TickCount64;
        if (!MotionEnabled || sender is not Button { IsEnabled: true } button ||
            button.Template?.FindName("Frame", button) is not Border frame) return;
        if (frame.RenderTransform is not ScaleTransform)
        {
            frame.RenderTransformOrigin = new(.5, .5);
            frame.RenderTransform = new ScaleTransform();
        }
        Scale(frame, .97, 110);
    }

    private static void EndPress(object sender, MouseEventArgs e)
    {
        if (sender is Button button && button.Template?.FindName("Frame", button) is Border { RenderTransform: ScaleTransform } frame)
            Scale(frame, 1, MotionEnabled ? 150 : 0);
    }

    internal static void ShowModal(Grid overlay)
    {
        if (!PointerGesture || !MotionEnabled) return;
        if (overlay.Children.Count > 0 && overlay.Children[0] is FrameworkElement card)
            Enter(card, 240, new(.5, 0), fade: false);
        overlay.BeginAnimation(UIElement.OpacityProperty, Ease(0, 1, 240));
    }

    internal static void CloseModal(Grid overlay, Action finish)
    {
        if (!overlay.IsHitTestVisible) return;
        if (!PointerGesture || !MotionEnabled) { finish(); return; }
        overlay.IsHitTestVisible = false;
        overlay.IsEnabled = false;
        if (overlay.Children.Count > 0 && overlay.Children[0] is FrameworkElement card)
            Scale(card, .95, 200);
        var fade = Ease(overlay.Opacity, 0, 200);
        fade.Completed += (_, _) => finish();
        overlay.BeginAnimation(UIElement.OpacityProperty, fade);
    }

    private static void WatchPopup(DependencyObject target, DependencyPropertyChangedEventArgs e)
    {
        if (target is not Popup popup) return;
        if ((int)e.OldValue > 0) popup.Opened -= PopupOpened;
        if ((int)e.NewValue > 0) popup.Opened += PopupOpened;
    }

    private static void PopupOpened(object? sender, EventArgs e)
    {
        if (sender is not Popup { Child: FrameworkElement child } popup) return;
        bool animate = MotionEnabled && (PointerGesture ||
            GetPopupDuration(popup) == 140 && popup.PlacementTarget is { IsMouseOver: true });
        popup.PopupAnimation = animate ? PopupAnimation.Fade : PopupAnimation.None;
        if (!animate) return;
        child.UpdateLayout();
        Point origin = new(0, 0);
        if (popup.PlacementTarget is FrameworkElement anchor &&
            PresentationSource.FromVisual(anchor) != null && PresentationSource.FromVisual(child) != null)
        {
            Point relative = child.PointFromScreen(anchor.PointToScreen(new(anchor.ActualWidth / 2, anchor.ActualHeight / 2)));
            origin = new(child.ActualWidth > 0 ? Math.Clamp(relative.X / child.ActualWidth, 0, 1) : 0,
                relative.Y > child.ActualHeight / 2 ? 1 : 0);
        }
        Enter(child, GetPopupDuration(popup), origin, fade: true);
    }

    private static void Enter(FrameworkElement element, int milliseconds, Point origin, bool fade)
    {
        element.RenderTransformOrigin = origin;
        element.RenderTransform = new ScaleTransform(.95, .95);
        Scale(element, 1, milliseconds);
        if (fade) element.BeginAnimation(UIElement.OpacityProperty, Ease(0, 1, milliseconds));
    }

    private static void Scale(UIElement element, double target, int milliseconds)
    {
        if (element.RenderTransform is not ScaleTransform transform) return;
        transform.BeginAnimation(ScaleTransform.ScaleXProperty, Ease(transform.ScaleX, target, milliseconds));
        transform.BeginAnimation(ScaleTransform.ScaleYProperty, Ease(transform.ScaleY, target, milliseconds));
    }

    private static DoubleAnimation Ease(double from, double to, int milliseconds) =>
        new(from, to, new Duration(TimeSpan.FromMilliseconds(milliseconds)))
        { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
}
