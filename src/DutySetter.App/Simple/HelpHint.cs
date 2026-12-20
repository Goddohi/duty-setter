using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using DutySetter.App.Views;

namespace DutySetter.App.Simple;

internal static class HelpHint
{
    private const double Gap=6;
    private static Popup? active;

    public static FrameworkElement Create(string id,string caption,string message)
    {
        var anchor=SimpleUi.Button(id,"?",()=>{});
        anchor.SetResourceReference(FrameworkElement.StyleProperty,"RuleHelpIcon");
        anchor.Width=anchor.Height=anchor.MinHeight=14;
        anchor.Padding=anchor.Margin=new Thickness(0);
        anchor.VerticalAlignment=VerticalAlignment.Center;
        anchor.Cursor=Cursors.Help;
        AutomationProperties.SetName(anchor,caption+" 도움말");
        AutomationProperties.SetHelpText(anchor,message);

        var text=SimpleUi.Copy(message,13);
        text.SetResourceReference(TextBlock.ForegroundProperty,"HelpText");
        var card=new Border{Child=text,MaxWidth=320,IsHitTestVisible=false};
        card.SetResourceReference(FrameworkElement.StyleProperty,"HelpPopupCard");
        var popup=FlowUi.Id(new Popup
        {
            Child=card,PlacementTarget=anchor,Placement=PlacementMode.Custom,
            CustomPopupPlacementCallback=(size,target,_)=>
            [
                new CustomPopupPlacement(new Point(0,target.Height+Gap),PopupPrimaryAxis.Horizontal),
                new CustomPopupPlacement(new Point(0,-size.Height-Gap),PopupPrimaryAxis.Horizontal)
            ],
            AllowsTransparency=true,StaysOpen=true,IsHitTestVisible=false,Focusable=false
        },id+"_Popup");
        TonalMotion.SetPopupDuration(popup,140);
        var host=new Grid{VerticalAlignment=VerticalAlignment.Center};
        host.Children.Add(anchor);host.Children.Add(popup);

        void Open()
        {
            if(active is not null&&active!=popup)active.IsOpen=false;
            active=popup;popup.IsOpen=true;
        }
        void Close()
        {
            if(active==popup)active=null;
            popup.IsOpen=false;
        }
        anchor.MouseEnter+=(_,_)=>Open();
        anchor.MouseLeave+=(_,_)=>Close();
        anchor.GotKeyboardFocus+=(_,_)=>Open();
        anchor.LostKeyboardFocus+=(_,_)=>Close();
        anchor.IsVisibleChanged+=(_,_)=>{if(!anchor.IsVisible)Close();};
        anchor.Unloaded+=(_,_)=>Close();
        anchor.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape&&popup.IsOpen){Close();e.Handled=true;}};
        return host;
    }
}
