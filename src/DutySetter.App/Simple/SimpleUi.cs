using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using DutySetter.App.ViewModels;
using DutySetter.App.Views;
namespace DutySetter.App.Simple;

internal static class SimpleUi
{
    private static readonly Dictionary<string,SolidColorBrush> tones=new();
    public static Brush Tone(string key)
    {
        if(!tones.TryGetValue(key,out var brush))
        {
            brush=new SolidColorBrush(ResourceColor(key));
            tones.Add(key,brush);
        }
        return brush;
    }

    // Programmatically composed controls keep their brush instances when the palette changes.
    internal static void RefreshTones()
    {
        foreach(var (key,brush) in tones)brush.Color=ResourceColor(key);
    }

    private static Color ResourceColor(string key)=>((SolidColorBrush)Application.Current.FindResource(key)).Color;
    public static string Glyph(string role)=>(string)Application.Current.FindResource("Glyph"+role);
    public static UiGlyph Icon(string role,double size=16)=>new(){Glyph=Glyph(role),FontSize=size,VerticalAlignment=VerticalAlignment.Center};
    public static Image AppIcon(string id)
    {
        var icon=FlowUi.Id(new Image{Width=24,Height=24,Margin=new(0,0,8,0),VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false},id);
        icon.SetResourceReference(Image.SourceProperty,"AppIcon");
        return icon;
    }
    public static TextBlock Text(string text,int size=14,bool bold=false)=>new(){Text=text,FontSize=size,FontWeight=bold?FontWeights.Bold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,Margin=new(0,0,0,8)};
    public static TextBlock Copy(string text,int size=14,bool bold=false)=>new()
    {
        Text=text,FontSize=size,FontWeight=bold?FontWeights.Bold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,
        LineStackingStrategy=LineStackingStrategy.BlockLineHeight,LineHeight=size switch {26=>36,20 or 19=>28,18=>26,16=>24,15 or 14=>22,13=>20,_=>16}
    };
    public static Border Card(UIElement child){var card=new Border{Child=child};card.SetResourceReference(FrameworkElement.StyleProperty,"RaisedCard");return card;}
    public static Border CardAt(UIElement child,int column){var card=Card(child);Grid.SetColumn(card,column);return card;}
    public static Border TableHeading(FrameworkElement columns)
    {
        columns.SetResourceReference(FrameworkElement.MarginProperty,"ScrollHeaderInset");
        var corners=(CornerRadius)Application.Current.FindResource("CardRadius");
        return new Border{Child=columns,Background=Tone("TableHeader"),CornerRadius=new(corners.TopLeft,corners.TopRight,0,0)};
    }
    public static Button Button(string id,string text,Action action,bool primary=false){var b=FlowUi.Button(id,text,action,primary);b.Padding=new(14,0,14,0);return b;}
    public static Button Decorate(Button button,string role,bool iconOnly=false,string? style=null)
    {
        UiChrome.SetIcon(button,Glyph(role));
        UiChrome.SetIconOnly(button,iconOnly);
        if(style is not null)button.SetResourceReference(FrameworkElement.StyleProperty,style);
        if(iconOnly&&button.Content is string label){button.ToolTip=label;AutomationProperties.SetName(button,label);button.Padding=new(0);}
        return button;
    }

    public static Border Divider()
    {
        var line=new Border();line.SetResourceReference(FrameworkElement.StyleProperty,"ToolbarDivider");return line;
    }

    public static Border SegmentTrack(UIElement child)
    {
        var frame=new Border{Child=child,VerticalAlignment=VerticalAlignment.Center};
        frame.SetResourceReference(FrameworkElement.StyleProperty,"SegmentTrack");return frame;
    }

