namespace DutySetter.App.ViewModels;

public interface ISettingsEditor
{
    bool HasPendingInputs { get; }
    bool TryApplyInputs();
    void DiscardInputs();
}
