using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using DutySetter.App.Views;

namespace DutySetter.App.Simple;

internal static class InputFeedback
{
    private sealed record Feedback(TextBlock Label)
    {
        public Action? Reveal { get; set; }
    }
    private static readonly ConditionalWeakTable<FrameworkElement,Feedback> Errors=new();

    public static void RevealOnError(FrameworkElement input,Action reveal)=>Errors.GetValue(input, _ =>
        throw new InvalidOperationException("Attach input feedback before registering its reveal action.")).Reveal=reveal;

    public static TextBlock Attach(FrameworkElement input,FrameworkElement? focusTarget=null)
    {
        var label=FlowUi.Id(SimpleUi.Copy("",12),AutomationProperties.GetAutomationId(input)+"_Error");
        label.SetResourceReference(TextBlock.ForegroundProperty,"ErrorText");
        label.Visibility=Visibility.Collapsed;
        AutomationProperties.SetLiveSetting(label,AutomationLiveSetting.Assertive);
        Errors.Add(input,new Feedback(label));
        void Clear()
        {
            label.Visibility=Visibility.Collapsed;label.Text="";
            AutomationProperties.SetHelpText(focusTarget??input,"");
        }
        if(input is TextBox text)text.TextChanged+=(_,_)=>Clear();
        if(input is DateInput date)date.TextChanged+=(_,_)=>Clear();
        return label;
    }

    public static ArgumentException Invalid(FrameworkElement input,string message,FrameworkElement? focusTarget=null)
    {
        if(Errors.TryGetValue(input,out var feedback))
        {
            feedback.Reveal?.Invoke();
            feedback.Label.Text=message;feedback.Label.Visibility=Visibility.Visible;
            AutomationProperties.SetHelpText(focusTarget??input,message);
        }
        input.BringIntoView();(focusTarget??input).Focus();
        return new ArgumentException(message);
    }
}
