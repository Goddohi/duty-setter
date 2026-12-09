using DutySetter.App.ViewModels;
namespace DutySetter.App.Views;
public partial class PatternPage : TrackEditorPage
{
    public PatternPage(SettingsViewModel vm) { Vm = vm; Pattern = true; InitializeComponent(); Refresh(); }
}
