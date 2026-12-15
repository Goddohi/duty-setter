using System.Windows;
using System.Windows.Controls;
using DutySetter.Domain.Model;
using DutySetter.Domain.Holidays;
using DutySetter.App.ViewModels;
using DutySetter.App.Views;
namespace DutySetter.App.Simple;

public sealed class SimpleHolidaysPage : SimpleEditor
{
    private Settings draft;
    private int year=DateTime.Today.Year;
    private readonly StackPanel list=new();
    private readonly TextBlock yearText;
    private readonly TextBox name;
    private readonly DateInput date;
    private readonly ComboBox kind;
    private bool adding;
    public SimpleHolidaysPage(SettingsViewModel session):base(session,"휴일 관리","공휴일은 자동으로 들어옵니다. 회사 휴일이나 근무일로 바꿀 날만 추가하세요.")
    {
        draft=session.Current;var years=new WrapPanel{VerticalAlignment=VerticalAlignment.Bottom};years.Children.Add(SimpleUi.Button("PreviousYear","‹",()=>Move(-1)));yearText=SimpleUi.Text("",18,true);yearText.Margin=new(8,10,16,0);years.Children.Add(yearText);years.Children.Add(SimpleUi.Button("NextYear","›",()=>Move(1)));Grid.SetColumn(years,1);Heading.Children.Add(years);
        var add=new WrapPanel();date=SimpleUi.Date("HolidayDate",DateOnly.FromDateTime(DateTime.Today));name=SimpleUi.Input("HolidayName","",180);kind=FlowUi.Choice("HolidayKind",[("Off","휴일로"),("Work","근무일로")]);
        var addTitle=SimpleUi.Text("날짜 추가",16,true);addTitle.Margin=new(0,10,18,0);add.Children.Add(addTitle);add.Children.Add(date);add.Children.Add(name);
        // Keep the same ComboBox selection/automation contract; its presentation is a pair of pills.
        kind.Visibility=Visibility.Collapsed;add.Children.Add(kind);
        var off=SimpleUi.Button("HolidayOff","휴일로",()=>kind.SelectedValue="Off");var workButton=SimpleUi.Button("HolidayWork","근무일로",()=>kind.SelectedValue="Work");
        void SelectKind(){foreach(var b in new[]{off,workButton}){bool selected=b==off?FlowUi.Value(kind)=="Off":FlowUi.Value(kind)=="Work";b.Background=SimpleUi.Brush(selected?"#2447B8":"#FFFFFF");b.Foreground=SimpleUi.Brush(selected?"#FFFFFF":"#4A5160");}}
        kind.SelectionChanged+=(_,_)=>SelectKind();SelectKind();add.Children.Add(SimpleUi.Segments([off,workButton]));
        var addButton=SimpleUi.Button("AddHoliday","추가",()=>{try{AddDate();}catch(ArgumentException ex){Session.Inform(ex.Message);}},true);addButton.Background=SimpleUi.Brush("#1B1F27");add.Children.Add(addButton);Body.Children.Add(SimpleUi.Card(add));
        void Pending(){if(Loading)return;adding=true;Dirty();}name.TextChanged+=(_,_)=>Pending();date.SelectedDateChanged+=(_,_)=>Pending();kind.SelectionChanged+=(_,_)=>Pending();date.TextChanged+=(_,_)=>Pending();
        Body.Children.Add(SimpleUi.Card(list));Render();Loading=false;
    }
    private void Move(int offset){if(year+offset is <2000 or >2099)return;year+=offset;Render();}
    private void AddDate()
    {
        var selected=SimpleUi.ReadDate(date)??throw new ArgumentException("날짜를 선택하세요.");draft=SimpleSettingsMapper.Holiday(draft,selected,name.Text,FlowUi.Value(kind)=="Work");year=selected.Year;adding=false;Dirty();Render();
    }
    private void Render()
    {
        yearText.Text=year+"년";list.Children.Clear();
        var header=new Grid{Background=SimpleUi.Brush("#F8F9FB"),Height=46};foreach(var width in new[]{155d,double.NaN,130,180})header.ColumnDefinitions.Add(new(){Width=double.IsNaN(width)?new(1,GridUnitType.Star):new(width)});
        foreach(var (label,index) in new[]{"날짜","이름","구분","사용"}.Select((v,i)=>(v,i))){var text=SimpleUi.Text(label,13);text.VerticalAlignment=VerticalAlignment.Center;text.Margin=new(0);text.Foreground=SimpleUi.Brush("#5B6270");Grid.SetColumn(text,index);header.Children.Add(text);}list.Children.Add(header);
        if(!HolidayCatalog.Covers(year))list.Children.Add(SimpleUi.Text("이 연도의 자동 공휴일 자료가 없습니다. 필요한 날짜를 직접 추가하세요.",13));else if(HolidayCatalog.IsProvisional(year))list.Children.Add(SimpleUi.Text("이 연도 공휴일은 임시 자료입니다. 확정 공고를 확인하세요.",13));
        foreach(var h in draft.Holidays.Where(h=>h.Date.Year==year).OrderBy(h=>h.Date))
        {
            var row=new Grid{Margin=new(0,10,0,10)};foreach(var width in new[]{155d,double.NaN,130,180})row.ColumnDefinitions.Add(new(){Width=double.IsNaN(width)?new(1,GridUnitType.Star):new(width)});
            var work=draft.DateExceptions.Any(e=>e.Date==h.Date&&e.Kind==DateExceptionKind.Work);var on=FlowUi.Id(new CheckBox{Content=work?"평일처럼 근무":"휴일",IsChecked=!h.UserDeleted,VerticalAlignment=VerticalAlignment.Center},"HolidayEnabled_"+h.Date.ToString("yyyy-MM-dd"));
            on.Click+=(_,_)=>{try{draft=SimpleSettingsMapper.Holiday(draft,h.Date,h.Name,on.IsChecked!=true,weekdayOverride:true);Dirty();Render();}catch(ArgumentException ex){Session.Inform(ex.Message);}};
            var badge=SimpleUi.Badge(work?"근무일로 변경":h.Source==HolidaySource.Statutory?"공휴일":"직접 추가",work?"#FFF0E0":h.Source==HolidaySource.Statutory?"#EEF0F3":"#E3EEFF",work?"#8A4A00":h.Source==HolidaySource.Statutory?"#3A414D":"#1F4AA8",12);
            foreach(var (child,i) in new UIElement[]{SimpleUi.Text(h.Date.ToString("yyyy.MM.dd (ddd)")),SimpleUi.Text(h.Name,14,true),badge,on}.Select((v,i)=>(v,i))){Grid.SetColumn(child,i);row.Children.Add(child);}list.Children.Add(new Border{Child=row,BorderBrush=SimpleUi.Brush("#EEF0F3"),BorderThickness=new(0,0,0,1)});
        }
        foreach(var e in draft.DateExceptions.Where(e=>e.Date.Year==year&&draft.Holidays.All(h=>h.Date!=e.Date)))
        {var row=new WrapPanel();row.Children.Add(SimpleUi.Text($"{e.Date:yyyy.MM.dd} · {(e.Kind==DateExceptionKind.Work?"근무일로 변경":"추가 휴일")}"));row.Children.Add(SimpleUi.Button("RemoveException_"+e.Date.ToString("yyyy-MM-dd"),"삭제",()=>{draft=draft with {DateExceptions=draft.DateExceptions.Where(x=>x.Date!=e.Date).ToArray()};Dirty();Render();}));list.Children.Add(row);}
    }
    protected override bool Apply(){if(adding)AddDate();return Session.Change(Session.Current with {Holidays=draft.Holidays,DateExceptions=draft.DateExceptions});}
}

