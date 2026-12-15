using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DutySetter.App.ViewModels;
using DutySetter.App.Views;
namespace DutySetter.App.Simple;

internal static class SimpleUi
{
    public static Brush Brush(string color)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
    public static TextBlock Text(string text,int size=14,bool bold=false)=>new(){Text=text,FontSize=size,FontWeight=bold?FontWeights.Bold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,Margin=new(0,0,0,8)};
    public static Border Card(UIElement child){var card=new Border{Child=child};card.SetResourceReference(FrameworkElement.StyleProperty,"Card");return card;}
    public static Border CardAt(UIElement child,int column){var card=Card(child);Grid.SetColumn(card,column);return card;}
    public static Button Button(string id,string text,Action action,bool primary=false){var b=FlowUi.Button(id,text,action,primary);b.MinHeight=44;b.Padding=new(16,8,16,8);return b;}
    public static Border Badge(string text,string background,string foreground,int size=13)=>new(){CornerRadius=new(12),Padding=new(10,4,10,4),Background=Brush(background),Child=new TextBlock{Text=text,FontSize=size,Foreground=Brush(foreground),VerticalAlignment=VerticalAlignment.Center},VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left};
    public static Border Segments(IEnumerable<Button> buttons)
    {
        var panel=new System.Windows.Controls.Primitives.UniformGrid{Rows=1};foreach(var b in buttons){b.Margin=new(0);b.Padding=new(8,6,8,6);b.MinHeight=42;b.BorderThickness=new(0);panel.Children.Add(b);}
        return new Border{Child=panel,CornerRadius=new(8),BorderThickness=new(1),BorderBrush=Brush("#D5D9E0"),Margin=new(0,0,8,8)};
    }
    public static TextBox Input(string id,string value,double width=120)=>FlowUi.Id(new TextBox{Text=value,Width=width,MinHeight=40,Margin=new(0,0,8,8),VerticalContentAlignment=VerticalAlignment.Center},id);
    public static DateInput Date(string id,DateOnly? value)=>FlowUi.Id(new DateInput{SelectedDate=value?.ToDateTime(TimeOnly.MinValue),Width=145,MinHeight=40,Margin=new(0,0,8,8)},id);
    public static DateOnly? ReadDate(DateInput picker)
    {
        if(string.IsNullOrWhiteSpace(picker.Text))return null;
        if(!DateInput.TryParse(picker.Text,out var date))throw new ArgumentException("날짜를 올바르게 입력하세요.");
        return date;
    }
    public static StackPanel Label(string label,UIElement input){var s=new StackPanel();s.Children.Add(Text(label,13));s.Children.Add(input);return s;}
}

public abstract class SimpleEditor : UserControl,ISettingsEditor
{
    protected readonly SettingsViewModel Session;
    protected readonly StackPanel Body=new();
    protected readonly Grid Heading=new(){Margin=new(0,0,0,20)};
    protected bool Loading=true;
    public bool HasPendingInputs{get;private set;}
    protected SimpleEditor(SettingsViewModel session,string title,string hint)
    {
        Session=session;Content=Body;Heading.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});Heading.ColumnDefinitions.Add(new(){Width=GridLength.Auto});var labels=new StackPanel{Margin=new(0,0,16,4)};labels.Children.Add(SimpleUi.Text(title,28,true));var description=SimpleUi.Text(hint,15);description.Foreground=SimpleUi.Brush("#5B6270");description.Margin=new(0);labels.Children.Add(description);Heading.Children.Add(labels);Body.Children.Add(Heading);Session.AttachEditor(this);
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

