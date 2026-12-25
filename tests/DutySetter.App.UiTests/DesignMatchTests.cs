using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DutySetter.App.Simple;
using static DutySetter.App.UiTests.Step5Fixtures;
namespace DutySetter.App.UiTests;
public class DesignMatchTests
{
    [Fact] public Task FourApprovedScreensCapture()=>UiThread.Run(async()=>{
        string[] names=["가상A","가상B","가상C","가상D","가상E","가상F"];
        var s=Basic(6);s=s with {Workers=s.Workers.Select((w,i)=>w with {Name=names[i],EmploymentStart=new DateOnly(2024,3,2)}).ToArray()};
        var mapped=SimpleSettingsMapper.Write(s,EmptyPositions,[SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Three),SimpleSettingsMapper.Preset(SimpleDay.Saturday,ShiftPreset.Two),SimpleSettingsMapper.Preset(SimpleDay.Holiday,ShiftPreset.Two)],new(false,false,false));
        s=mapped.Settings with {Rules=mapped.Settings.Rules.Append(new RuleConfig("design-pair",RuleKind.WorkRelation,true,Severity.Required,new WorkRelationParams(RelationKind.Together,s.Workers[0].Id,s.Workers[1].Id,new(2026,12,1),new(2027,2,28)){SharedSlot=true})).ToArray()};
        var w=await Window(s,mapped.Positions);w.Width=1280;w.Height=820;w.Show();w.ConfirmUnsavedChanges=_=>true;w.Roster.Confirm=_=>true;
        try{
            await w.Roster.OpenMonthAsync("2026-12");Assert.True(w.Roster.AcceptPositions(mapped.Positions));await w.Roster.GenerateAsync();Assert.NotNull(w.Roster.Draft);
            var root=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../../artifacts/simple-ui/design-match"));Directory.CreateDirectory(root);
            foreach(var key in new[]{"Workers","Holidays","Shifts","Roster"}){
                w.Navigate(key);if(key=="Roster")await ((SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content).Ready;
                await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);w.UpdateLayout();
                Capture((FrameworkElement)w.Content,Path.Combine(root,key+".png"));
            }
            w.Width=1100;w.Height=640;w.UpdateLayout();UiThread.Find<ScrollViewer>(w,"CountsScroll").ScrollToEnd();w.UpdateLayout();Capture((FrameworkElement)w.Content,Path.Combine(root,"RosterSmall.png"));w.Width=1280;w.Height=820;
            w.Navigate("Shifts");foreach(int mode in new[]{1,2,3}){UiThread.Find<RadioButton>(w,"ScheduleMode_"+mode).IsChecked=true;if(mode==3)UiThread.Click(w,"Mode_Weekday_Duty");await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);w.UpdateLayout();Capture((FrameworkElement)w.Content,Path.Combine(root,mode==3?"ScheduleGrouping.png":"ScheduleGrouping"+mode+".png"));}
            w.Navigate("Workers");var date=UiThread.Find<DateInput>(w,"EmploymentStart_"+s.Workers[0].Id);date.TodayProvider=()=>new DateTime(2026,12,16);date.SelectedDate=new DateTime(2026,12,1);date.IsCalendarOpen=true;await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);w.UpdateLayout();var surface=(FrameworkElement)w.Content;var bitmap=Bitmap(surface);var calendarBitmap=Bitmap(date.CalendarCard);var origin=date.TranslatePoint(new Point(8,date.ActualHeight+14),surface);var visual=new DrawingVisual();using(var context=visual.RenderOpen()){context.DrawImage(bitmap,new Rect(0,0,bitmap.Width,bitmap.Height));context.DrawImage(calendarBitmap,new Rect(origin.X,origin.Y,calendarBitmap.Width,calendarBitmap.Height));}var combined=new RenderTargetBitmap(bitmap.PixelWidth,bitmap.PixelHeight,96,96,PixelFormats.Pbgra32);combined.Render(visual);Save(combined,Path.Combine(root,"DatePopup.png"));Capture(date.CalendarCard,Path.Combine(root,"DatePopupCard.png"));date.IsCalendarOpen=false;
            w.UseAppDialogs();UiThread.Find<TextBox>(w,"WorkerName_"+s.Workers[0].Id).Text="가상A 변경";w.Navigate("Holidays");await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);w.UpdateLayout();Capture((FrameworkElement)w.Content,Path.Combine(root,"UnsavedModal.png"));UiThread.Click(w,"ModalCancel");await w.LastNavigation;
        }finally{w.ConfirmUnsavedChanges=_=>true;w.Close();}
    });
    private static RenderTargetBitmap Bitmap(FrameworkElement surface){var bitmap=new RenderTargetBitmap((int)Math.Ceiling(surface.ActualWidth),(int)Math.Ceiling(surface.ActualHeight),96,96,PixelFormats.Pbgra32);bitmap.Render(surface);return bitmap;}
    private static void Save(RenderTargetBitmap bitmap,string path){var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var stream=File.Create(path);encoder.Save(stream);}
    private static void Capture(FrameworkElement surface,string path)=>Save(Bitmap(surface),path);
}
