using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DutySetter.App.Simple;
using static DutySetter.App.UiTests.Step5Fixtures;
namespace DutySetter.App.UiTests;
public class CompactLayoutTests
{
    [Fact] public Task WorkersDatesStayWithinColumnsAndArrowsOnlyFollowHover()=>UiThread.Run(async()=>{
        var m=UsabilityFeedbackTests.Setup(6);var w=await Window(m.Settings,m.Positions);try{w.Navigate("Workers");Assert.NotEqual(Visibility.Visible,UiThread.Find<Button>(w,"WorkerUp_"+I("C")).Visibility);w.Width=1280;w.Height=820;w.Left=20000;w.Show();w.UpdateLayout();var scroll=UiThread.Find<ScrollViewer>(w,"WorkersScroll");Assert.True(scroll.ScrollableWidth<.5);
            foreach(var (id,column) in new[]{("WorkerName_",1),("EmploymentStart_",2),("EmploymentEnd_",3)}){var field=UiThread.Find<FrameworkElement>(w,id+I("C"));var row=(Grid)LogicalTreeHelper.GetParent(field);double right=field.TranslatePoint(new Point(),row).X+field.ActualWidth+field.Margin.Right;Assert.True(right<=row.ColumnDefinitions.Take(column+1).Sum(c=>c.ActualWidth)+.5,$"{id} overlaps column");}
            UiThread.Find<TextBox>(w,"WorkerName_"+I("C")).Focus();await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);Assert.Equal(Visibility.Collapsed,UiThread.Find<Button>(w,"WorkerUp_"+I("C")).Visibility);Assert.Equal("3",UiThread.Find<TextBlock>(w,"WorkerOrder_"+I("C")).Text);
        }finally{w.Close();}
    });
    [Fact] public Task ShiftsSelectorCompactAndRulesFitViewport()=>UiThread.Run(async()=>{
        var m=SimpleSettingsMapper.Write(Basic(6),EmptyPositions,Enum.GetValues<SimpleDay>().Select(d=>SimpleSettingsMapper.Preset(d,d==SimpleDay.Weekday?ShiftPreset.Three:ShiftPreset.Two)).ToArray(),new(false,false,false));var w=await Window(m.Settings,m.Positions);w.Width=1280;w.Height=820;w.Show();try{w.Navigate("Shifts");w.UpdateLayout();var page=(FrameworkElement)((ContentControl)w.FindName("PageHost")).Content;var option=UiThread.Find<RadioButton>(w,"ScheduleMode_0");Assert.True(option.TranslatePoint(new Point(),page).Y<80);var scroll=(ScrollViewer)w.FindName("PageScroll");Assert.True(scroll.ScrollableHeight<.5);var rules=UiThread.Find<Border>(w,"RulesCard");Assert.True(rules.TranslatePoint(new Point(0,rules.ActualHeight),scroll).Y<=scroll.ActualHeight+.5);var help=UiThread.Find<Button>(w,"HelpNightRest");Assert.Equal(14,help.ActualWidth);Assert.Equal(14,help.ActualHeight);}finally{w.Close();}
    });
    [Fact] public Task InitialModalHasOneTitleAndShortDescription()=>UiThread.Run(async()=>{
        var m=UsabilityFeedbackTests.Setup();var w=await Window(m.Settings,m.Positions);try{w.Roster.SelectInitialPositions=null;w.Navigate("Roster");var page=(SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content;await page.Ready;UiThread.Click(w,"GenerateRoster");for(int i=0;i<200&&!AppModal.IsOpen(w);i++)await Task.Delay(10);Assert.Equal("첫 근무표 시작 기준",UiThread.Find<TextBlock>(w,"ModalTitle").Text);Assert.Equal("교대·묶음별로 처음 근무할 사람을 선택하세요.",UiThread.Find<TextBlock>(w,"InitialDescription").Text);UiThread.Click(w,"ModalCancel");await page.LastOperation;}finally{if(AppModal.IsOpen(w))UiThread.Click(w,"ModalCancel");w.Close();}
    });
}