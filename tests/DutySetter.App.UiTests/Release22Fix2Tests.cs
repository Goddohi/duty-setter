using System.Globalization;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DutySetter.App.Simple;
using Xunit.Abstractions;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class Release22Fix2Tests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(800)]
    [InlineData(880)]
    [InlineData(900)]
    [InlineData(1024)]
    [InlineData(1280)]
    [InlineData(1560)]
    public Task RecentWarningFitsAndStaysAccessible(int width)=>UiThread.Run(async()=>
    {
        var w=await Release22Fix1Tests.December(requiredStaffing:true, borderless:false);
        try
        {
            await Release22Fix1Tests.Edit(w,31,I("F"));
            UiThread.Click(w,"ToastClose");
            w.Width=width;w.Height=750;
            var scroll=(ScrollViewer)w.FindName("PageScroll");
            await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
            scroll.ScrollToBottom();
            await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
            w.UpdateLayout();
            Assert.InRange(w.ActualWidth,width-1,width+1);
            var section=UiThread.Find<Expander>(w,"RosterWarnings");
            Assert.False(section.IsExpanded);
            var toggle=Assert.IsType<ToggleButton>(section.Template.FindName("PART_HeaderSite",section));
            var arrow=Assert.IsType<UiGlyph>(section.Template.FindName("Arrow",section));
            var full=Assert.IsType<string>(section.Tag);
            Assert.Contains("12월 31일",full);
            Assert.Contains("가상F",full);
            Assert.Contains("휴가·불가일",full);
            var summary=Assert.Single(Descendants(toggle).OfType<TextBlock>(),b=>b.Text==full);
            Rect Bounds(FrameworkElement item)=>item.TransformToAncestor(section).TransformBounds(new Rect(item.RenderSize));
            var text=Bounds(summary);
            var icon=Bounds(arrow);
            var header=Bounds(toggle);
            output.WriteLine($"window={width} header={section.ActualWidth:F1} summary={text.Left:F1}..{text.Right:F1} arrow={icon.Left:F1}..{icon.Right:F1}");
            Capture(w,width);
            Assert.True(arrow.IsVisible && icon.Width>0 && icon.Height>0 && arrow.Text.Length>0);
            Assert.True(icon.Right<=section.ActualWidth+0.5,$"Arrow right {icon.Right} exceeds {section.ActualWidth} DIP");
            Assert.True(header.Contains(icon)&&header.Contains(text));
            Assert.True(summary.IsVisible && text.Width>0 && text.Left>=0 && text.Right<=icon.Left);
            Assert.Equal(0,scroll.ScrollableWidth);
            var viewport=scroll.Template.FindName("PART_ScrollContentPresenter",scroll) as FrameworkElement ?? scroll;
            var visible=new Rect(viewport.RenderSize);
            foreach(var element in new FrameworkElement[]{summary,arrow})
                Assert.True(visible.Contains(element.TransformToAncestor(viewport).TransformBounds(new Rect(element.RenderSize))));
            var natural=new FormattedText(full,CultureInfo.CurrentCulture,summary.FlowDirection,
                new Typeface(summary.FontFamily,summary.FontStyle,summary.FontWeight,summary.FontStretch),summary.FontSize,
                summary.Foreground,VisualTreeHelper.GetDpi(summary).PixelsPerDip);
            if(width==800)Assert.True(text.Width<natural.Width);
            if(width>=1024)Assert.True(text.Width+1>=natural.Width);
            Assert.Equal(TextTrimming.CharacterEllipsis,summary.TextTrimming);
            Assert.Contains(full,Assert.IsType<string>(toggle.ToolTip));
            var accessible=UIElementAutomationPeer.CreatePeerForElement(toggle)!.GetName();
            Assert.Contains(full,accessible);
            Assert.Equal(UIElementAutomationPeer.CreatePeerForElement(section)!.GetName(),accessible);

            Assert.True(toggle.IsTabStop && toggle.Focus());
            var collapsedGlyph=arrow.Glyph;
            foreach(var key in new[]{Keyboard.KeyDownEvent,Keyboard.KeyUpEvent})
                toggle.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(toggle)!,
                    Environment.TickCount,Key.Space){RoutedEvent=key});
            w.UpdateLayout();
            Assert.True(section.IsExpanded);
            Assert.NotEqual(collapsedGlyph,arrow.Glyph);
            Assert.True(Bounds(arrow).Right<=section.ActualWidth+0.5);
            UiThread.Click(w,"Violation_UNAVAILABLE_2026-12-31");
            Assert.Equal(I("F"),UiThread.Find<ComboBox>(w,"EditWorker").SelectedValue);
        }
        finally{w.Close();}
    });

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++)
        {
            var child=VisualTreeHelper.GetChild(parent,i);
            yield return child;
            foreach(var item in Descendants(child))yield return item;
        }
    }

    private static void Capture(MainWindow w,int width)
    {
        var folder=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../../artifacts/2.2.0/fix2"));
        Directory.CreateDirectory(folder);
        var content=(Grid)w.Content;
        var bitmap=new RenderTargetBitmap((int)Math.Ceiling(content.ActualWidth),(int)Math.Ceiling(content.ActualHeight),96,96,PixelFormats.Pbgra32);
        bitmap.Render(content);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file=File.Create(Path.Combine(folder,$"Warning-{width}.png"));
        encoder.Save(file);
    }
}
