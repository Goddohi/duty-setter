using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class HelpPopupTests
{
    private static readonly string[] Ids=["HelpNightRest","HelpTotalBalance","HelpHolidayBalance","HelpDailyWorkLimit"];

    [Theory]
    [InlineData("HelpNightRest","연속 야간이 끝난 뒤 하루 쉽니다. 예: 화·수 연속 야간은 가능하며, 수요일 야간이 마지막이면 목요일은 쉽니다.")]
    [InlineData("HelpTotalBalance","월 근무 횟수 차이를 줄입니다. 예: A와 B의 전체 근무 횟수를 가깝게 맞춥니다.")]
    [InlineData("HelpHolidayBalance","휴일 근무를 골고루 나눕니다. 예: 일요일·공휴일 당직이 한 사람에게 몰리지 않게 합니다.")]
    [InlineData("HelpDailyWorkLimit","주간 07–15 후 같은 날 저녁 15–23 근무를 허용할지 정합니다. 1교대는 하루 한 번만, 2교대는 두 번까지입니다.")]
    public Task HoverShowsOneUnclippedPopupWithTheCompleteHelp(string id,string expected) => UiThread.Run(async () =>
    {
        var w=await OpenShifts();
        try
        {
            var icon=UiThread.Find<Button>(w,id);
            Assert.InRange(icon.ActualWidth,13.9,14.1);
            Hover(icon,true);
            await Layout(w);
            Assert.DoesNotContain(Ancestors(icon),e=>e.ToolTip is not null);
            var popup=UiThread.Find<Popup>(w,id+"_Popup");
            Assert.Same(icon,popup.PlacementTarget);
            Assert.True(popup.IsOpen);
            Assert.Single(Ids.Select(key=>UiThread.Find<Popup>(w,key+"_Popup")),p=>p.IsOpen);
            var bubble=Assert.IsType<Border>(popup.Child);
            var text=Assert.IsType<TextBlock>(bubble.Child);
            Assert.Equal(expected,text.Text);
            Assert.Equal(TextWrapping.Wrap,text.TextWrapping);
            Assert.Equal(TextTrimming.None,text.TextTrimming);
            Assert.Equal(new Thickness(12,8,12,8),bubble.Padding);
            Assert.InRange(bubble.ActualWidth,200,320.01);
            var dpi=VisualTreeHelper.GetDpi(text);
            var measured=new FormattedText(expected,CultureInfo.GetCultureInfo("ko-KR"),text.FlowDirection,
                new Typeface(text.FontFamily,text.FontStyle,text.FontWeight,text.FontStretch),
                text.FontSize,text.Foreground,dpi.PixelsPerDip) {MaxTextWidth=text.ActualWidth};
            Assert.True(text.ActualHeight>=measured.Height-.5);
            Assert.True(bubble.ActualHeight>=text.ActualHeight+bubble.Padding.Top+bubble.Padding.Bottom-.5);
            Assert.True(ScreenBounds(bubble).Top>=ScreenBounds(icon).Bottom);
            SaveOverlay((FrameworkElement)w.Content,bubble,Artifact(id+".png"));
            Hover(icon,false);
            Assert.False(popup.IsOpen);
        }
        finally{w.Close();}
    });

    [Fact]
    public Task SwitchingIconsReplacesTheOpenPopupAndUsesTheSpaceAboveNearScreenBottom() => UiThread.Run(async () =>
    {
        var w=await OpenShifts();
        try
        {
            var first=UiThread.Find<Button>(w,Ids[0]);
            var second=UiThread.Find<Button>(w,Ids[1]);
            Hover(first,true);
            await Layout(w);
            Hover(second,true);
            await Layout(w);
            int visible=Ids.Select(id=>UiThread.Find<Button>(w,id)).Count(button=>button.ToolTip is ToolTip {IsOpen:true})
                +Ids.Count(id=>FindPopup(w,id) is {IsOpen:true});
            Assert.Equal(1,visible);
            Assert.False(UiThread.Find<Popup>(w,Ids[0]+"_Popup").IsOpen);
            var popup=UiThread.Find<Popup>(w,Ids[1]+"_Popup");
            Assert.True(popup.IsOpen);
            Hover(second,false);

            var area=SystemParameters.WorkArea;
            var dpi=VisualTreeHelper.GetDpi(second);
            var monitor=new Rect(area.X*dpi.DpiScaleX,area.Y*dpi.DpiScaleY,area.Width*dpi.DpiScaleX,area.Height*dpi.DpiScaleY);
            w.Top+=(monitor.Bottom-ScreenBounds(second).Bottom)/dpi.DpiScaleY-3;
            w.Left+=(monitor.Right-ScreenBounds(second).Right)/dpi.DpiScaleX-4;
            await Layout(w);
            Hover(second,true);
            await Layout(w);
            Assert.True(popup.IsOpen);
            var bubble=Assert.IsType<Border>(popup.Child);
            var bounds=ScreenBounds(bubble);
            Assert.InRange(monitor.Bottom-ScreenBounds(second).Bottom,1,7);
            Assert.True(bounds.Bottom<=ScreenBounds(second).Top+1);
            Assert.True(monitor.Contains(bounds),$"Popup {bounds} must fit work area {monitor}.");
            SaveOverlay((FrameworkElement)w.Content,bubble,Artifact("NearScreenEdge.png"));
            w.Navigate("Workers");
            await Layout(w);
            Assert.False(popup.IsOpen);
        }
        finally{w.Close();}
    });

    private static Popup? FindPopup(DependencyObject w,string id)
    {
        try{return UiThread.Find<Popup>(w,id+"_Popup");}
        catch(KeyNotFoundException){return null;}
    }

    private static async Task<MainWindow> OpenShifts()
    {
        var w=await Window();
        var area=SystemParameters.WorkArea;
        w.WindowStartupLocation=WindowStartupLocation.Manual;
        w.Left=area.Left+14;
        w.Top=area.Top+12;
        w.Width=Math.Min(1280,area.Width-28);
        w.Height=Math.Min(820,area.Height-24);
        w.Show();w.Navigate("Shifts");
        await Layout(w);
        return w;
    }

    private static IEnumerable<FrameworkElement> Ancestors(FrameworkElement start)
    {
        for(FrameworkElement? element=start;element is not null;element=VisualTreeHelper.GetParent(element) as FrameworkElement)yield return element;
    }
    private static async Task Layout(Window w)
    {
        w.UpdateLayout();
        await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
    }
    internal static void Hover(Button icon,bool entered)=>icon.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,0)
        {RoutedEvent=entered?Mouse.MouseEnterEvent:Mouse.MouseLeaveEvent});
    private static Rect ScreenBounds(FrameworkElement element)=>new(element.PointToScreen(new Point()),
        element.PointToScreen(new Point(element.ActualWidth,element.ActualHeight)));

    private static string Artifact(string name)
    {
        string folder=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../../artifacts/ui-v2-match/feedback-1220/tooltips"));
        Directory.CreateDirectory(folder);
        return Path.Combine(folder,name);
    }

    internal static void SaveOverlay(FrameworkElement surface,FrameworkElement bubble,string path)
    {
        var dpi=VisualTreeHelper.GetDpi(surface);
        var offset=bubble.PointToScreen(new Point())-surface.PointToScreen(new Point());
        var hostRect=new Rect(0,0,surface.ActualWidth,surface.ActualHeight);
        var hintRect=new Rect(offset.X/dpi.DpiScaleX,offset.Y/dpi.DpiScaleY,bubble.ActualWidth,bubble.ActualHeight);
        var canvas=Rect.Union(hostRect,hintRect);
        var drawing=new DrawingVisual();
        using(var dc=drawing.RenderOpen())
        {
            var translate=new TranslateTransform(-canvas.X,-canvas.Y);
            dc.PushTransform(translate);
            dc.DrawRectangle(new VisualBrush(surface),null,hostRect);
            dc.DrawRectangle(new VisualBrush(bubble),null,hintRect);
            dc.Pop();
        }
        var image=new RenderTargetBitmap((int)Math.Ceiling(canvas.Width*dpi.DpiScaleX),(int)Math.Ceiling(canvas.Height*dpi.DpiScaleY),
            dpi.PixelsPerInchX,dpi.PixelsPerInchY,PixelFormats.Pbgra32);
        image.Render(drawing);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
        using var stream=File.Create(path);png.Save(stream);
    }
}
