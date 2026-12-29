using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using DutySetter.Domain.Calendar;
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
    public SimpleHolidaysPage(SettingsViewModel session):base(session,"휴일 관리","목록에 없는 선거일과 임시공휴일은 직접 추가하세요.")
    {
        draft=session.Current;
        var years=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        Button YearButton(string id,string text,string icon,int step){var button=SimpleUi.Decorate(SimpleUi.Button(id,text,()=>Move(step)),icon,true,"IconButton");button.Margin=new(0);return button;}
        years.Children.Add(YearButton("PreviousYear","이전 연도","ChevronLeft",-1));
        yearText=SimpleUi.Copy("",19,true);yearText.MinWidth=84;yearText.VerticalAlignment=VerticalAlignment.Center;yearText.TextAlignment=TextAlignment.Center;years.Children.Add(yearText);
        years.Children.Add(YearButton("NextYear","다음 연도","ChevronRight",1));
        var fill=SimpleUi.Button("FillHolidays","자동으로 채우기",async()=>await FillYearAsync());
        fill.ToolTip="선택한 해에 빠진 공휴일을 채웁니다. 지운 공휴일은 다시 넣을지 묻습니다. 확정된 달과 직접 편집한 날짜는 그대로 둡니다.";
        fill.Margin=new(12,0,0,0);
        years.Children.Add(fill);
        Grid.SetColumn(years,1);Heading.Children.Add(years);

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
    private HashSet<int> ConfirmedMonths() => Enumerable.Range(1,12).Where(month=>
    {
        var key=new DateOnly(year,month,1).ToString("yyyy-MM",System.Globalization.CultureInfo.InvariantCulture);
        return System.IO.File.Exists(System.IO.Path.Combine(Session.Root,"confirmed",key+".json"));
    }).ToHashSet();

    private async Task FillYearAsync()
    {
        if(!KoreanHolidayCalculator.Supports(year))
        {
            Session.Inform($"{year}년은 음력 날짜를 계산할 수 없어 공휴일을 직접 추가해야 합니다.");
            return;
        }
        if(adding)
        {
            Session.Inform("입력 중인 날짜를 먼저 추가해 주세요.");
            return;
        }
        var confirmed=ConfirmedMonths();
        var filled=KoreanHolidayCalculator.FillYear(draft,year,confirmed);
        var restored=KoreanHolidayCalculator.RestoreRemovedForYear(filled,year,confirmed);
        int removed=restored.Holidays.Count-filled.Holidays.Count;
        if(removed>0)
        {
            var before=draft;
            var selectedYear=year;
            var choice=await AppModal.OpenAsync(Window.GetWindow(this),$"지운 공휴일 {removed}건도 다시 넣을까요?",
                $"{year}년에 빠진 공휴일을 채웁니다. 확정된 달과 직접 추가한 날짜는 그대로 둡니다.",
                confirmText:"다시 넣기",alternativeText:"빼고 채우기");
            if(choice==ModalChoice.Cancel)return;
            if(selectedYear!=year||!ReferenceEquals(before,draft)||!confirmed.SetEquals(ConfirmedMonths()))
            {
                Session.Inform("목록이나 확정된 달이 바뀌었습니다. 다시 채워 주세요.");
                return;
            }
            if(choice==ModalChoice.Confirm){filled=restored;removed=0;}
        }
        int count=filled.Holidays.Count-draft.Holidays.Count;
        if(count>0){draft=filled;Dirty();Render();}
        var skipped=confirmed.Count>0?$" 확정된 {confirmed.Count}개월은 건너뛰었습니다.":"";
        if(removed>0)skipped+=$" 지운 공휴일 {removed}건은 제외했습니다.";
        var result=count>0?" 변경 내용을 저장해 주세요.":skipped.Length==0?" 공휴일이 이미 모두 들어 있습니다.":"";
        Session.Inform($"{year}년 공휴일 {count}건을 추가했습니다."+skipped+result);
    }

    private void Rename(HolidayEntry holiday)
    {
        var original=holiday.DisplayName();
        var input=SimpleUi.Input("EditHolidayName",original,double.NaN);
        AutomationProperties.SetName(input,"공휴일 이름");
        _=AppModal.EditorAsync(Window.GetWindow(this),$"{holiday.Date:M월 d일} 공휴일 이름 변경",input,
            "SaveHolidayName","변경",()=>
            {
                var value=input.Text.Trim();
                if(value.Length==0)throw new ArgumentException("공휴일 이름을 입력하세요.");
                if(value==original)return true;
                draft=draft with {Holidays=draft.Holidays.Select(h=>h.Date==holiday.Date
                    ? h with {Name=value,UserModified=true,NameModified=true} : h).ToArray()};
                Dirty();Render();
                return true;
            });
    }

    private void Remove(HolidayEntry holiday,HolidayEntry? original)
    {
        var day=holiday.Date;
        var automatic=holiday.Source==HolidaySource.Statutory;
        draft=draft with
        {
            Holidays=original is null?draft.Holidays.Where(h=>h.Date!=day).ToArray():
                draft.Holidays.Select(h=>h.Date==day?original:h).ToArray(),
            RemovedHolidayDates=automatic?(draft.RemovedHolidayDates??[]).Append(day).Distinct().Order().ToArray():draft.RemovedHolidayDates,
            DateExceptions=draft.DateExceptions.Where(e=>e.Date!=day ||
                (automatic && !DayResolver.IsStatutoryCheckboxException(draft,e))).ToArray()
        };
        Dirty();Render();
        if(original is not null)
            Session.Inform($"{day:M월 d일} 직접 입력을 지우고 공휴일 ‘{original.DisplayName()}’로 되돌렸습니다. 변경 내용을 저장해 주세요.");
    }

    private void Bulk(bool enabled)
    {
        // Reserve pending manual dates before filling the selected year. Invalid input leaves the list untouched.
        var before=draft;
        if(adding)
        {
            try{ApplyDateInput();}
            catch(ArgumentException ex){Session.Inform(ex.Message);return;}
        }
        var confirmed=ConfirmedMonths();
        var updated=SimpleSettingsMapper.SetStatutoryHolidays(draft,year,enabled,confirmed);
        if(ReferenceEquals(updated,before)){Session.Inform("바꿀 공휴일이 없습니다.");return;}
        draft=updated;
        Dirty();Render();
        var skipped=confirmed.Count>0?$" 확정된 {confirmed.Count}개월은 제외했습니다.":"";
        Session.Inform((draft.IgnoreStatutoryHolidays?"공휴일 제외 설정을 끄면 이 연도의 선택이 적용됩니다.":
            enabled?$"{year}년 공휴일을 모두 휴일로 바꿨습니다.":$"{year}년 공휴일을 모두 근무일 기준으로 바꿨습니다.")+skipped);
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
    private void Move(int offset){if(year+offset is <2000 or >2099)return;year+=offset;Render();}
    private DateOnly ApplyDateInput()
    {
        var selected=SimpleUi.ReadDate(date)??throw date.Invalid("날짜를 선택하세요.");
        draft=SimpleSettingsMapper.AddUserHoliday(draft,selected,name.Text,workday);
        adding=false;
        return selected;
    }
    private void AddDate()
    {
        year=ApplyDateInput().Year;
        Dirty();Render();
    }
    private void Render()
    {
        yearText.Text=year+"년";list.Children.Clear();items.Children.Clear();
        Grid Row(){var row=new Grid();foreach(var width in new[]{138d,double.NaN,105,80,40,44})row.ColumnDefinitions.Add(new(){Width=double.IsNaN(width)?new(1,GridUnitType.Star):new(width)});return row;}
        var header=Row();tableHeader=header;header.Height=compactHeight?32:44;
        foreach(var (label,index) in new[]{"날짜","이름","구분","사용"}.Select((v,i)=>(v,i))){var text=SimpleUi.Copy(label,13,true);text.VerticalAlignment=VerticalAlignment.Center;text.Margin=new(20,0,0,0);text.Foreground=SimpleUi.Tone("TextSecondary");Grid.SetColumn(text,index);header.Children.Add(text);}
        var heading=SimpleUi.TableHeading(header);DockPanel.SetDock(heading,Dock.Top);list.Children.Add(heading);
        if(!KoreanHolidayCalculator.Supports(year))
            items.Children.Add(FlowUi.Id(SimpleUi.Text($"{year}년은 음력 날짜를 계산할 수 없습니다. 공휴일을 직접 추가하세요.",13),"LunarRangeNotice"));
        var scroll=FlowUi.Id(new ScrollViewer{Content=items,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,HorizontalContentAlignment=HorizontalAlignment.Stretch},"HolidayScroll");
        list.Children.Add(scroll);
        // A previously deleted holiday stays deleted even if a manual entry temporarily used its date.
        var defaults=KoreanHolidayCalculator.DefaultsForYear(year)
            .Where(h=>draft.RemovedHolidayDates?.Contains(h.Date)!=true).ToDictionary(h=>h.Date);
        foreach(var h in draft.Holidays.Where(h=>h.Date.Year==year).OrderBy(h=>h.Date))
        {
            var row=Row();row.MinHeight=52;
            var on=FlowUi.Id(new CheckBox{Content="휴일",IsChecked=!h.UserDeleted,VerticalAlignment=VerticalAlignment.Center},"HolidayEnabled_"+h.Date.ToString("yyyy-MM-dd"));
            on.Click+=(_,_)=>{try{draft=SimpleSettingsMapper.Holiday(draft,h.Date,h.Name,on.IsChecked!=true,weekdayOverride:true);Dirty();Render();}catch(ArgumentException ex){Session.Inform(ex.Message);}};
            var kind=h.Source==HolidaySource.User?"직접 추가":"공휴일";
            var badge=FlowUi.Id(SimpleUi.Badge(kind,h.Source==HolidaySource.Statutory?"DraftBackground":"SelectionBackground",h.Source==HolidaySource.Statutory?"DraftText":"NavigationSelectedText",12),"HolidayKind_"+h.Date.ToString("yyyy-MM-dd"));
            var label=h.DisplayName();
            var nameLabel=FlowUi.Id(SimpleUi.Copy(label,14,true),"HolidayLabel_"+h.Date.ToString("yyyy-MM-dd"));
            foreach(var (child,i) in new FrameworkElement[]{SimpleUi.Copy(h.Date.ToString("yyyy.MM.dd (ddd)")),nameLabel,badge,on}.Select((v,i)=>(v,i)))
            {Grid.SetColumn(child,i);child.Margin=new(20,0,0,0);child.VerticalAlignment=VerticalAlignment.Center;if(h.UserDeleted&&child is TextBlock text)text.Foreground=SimpleUi.Tone("DisabledText");row.Children.Add(child);}
            var suffix=h.Date.ToString("yyyy-MM-dd");
            if(h.Source==HolidaySource.Statutory)
            {
                var edit=SimpleUi.Button("RenameHoliday_"+suffix,label+" 이름 변경",()=>Rename(h));
                SimpleUi.Decorate(edit,"Edit",true,"IconButton");
                edit.Width=36;edit.Margin=new(0);edit.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(edit,4);row.Children.Add(edit);
            }
            var removeId=h.Source==HolidaySource.Statutory?"RemoveAutoHoliday_":"DeleteHoliday_";
            var original=h.Source==HolidaySource.User?defaults.GetValueOrDefault(h.Date):null;
            var caption=original is null?label+" 삭제":$"{label} 직접 입력 삭제 후 공휴일 ‘{original.DisplayName()}’로 되돌리기";
            var remove=SimpleUi.Button(removeId+suffix,caption,()=>Remove(h,original));
            SimpleUi.Decorate(remove,"Delete",true,"DeleteButton");remove.Width=36;remove.Margin=new(0);remove.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(remove,5);row.Children.Add(remove);
            var surface=new Border{Child=row,CornerRadius=new(10),Margin=new(4,1,4,1),BorderBrush=SimpleUi.Tone("BorderDefault"),Background=System.Windows.Media.Brushes.Transparent};
            surface.SetResourceReference(Border.BorderThicknessProperty,"ChromeBorderThickness");
            surface.MouseEnter+=(_,_)=>surface.SetResourceReference(Border.BackgroundProperty,"RowHover");
            surface.MouseLeave+=(_,_)=>surface.Background=System.Windows.Media.Brushes.Transparent;
            items.Children.Add(surface);
        }
        foreach(var e in draft.DateExceptions.Where(e=>e.Date.Year==year&&draft.Holidays.All(h=>h.Date!=e.Date)))
        {var row=new WrapPanel{Margin=new(20,4,0,0)};row.Children.Add(SimpleUi.Text($"{e.Date:yyyy.MM.dd} · {(e.Kind==DateExceptionKind.Work?"근무일로 변경":"추가 휴일")}"));row.Children.Add(SimpleUi.Button("RemoveException_"+e.Date.ToString("yyyy-MM-dd"),"삭제",()=>{draft=draft with {DateExceptions=draft.DateExceptions.Where(x=>x.Date!=e.Date).ToArray()};Dirty();Render();}));items.Children.Add(row);}
    }
    protected override bool Apply(){if(adding)AddDate();return Session.Change(Session.Current with {Holidays=draft.Holidays,DateExceptions=draft.DateExceptions,RemovedHolidayDates=draft.RemovedHolidayDates});}
}

