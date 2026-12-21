using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DutySetter.App.Simple;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class V2StartCardAppearanceTests
{
    [Fact]
    public Task UnchangedStartUsesTheSameTwoLineRowAsOtherTracks() => UiThread.Run(async () =>
    {
        var w=await Window(Own(),OwnPositions);
        w.WindowStyle=WindowStyle.None;w.ResizeMode=ResizeMode.NoResize;w.Width=1280;w.Height=820;w.Left=20;w.Top=20;w.Show();
        try
        {
            await Create(w.Roster,OwnPositions,"2026-10");
            Assert.True(await w.Roster.ConfirmAsync());
            await Create(w.Roster,OwnPositions);
            var current=w.Session.Current;
            Assert.True(w.Session.Change(current with {Tracks=current.Tracks.Select(t=>t.Id==I("week")?t with {PeoplePerDay=2}:t).ToArray()}));
            Assert.True(await w.Session.SaveAsync());
            Assert.True(await w.Roster.OpenMonthAsync("2026-12"));
            w.Navigate("Roster");await w.LastNavigation;
            var page=Assert.IsType<SimpleRosterPage>(((ContentControl)w.FindName("PageHost")).Content);
            await page.Ready;
            await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
            UiThread.Click(w,"ToastClose");w.UpdateLayout();
            Assert.True(w.Roster.NeedsStartBasisReview);
            var folder=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../../artifacts/v2-match/app"));
            Directory.CreateDirectory(folder);
            bool after;
            try{UiThread.Find<FrameworkElement>(w,"TurnItem_"+I("week"));after=true;}catch(KeyNotFoundException){after=false;}
            var bitmap=new RenderTargetBitmap(1280,820,96,96,PixelFormats.Pbgra32);
            bitmap.Render(Assert.IsType<Grid>(w.Content));
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
            using(var output=File.Create(Path.Combine(folder,after?"StartTurnCard-After.png":"StartTurnCard-Before.png")))png.Save(output);
            var weekday=UiThread.Find<FrameworkElement>(w,"TurnItem_"+I("week"));
            var saturday=UiThread.Find<FrameworkElement>(w,"TurnItem_"+I("sat"));
            Assert.Equal(weekday.ActualHeight,saturday.ActualHeight);
            Assert.Equal("",UiThread.Find<TextBlock>(weekday,"TurnDetails_"+I("week")).Text);
            Assert.Equal("이번 초안은 A부터",UiThread.Find<TextBlock>(weekday,"DraftNextTurn_"+I("week")).Text);
            UiThread.Click(w,"ChangeNextPositions");
            await MonthlyQueueUiTests.WaitForDialog(w,page);
            Assert.Equal("저장한 차례 A · 이번 권장 시작 A",UiThread.Find<TextBlock>(w,"RecoveryBasisDetail_"+I("week")).Text);
            UiThread.Click(w,"ModalCancel");await page.LastOperation;
        }
        finally{if(AppModal.IsOpen(w))UiThread.Click(w,"ModalCancel");w.Close();}
    });
}