    public static Border ShiftTag(string label)
    {
        var role=label switch {"저"=>"Evening","야"=>"Night","당"=>"Duty",_=>"Day"};
        var text=new TextBlock{Text=label,FontSize=12,FontWeight=FontWeights.Bold,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        text.SetResourceReference(TextBlock.ForegroundProperty,role+"ShiftText");
        var tag=new Border{CornerRadius=new(5),MinWidth=18,Padding=label.Length>1?new(4,0,4,0):new(0),Height=18,Child=text};
        tag.SetResourceReference(Border.BackgroundProperty,role+"ShiftBackground");
        return tag;
    }

    public static Border Status(string text,string role,string background,string foreground)
    {
        var inline=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        var icon=Icon(role,14);icon.Margin=new(0,0,6,0);icon.Foreground=Tone(foreground);inline.Children.Add(icon);
        var title=Copy(text,12,true);title.Foreground=Tone(foreground);title.VerticalAlignment=VerticalAlignment.Center;inline.Children.Add(title);
        return new Border{Child=inline,Height=24,Padding=new(10,0,10,0),CornerRadius=new(12),Background=Tone(background),VerticalAlignment=VerticalAlignment.Center};
    }
    public static Border Badge(string text,string background,string foreground,int size=13)=>new(){CornerRadius=new(12),Padding=new(10,4,10,4),Background=Tone(background),Child=new TextBlock{Text=text,FontSize=size,Foreground=Tone(foreground),VerticalAlignment=VerticalAlignment.Center},VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left};
    public static Border Segments(IEnumerable<Button> buttons)
    {
        var panel=new System.Windows.Controls.Primitives.UniformGrid{Rows=1};
        foreach(var b in buttons){b.Margin=new(1,0,1,0);b.Padding=new(6,0,6,0);b.MinHeight=28;b.SetResourceReference(FrameworkElement.StyleProperty,"SegmentButton");panel.Children.Add(b);}
        System.Windows.Input.KeyboardNavigation.SetTabNavigation(panel,System.Windows.Input.KeyboardNavigationMode.Once);
        panel.PreviewKeyDown+=(_,e)=>
        {
            int delta=e.Key switch {System.Windows.Input.Key.Left=>-1,System.Windows.Input.Key.Right=>1,_=>0};
            if(delta==0||System.Windows.Input.Keyboard.FocusedElement is not Button current||!panel.Children.Contains(current))return;
            var next=(Button)panel.Children[(panel.Children.IndexOf(current)+delta+panel.Children.Count)%panel.Children.Count];
            next.Focus();next.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));e.Handled=true;
        };
        return SegmentTrack(panel);
    }
    public static TextBox Input(string id,string value,double width=120)=>FlowUi.Id(new TextBox{Text=value,Width=width,MinHeight=36,Margin=new(0,0,8,8),VerticalContentAlignment=VerticalAlignment.Center},id);
    public static DateInput Date(string id,DateOnly? value,string placeholder="날짜 입력")
    {
        var input=FlowUi.Id(new DateInput{Placeholder=placeholder,SelectedDate=value?.ToDateTime(TimeOnly.MinValue),Width=145,MinHeight=36,Margin=new(0,0,8,8)},id);
        input.AttachValidation();return input;
    }
    public static DateOnly? ReadDate(DateInput picker)
    {
        if(string.IsNullOrWhiteSpace(picker.Text))return null;
        if(!DateInput.TryParse(picker.Text,out var date))throw picker.Invalid("날짜를 2026-12-01 또는 20261201 형식으로 올바르게 입력하세요.");
        return date;
    }
    public static StackPanel Label(string label,UIElement input){var s=new StackPanel();s.Children.Add(Text(label,13));s.Children.Add(input);return s;}
}

public abstract class SimpleEditor : UserControl,ISettingsEditor
{
    protected readonly SettingsViewModel Session;
    protected readonly StackPanel Body=new();
    protected readonly Grid Heading=new(){Margin=new(0,0,0,24)};
    protected bool Loading=true;
    public bool HasPendingInputs{get;private set;}
    protected SimpleEditor(SettingsViewModel session,string title,string hint,string? headingId=null)
    {
        Session=session;Content=Body;Heading.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});Heading.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        var labels=new StackPanel{Margin=new(0,0,16,0)};
        var caption=SimpleUi.Copy(title,26,true);
        if(headingId is not null)FlowUi.Id(caption,headingId);
        labels.Children.Add(caption);
        var description=SimpleUi.Copy(hint);description.Foreground=SimpleUi.Tone("TextSecondary");description.Margin=new(0,4,0,0);
        labels.Children.Add(description);Heading.Children.Add(labels);Body.Children.Add(Heading);Session.AttachEditor(this);
    }
    protected void Dirty(){if(Loading)return;HasPendingInputs=true;Session.InputChanged();}
    protected void Watch(TextBox box)=>box.TextChanged+=(_,_)=>Dirty();
    protected void Watch(DateInput box)
    {
        var date=box.SelectedDate;
        box.SelectedDateChanged+=(_,_)=>{if(date==box.SelectedDate)return;date=box.SelectedDate;Dirty();};
        box.TextChanged+=(_,_)=>{
            var text=box.Text;
            // Applying a template formats the existing date. Only a different value (including
            // invalid/incomplete typing or clearing a date) is an unsaved input.
            if(string.IsNullOrWhiteSpace(text)&&date is null)return;
            if(DateTime.TryParse(text,CultureInfo.CurrentCulture,DateTimeStyles.None,out var parsed)&&parsed.Date==date?.Date)return;
            Dirty();
        };

    }
    protected void Watch(CheckBox box){box.Checked+=(_,_)=>Dirty();box.Unchecked+=(_,_)=>Dirty();}
    public void DiscardInputs(){HasPendingInputs=false;}
    protected abstract bool Apply();
    public bool TryApplyInputs()
    {
        if(!HasPendingInputs)return true;
        try{if(!Apply())return false;HasPendingInputs=false;Session.InputChanged();return true;}
        catch(Exception ex) when(ex is ArgumentException or FormatException or OverflowException){Session.Inform(ex.Message);return false;}
    }
}

