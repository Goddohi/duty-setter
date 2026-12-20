using DutySetter.App.ViewModels;
namespace DutySetter.App.Views;
public partial class QueueEditor : TrackEditorPage
{
    public QueueEditor(SettingsViewModel vm) { Vm = vm; InitializeComponent(); Refresh(); }
}
