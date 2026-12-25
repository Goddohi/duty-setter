using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using DutySetter.App.Simple;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class V2DatePopupAppearanceTests
{
    [Fact]
    public Task JanuaryPopupOnlyFillsTheSelectedDate() => UiThread.Run(async () =>
    {
        var w=await Window();
        w.WindowStyle=WindowStyle.None;w.ResizeMode=ResizeMode.NoResize;w.Width=1280;w.Height=820;w.Left=20;w.Top=20;w.Show();
        try
        {
            w.Navigate("Workers");await w.LastNavigation;
            await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);w.UpdateLayout();
            UiThread.Click(w,"ToastClose");
            var input=UiThread.Find<DateInput>(w,"EmploymentStart_"+I("A"));
            input.TodayProvider=()=>new DateTime(2027,1,9);
            input.SelectedDate=new(2027,1,15);
            input.IsCalendarOpen=true;
            await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
            var folder=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../../artifacts/v2-match/app"));
            Directory.CreateDirectory(folder);
            var after=Application.Current.TryFindResource("DatePopupDay") is not null;
            HelpPopupTests.SaveOverlay(Assert.IsType<Grid>(w.Content),input.CalendarCard,
                Path.Combine(folder,after?"DatePicker-After.png":"DatePicker-Before.png"));

            var regular=UiThread.Find<Button>(input.CalendarCard,"DateDay_2027-01-10");
            var selected=UiThread.Find<Button>(input.CalendarCard,"DateDay_2027-01-15");
            var today=UiThread.Find<Button>(input.CalendarCard,"DateDay_2027-01-09");
            var arrow=UiThread.Find<Button>(input.CalendarCard,"DateNextMonth");
            var outside=UiThread.Find<Button>(input.CalendarCard,"DateDay_2026-12-31");
            Assert.Equal(Colors.Transparent,Fill(regular));
            Assert.Equal(FontWeights.Normal,regular.FontWeight);
            Assert.Equal(ColorOf("TextPrimary"),Assert.IsType<SolidColorBrush>(regular.Foreground).Color);
            Assert.Equal(ColorOf("Accent"),Fill(selected));
            Assert.Equal(ColorOf("OnAccent"),Assert.IsType<SolidColorBrush>(selected.Foreground).Color);
            Assert.Equal(Colors.Transparent,Fill(today));
            Assert.Equal(FontWeights.Bold,today.FontWeight);
            Assert.Equal(ColorOf("Accent"),Assert.IsType<SolidColorBrush>(today.Foreground).Color);
            Assert.False(outside.IsEnabled);
            Assert.Equal(ColorOf("DisabledText"),Assert.IsType<SolidColorBrush>(outside.Foreground).Color);
            Assert.Equal(Colors.Transparent,Fill(arrow));
            Assert.Equal(32,regular.ActualWidth);
            Assert.True(regular.Margin.Left+regular.Margin.Right>=4);
            Assert.Equal(ColorOf("Accent"),Assert.IsType<SolidColorBrush>(UiThread.Find<Button>(input.CalendarCard,"DateClear").Foreground).Color);
        }
        finally{w.Close();}
    });

    private static Color Fill(Button button)
    {
        button.ApplyTemplate();
        var disc=Assert.IsType<Border>(button.Template.FindName("DateDisc",button));
        return Assert.IsType<SolidColorBrush>(disc.Background).Color;
    }
    private static Color ColorOf(string resource)=>Assert.IsType<SolidColorBrush>(Application.Current.FindResource(resource)).Color;
}
