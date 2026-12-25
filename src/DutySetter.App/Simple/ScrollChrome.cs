using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace DutySetter.App.Simple;

public static class ScrollChrome
{
    private const double IdleOpacity = .22;
    private static readonly DependencyPropertyKey RecentlyScrolledPropertyKey =
        DependencyProperty.RegisterAttachedReadOnly("RecentlyScrolled", typeof(bool), typeof(ScrollChrome), new PropertyMetadata(false));
    public static readonly DependencyProperty RecentlyScrolledProperty = RecentlyScrolledPropertyKey.DependencyProperty;
    public static bool GetRecentlyScrolled(DependencyObject element) => (bool)element.GetValue(RecentlyScrolledProperty);

    public static readonly DependencyProperty RevealedProperty = DependencyProperty.RegisterAttached(
        "Revealed", typeof(bool), typeof(ScrollChrome), new PropertyMetadata(false, RevealChanged));
    public static bool GetRevealed(DependencyObject element) => (bool)element.GetValue(RevealedProperty);
    public static void SetRevealed(DependencyObject element, bool value) => element.SetValue(RevealedProperty, value);

    private static readonly DependencyProperty TimerProperty =
        DependencyProperty.RegisterAttached("Timer", typeof(DispatcherTimer), typeof(ScrollChrome));

    static ScrollChrome()
    {
        EventManager.RegisterClassHandler(typeof(ScrollViewer), ScrollViewer.ScrollChangedEvent,
            new ScrollChangedEventHandler(NotifyScroll), true);
    }

    private static void NotifyScroll(object sender, ScrollChangedEventArgs e)
    {
        if (sender is not ScrollViewer view || e.OriginalSource != view ||
            (e.VerticalChange == 0 && e.HorizontalChange == 0) ||
            Application.Current.TryFindResource("UiHighContrast") is true) return;
        if (view.GetValue(TimerProperty) is not DispatcherTimer timer)
        {
            timer = new DispatcherTimer(DispatcherPriority.Background, view.Dispatcher)
            {
                Interval = TimeSpan.FromMilliseconds(650)
            };
            timer.Tick += (_, _) => Reset(view, timer);
            view.Unloaded += (_, _) => Reset(view, timer);
            view.SetValue(TimerProperty, timer);
        }
        timer.Stop();
        view.SetValue(RecentlyScrolledPropertyKey, true);
        timer.Start();
    }

    private static void Reset(ScrollViewer view, DispatcherTimer timer)
    {
        timer.Stop();
        view.SetValue(RecentlyScrolledPropertyKey, false);
    }

    private static void RevealChanged(DependencyObject target, DependencyPropertyChangedEventArgs e)
    {
        if (target is not Border thumb) return;
        double from = thumb.Opacity;
        double to = (bool)e.NewValue ? 1 : IdleOpacity;
        thumb.BeginAnimation(UIElement.OpacityProperty, null);
        thumb.Opacity = to;
        if (SystemParameters.ClientAreaAnimation && thumb.IsLoaded)
            thumb.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(150))
                { FillBehavior = FillBehavior.Stop });
    }
}
