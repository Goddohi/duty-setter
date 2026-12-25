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
    private readonly DockPanel list=new();
    private readonly StackPanel items=new();
    private readonly TextBlock yearText;
    private readonly TextBox name;
    private readonly DateInput date;
    private readonly Border addCard;
    private Grid? tableHeader;
    private bool compactHeight;
    private bool workday;
    private bool adding;
    public SimpleHolidaysPage(SettingsViewModel session):base(session,"휴일 관리","공휴일은 자동으로 들어옵니다. 회사 휴일이나 근무일로 바꿀 날만 추가하세요.")
    {
        draft=session.Current;
        var years=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        Button YearButton(string id,string text,string icon,int step){var button=SimpleUi.Decorate(SimpleUi.Button(id,text,()=>Move(step)),icon,true,"IconButton");button.Margin=new(0);return button;}
        years.Children.Add(YearButton("PreviousYear","이전 연도","ChevronLeft",-1));
        yearText=SimpleUi.Copy("",19,true);yearText.MinWidth=84;yearText.VerticalAlignment=VerticalAlignment.Center;yearText.TextAlignment=TextAlignment.Center;years.Children.Add(yearText);
        years.Children.Add(YearButton("NextYear","다음 연도","ChevronRight",1));Grid.SetColumn(years,1);Heading.Children.Add(years);

                var add=new Grid();
        foreach(var width in new[]{GridLength.Auto,new GridLength(162),new GridLength(1,GridUnitType.Star),GridLength.Auto,GridLength.Auto})
            add.ColumnDefinitions.Add(new(){Width=width});
        add.RowDefinitions.Add(new(){Height=GridLength.Auto});
        add.RowDefinitions.Add(new(){Height=GridLength.Auto});
        void Field(FrameworkElement element,int column){Grid.SetColumn(element,column);element.VerticalAlignment=VerticalAlignment.Center;add.Children.Add(element);}
        date=SimpleUi.Date("HolidayDate",DateOnly.FromDateTime(DateTime.Today));date.Width=double.NaN;date.Margin=new(0,0,16,0);
        name=SimpleUi.Input("HolidayName","");name.Width=double.NaN;name.Margin=new(0,0,16,0);
        var addLabel=SimpleUi.Copy("날짜 추가",16,true);addLabel.Margin=new(0,0,12,0);Field(addLabel,0);Field(date,1);Field(name,2);
        var off=SimpleUi.Button("HolidayOff","휴일로",()=>{});var workButton=SimpleUi.Button("HolidayWork","근무일로",()=>{});
        void Pending(){if(Loading)return;adding=true;Dirty();}
        void SelectKind(bool work)
        {
            if(workday!=work){workday=work;Pending();}
            UiChrome.SetSelected(off,!work);off.IsTabStop=!work;
            UiChrome.SetSelected(workButton,work);workButton.IsTabStop=work;
        }
        off.Click+=(_,_)=>SelectKind(false);workButton.Click+=(_,_)=>SelectKind(true);
        SelectKind(false);
        var segments=FlowUi.Id(SimpleUi.Segments([off,workButton]),"HolidayKind");segments.Margin=new(0,0,16,0);Field(segments,3);
        var addButton=SimpleUi.Decorate(SimpleUi.Button("AddHoliday","추가",()=>{try{AddDate();}catch(ArgumentException ex){Session.Inform(ex.Message);}}),"Add");addButton.Margin=new(0);Field(addButton,4);
        addCard=SimpleUi.Card(add);addCard.Padding=new(16);
        void ArrangeInputs(double width)
        {
            bool narrow=width<660;
            Grid.SetRow(segments,narrow?1:0);Grid.SetColumn(segments,narrow?0:3);Grid.SetColumnSpan(segments,narrow?2:1);
            Grid.SetRow(addButton,narrow?1:0);Grid.SetColumn(addButton,narrow?2:4);
            addButton.HorizontalAlignment=narrow?HorizontalAlignment.Right:HorizontalAlignment.Stretch;
            segments.HorizontalAlignment=narrow?HorizontalAlignment.Left:HorizontalAlignment.Stretch;
            segments.Margin=narrow?new(0,8,8,0):new(0,0,12,0);
            addButton.Margin=narrow?new(0,8,0,0):new(0);
            name.Margin=narrow?new(0):new(0,0,12,0);
        }
        add.SizeChanged+=(_,e)=>ArrangeInputs(e.NewSize.Width);ArrangeInputs(0);
        name.TextChanged+=(_,_)=>Pending();date.SelectedDateChanged+=(_,_)=>Pending();date.TextChanged+=(_,_)=>Pending();
        var table=SimpleUi.Card(list);table.Padding=new(0);table.Margin=new(0);table.ClipToBounds=true;
        var root=new DockPanel();
        Body.Children.Remove(Heading);DockPanel.SetDock(Heading,Dock.Top);root.Children.Add(Heading);
        var bulk=new WrapPanel{Margin=new(0,0,0,4),HorizontalAlignment=HorizontalAlignment.Right};
        var bulkHint=FlowUi.Id(SimpleUi.Copy("직접 추가한 날짜는 그대로 유지됩니다.",12),"StatutoryBulkHint");
        bulkHint.Foreground=SimpleUi.Tone("TextSecondary");bulkHint.VerticalAlignment=VerticalAlignment.Center;bulkHint.Margin=new(0,0,6,0);
        bulk.Children.Add(bulkHint);
        foreach(var (id,caption,enabled) in new[]{("StatutoryAllWork","올해 공휴일 모두 근무일로",false),("StatutoryAllHoliday","모두 휴일로",true)})
        {
            var button=SimpleUi.Button(id,caption,()=>Bulk(enabled));button.MinHeight=32;button.Margin=new(6,0,0,0);bulk.Children.Add(button);
        }
        DockPanel.SetDock(bulk,Dock.Top);root.Children.Add(bulk);
        DockPanel.SetDock(addCard,Dock.Top);root.Children.Add(addCard);
        root.Children.Add(table);Content=root;
        SizeChanged+=(_,e)=>SetCompactHeight(e.NewSize.Height is >0 and <350);
        Render();Loading=false;
    }
    private void Bulk(bool enabled)
    {
        draft=SimpleSettingsMapper.SetStatutoryHolidays(draft,year,enabled);
        Dirty();Render();
        Session.Inform(draft.IgnoreStatutoryHolidays?"공휴일 제외 설정을 끄면 이 연도의 선택이 적용됩니다.":
            enabled?$"{year}년 공휴일을 모두 휴일로 바꿨습니다.":$"{year}년 공휴일을 모두 근무일 기준으로 바꿨습니다.");
    }
    internal void SetCompactHeight(bool compact)
    {
        if(compactHeight==compact)return;
        compactHeight=compact;
        Heading.Margin=new(0,0,0,compact?8:24);
        addCard.Margin=new(0,0,0,compact?6:16);
        addCard.Padding=compact?new(12,6,12,6):new(16);
        if(tableHeader is not null)tableHeader.Height=compact?32:44;
    }
    private static string CommonName(string value)=>value switch {"기독탄신일"=>"성탄절","1월 1일" or "1월1일"=>"신정","석가탄신일"=>"부처님오신날",_=>value.Replace("기독탄신일 대체공휴일","성탄절 대체공휴일",StringComparison.Ordinal)};
    private void Move(int offset){if(year+offset is <2000 or >2099)return;year+=offset;Render();}
    private void AddDate()
    {
        var selected=SimpleUi.ReadDate(date)??throw date.Invalid("날짜를 선택하세요.");draft=SimpleSettingsMapper.Holiday(draft,selected,name.Text,workday);year=selected.Year;adding=false;Dirty();Render();
    }
    private void Render()
    {
        yearText.Text=year+"년";list.Children.Clear();items.Children.Clear();
        Grid Row(){var row=new Grid();foreach(var width in new[]{142d,double.NaN,110,90,44})row.ColumnDefinitions.Add(new(){Width=double.IsNaN(width)?new(1,GridUnitType.Star):new(width)});return row;}
        var header=Row();tableHeader=header;header.Height=compactHeight?32:44;
        foreach(var (label,index) in new[]{"날짜","이름","구분","사용"}.Select((v,i)=>(v,i))){var text=SimpleUi.Copy(label,13,true);text.VerticalAlignment=VerticalAlignment.Center;text.Margin=new(20,0,0,0);text.Foreground=SimpleUi.Tone("TextSecondary");Grid.SetColumn(text,index);header.Children.Add(text);}
        var heading=SimpleUi.TableHeading(header);DockPanel.SetDock(heading,Dock.Top);list.Children.Add(heading);
        if(!HolidayCatalog.Covers(year))items.Children.Add(SimpleUi.Text("이 연도의 자동 공휴일 자료가 없습니다. 필요한 날짜를 직접 추가하세요.",13));
        else if(HolidayCatalog.IsProvisional(year))items.Children.Add(SimpleUi.Text("이 연도 공휴일은 임시 자료입니다. 확정 공고를 확인하세요.",13));
        var scroll=FlowUi.Id(new ScrollViewer{Content=items,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,HorizontalContentAlignment=HorizontalAlignment.Stretch},"HolidayScroll");
        list.Children.Add(scroll);
        foreach(var h in draft.Holidays.Where(h=>h.Date.Year==year).OrderBy(h=>h.Date))
        {
            var row=Row();row.MinHeight=52;
            var on=FlowUi.Id(new CheckBox{Content="휴일",IsChecked=!h.UserDeleted,VerticalAlignment=VerticalAlignment.Center},"HolidayEnabled_"+h.Date.ToString("yyyy-MM-dd"));
            on.Click+=(_,_)=>{try{draft=SimpleSettingsMapper.Holiday(draft,h.Date,h.Name,on.IsChecked!=true,weekdayOverride:true);Dirty();Render();}catch(ArgumentException ex){Session.Inform(ex.Message);}};
            var badge=FlowUi.Id(SimpleUi.Badge(h.Source==HolidaySource.Statutory?"공휴일":"직접 추가",h.Source==HolidaySource.Statutory?"DraftBackground":"SelectionBackground",h.Source==HolidaySource.Statutory?"DraftText":"NavigationSelectedText",12),"HolidayKind_"+h.Date.ToString("yyyy-MM-dd"));
            var nameLabel=FlowUi.Id(SimpleUi.Copy(CommonName(h.Name),14,true),"HolidayLabel_"+h.Date.ToString("yyyy-MM-dd"));
            foreach(var (child,i) in new FrameworkElement[]{SimpleUi.Copy(h.Date.ToString("yyyy.MM.dd (ddd)")),nameLabel,badge,on}.Select((v,i)=>(v,i)))
            {Grid.SetColumn(child,i);child.Margin=new(20,0,0,0);child.VerticalAlignment=VerticalAlignment.Center;if(h.UserDeleted&&child is TextBlock text)text.Foreground=SimpleUi.Tone("DisabledText");row.Children.Add(child);}
            if(h.Source==HolidaySource.User)
            {
                var remove=SimpleUi.Button("DeleteHoliday_"+h.Date.ToString("yyyy-MM-dd"),CommonName(h.Name)+" 삭제",()=>
                {draft=draft with {Holidays=draft.Holidays.Where(x=>x.Date!=h.Date).ToArray(),DateExceptions=draft.DateExceptions.Where(x=>x.Date!=h.Date).ToArray()};Dirty();Render();});
                SimpleUi.Decorate(remove,"Delete",true,"DeleteButton");remove.Width=36;remove.Margin=new(0);remove.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(remove,4);row.Children.Add(remove);
            }
            var surface=new Border{Child=row,CornerRadius=new(10),Margin=new(4,1,4,1),BorderBrush=SimpleUi.Tone("BorderDefault"),Background=System.Windows.Media.Brushes.Transparent};
            surface.SetResourceReference(Border.BorderThicknessProperty,"ChromeBorderThickness");
            surface.MouseEnter+=(_,_)=>surface.SetResourceReference(Border.BackgroundProperty,"RowHover");
            surface.MouseLeave+=(_,_)=>surface.Background=System.Windows.Media.Brushes.Transparent;
            items.Children.Add(surface);
        }
        foreach(var e in draft.DateExceptions.Where(e=>e.Date.Year==year&&draft.Holidays.All(h=>h.Date!=e.Date)))
        {var row=new WrapPanel{Margin=new(20,4,0,0)};row.Children.Add(SimpleUi.Text($"{e.Date:yyyy.MM.dd} · {(e.Kind==DateExceptionKind.Work?"근무일로 변경":"추가 휴일")}"));row.Children.Add(SimpleUi.Button("RemoveException_"+e.Date.ToString("yyyy-MM-dd"),"삭제",()=>{draft=draft with {DateExceptions=draft.DateExceptions.Where(x=>x.Date!=e.Date).ToArray()};Dirty();Render();}));items.Children.Add(row);}
    }
    protected override bool Apply(){if(adding)AddDate();return Session.Change(Session.Current with {Holidays=draft.Holidays,DateExceptions=draft.DateExceptions});}
}

