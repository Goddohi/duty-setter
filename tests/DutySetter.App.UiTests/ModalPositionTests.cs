using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DutySetter.App.Simple;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class ModalPositionTests
{
    [Fact]
    public Task RelationTitleAndRadiosStayInPlaceWhenFieldsOpenAndClose()=>UiThread.Run(async()=>
    {
        var fixture=UsabilityFeedbackTests.Setup();
        var window=await Window(fixture.Settings,fixture.Positions);
        window.Width=1280;
        window.Height=820;
        window.Show();
        try
        {
            window.Navigate("Workers");
            UiThread.Click(window,"AddRelation_"+I("A"));
            window.UpdateLayout();
            var title=UiThread.Find<TextBlock>(window,"ModalTitle");
            var solo=UiThread.Find<RadioButton>(window,"RelationSolo");
            var together=UiThread.Find<RadioButton>(window,"RelationTogether");
            var fields=UiThread.Find<WrapPanel>(window,"RelationFields");
            var save=UiThread.Find<Button>(window,"SaveRelation");
            Point At(FrameworkElement element)=>element.PointToScreen(new Point(0,0));
            Point[] Header()=>[At(title),At(solo),At(together)];
            var initial=Header();
            var initialSave=At(save);
            Assert.Equal(Visibility.Collapsed,fields.Visibility);
            ClickOption(together);
            window.UpdateLayout();
            Assert.True(together.IsChecked);
            Assert.Equal(Visibility.Visible,fields.Visibility);
            Assert.Equal(initial,Header());
            Assert.True(At(save).Y>initialSave.Y);
            InputPolishTests.Capture(window,"RelationModalAnchored");
            ClickOption(solo);
            window.UpdateLayout();
            Assert.True(solo.IsChecked);
            Assert.Equal(initial,Header());
            Assert.Equal(initialSave,At(save));
        }
        finally
        {
            if(AppModal.IsOpen(window))UiThread.Click(window,"ModalCancel");
            window.Close();
        }
    });

    private static void ClickOption(RadioButton option)
    {
        var target=Assert.IsAssignableFrom<UIElement>(option.InputHitTest(new Point(9,option.ActualHeight/2)));
        target.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,0,MouseButton.Left){RoutedEvent=Mouse.PreviewMouseDownEvent});
    }
}
