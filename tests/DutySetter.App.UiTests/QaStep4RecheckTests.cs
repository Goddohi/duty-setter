using System.Windows.Controls;
using DutySetter.App.ViewModels;
using DutySetter.App.Views;

namespace DutySetter.App.UiTests;

public class QaStep4RecheckTests
{
    private static async Task<MainWindow> ConfiguredWindow()
    {
        var window=new MainWindow(UiThread.Root(),false);window.ConfirmUnsavedChanges=_=>true;
        Assert.True(window.Session.Change(Own()));foreach(var t in window.Session.Current.Tracks.ToArray())Assert.True(window.Session.PutTrack(t,t.QueueWorkerIds[0]));Assert.True(await window.Session.SaveAsync());return window;
    }
    private static async Task HeaderSave(MainWindow window)
    {
        UiThread.Click(window,"SaveSettings");while(window.Session.Busy)await Task.Delay(10);Assert.False(window.Session.Dirty,window.Session.Message);
    }

}
