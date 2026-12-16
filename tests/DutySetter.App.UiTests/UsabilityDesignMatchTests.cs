using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DutySetter.App.Simple;
using static DutySetter.App.UiTests.Step5Fixtures;
namespace DutySetter.App.UiTests;
public class UsabilityDesignMatchTests
{
    [Fact] public Task RequestedEightStatesCapture()=>UiThread.Run(async()=>{
        var m=UsabilityFeedbackTests.Setup(30);var s=m.Settings with {Workers=m.Settings.Workers.Select((p,i)=>p with {Name="가상"+(i+1).ToString("00")}).ToArray()};
        var w=await Window(s,m.Positions);w.Width=1280;w.Height=820;w.Show();
        string root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../../artifacts/simple-ui/design-match"));Directory.CreateDirectory(root);
        async Task Capture(string name){await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);w.UpdateLayout();Save((FrameworkElement)w.Content,Path.Combine(root,name+".png"));}
        try{
            w.Navigate("Workers");var page=(SimpleWorkersPage)((ContentControl)w.FindName("PageHost")).Content;w.UpdateLayout();UiThread.Find<ScrollViewer>(w,"WorkersScroll").ScrollToEnd();await Capture("Workers30");UiThread.Find<ScrollViewer>(w,"WorkersScroll").ScrollToTop();page.ShowDropIndicator(s.Workers[2].Id,true);await Capture("WorkersDrag");page.ShowDropIndicator(null);
            UiThread.Click(w,"AddRelation_"+s.Workers[0].Id);UiThread.Find<RadioButton>(w,"RelationTogether").IsChecked=true;UiThread.Find<ComboBox>(w,"RelationPartner").SelectedValue=s.Workers[1].Id;UiThread.Find<DateInput>(w,"RelationFrom").Text="20261201";UiThread.Find<DateInput>(w,"RelationTo").Text="20261231";await Capture("RelationModal");UiThread.Click(w,"ModalCancel");
            w.Navigate("Shifts");UiThread.Find<RadioButton>(w,"ScheduleMode_2").IsChecked=true;await Capture("ScheduleModes");await Capture("InlineRules");var help=UiThread.Find<Button>(w,"HelpNightRest");help.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0){RoutedEvent=System.Windows.Input.Mouse.MouseEnterEvent});await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);var tip=(ToolTip)help.ToolTip;Assert.True(tip.ActualWidth>0);CaptureTip((FrameworkElement)w.Content,help,tip,Path.Combine(root,"RuleHelpHover.png"));help.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0){RoutedEvent=System.Windows.Input.Mouse.MouseLeaveEvent});w.Session.DiscardInputs();
            await Create(w.Roster,m.Positions);w.Navigate("Roster");var roster=(SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content;await roster.Ready;UiThread.Click(w,"ListView");await Capture("SaturdayList");
            await Create(w.Roster,m.Positions,"2026-10");Assert.True(await w.Roster.ConfirmAsync());Assert.True(await w.Roster.OpenMonthAsync("2026-12"));w.Navigate("Roster");await ((SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content).Ready;await Capture("MissingPreviousMonth");
        }finally{if(AppModal.IsOpen(w))UiThread.Click(w,"ModalCancel");w.Close();}
        var first=UsabilityFeedbackTests.Setup();var initial=await Window(first.Settings,first.Positions);initial.Show();try{initial.Roster.SelectInitialPositions=null;initial.Navigate("Roster");var page=(SimpleRosterPage)((ContentControl)initial.FindName("PageHost")).Content;await page.Ready;UiThread.Click(initial,"GenerateRoster");for(int i=0;i<200&&!AppModal.IsOpen(initial);i++)await Task.Delay(10);Assert.True(AppModal.IsOpen(initial));await initial.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);initial.UpdateLayout();Save((FrameworkElement)initial.Content,Path.Combine(root,"InitialPositionsModal.png"));UiThread.Click(initial,"ModalCancel");await page.LastOperation;}finally{if(AppModal.IsOpen(initial))UiThread.Click(initial,"ModalCancel");initial.Close();}
    });
    private static void CaptureTip(FrameworkElement surface,Button anchor,ToolTip tip,string path)
    {
        RenderTargetBitmap Render(FrameworkElement element){var b=new RenderTargetBitmap((int)Math.Ceiling(element.ActualWidth),(int)Math.Ceiling(element.ActualHeight),96,96,PixelFormats.Pbgra32);b.Render(element);return b;}
        var background=Render(surface);var bubble=Render(tip);var point=anchor.TranslatePoint(new Point(0,anchor.ActualHeight+6),surface);var visual=new DrawingVisual();using(var dc=visual.RenderOpen()){dc.DrawImage(background,new Rect(0,0,background.Width,background.Height));dc.DrawImage(bubble,new Rect(point.X,point.Y,bubble.Width,bubble.Height));}var combined=new RenderTargetBitmap(background.PixelWidth,background.PixelHeight,96,96,PixelFormats.Pbgra32);combined.Render(visual);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(combined));using var stream=File.Create(path);png.Save(stream);
    }    private static void Save(FrameworkElement surface,string path){var bitmap=new RenderTargetBitmap((int)Math.Ceiling(surface.ActualWidth),(int)Math.Ceiling(surface.ActualHeight),96,96,PixelFormats.Pbgra32);bitmap.Render(surface);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));using var stream=File.Create(path);png.Save(stream);}
}