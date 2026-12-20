using System.Windows.Controls;
using DutySetter.Domain.Holidays;
using DutySetter.Domain.Model;
using DutySetter.App.ViewModels;
namespace DutySetter.App.Views;
public partial class HolidaysPage : SettingsPage
{
    public HolidaysPage(SettingsViewModel vm) { Vm=vm; InitializeComponent(); Refresh(); }
    protected override void Render()
    {
        Begin("공휴일", "법정 공휴일과 회사에서 쉬는 날을 한 목록에서 관리합니다. 같은 날짜는 한 번만 계산하며 별칭과 사용자 삭제 표시를 보존합니다.");
        HolidayEntry? selected=null; var date=Date("HolidayDate",DateOnly.FromDateTime(DateTime.Today)); var name=Text("HolidayName");
        var coverage=Id(new TextBlock{TextWrapping=System.Windows.TextWrapping.Wrap,Margin=new(0,0,0,12)},"HolidayCoverage"); Body.Children.Add(coverage);
        void Coverage() {int year=date.SelectedDate?.Year??DateTime.Today.Year;coverage.Text=!HolidayCatalog.Covers(year)?$"{year}년 · 휴일 정보 미포함. 날짜와 이름을 직접 추가할 수 있습니다.":HolidayCatalog.IsProvisional(year)?"2028년 내장 휴일은 잠정 정보입니다. 필요한 날짜를 확인하고 직접 수정할 수 있습니다.":$"{year}년 내장 공휴일 정보 포함";}
        date.SelectedDateChanged+=(_,_)=>Coverage(); Coverage();
        List("HolidayList",Vm.Current.Holidays,h=>$"{h.Date} · {h.Name} · {(h.UserDeleted?"사용자 삭제":h.Source==HolidaySource.User?"회사 휴일":"기본 공휴일")} {(h.Aliases.Count>0?"/ "+string.Join('/',h.Aliases):"")}",h=>{selected=h; date.SelectedDate=h.Date.ToDateTime(TimeOnly.MinValue); name.Text=h.Name;});
        Row(Field("날짜",date),Field("이름",name));
        Row(Button("ApplyHoliday","휴일에 반영",()=>Apply(()=>{
            if(Value(date) is not { } day||string.IsNullOrWhiteSpace(name.Text)) {Vm.Inform("휴일 날짜와 이름을 입력해 주세요.");return false;}
            var old=Vm.Current.Holidays.FirstOrDefault(h=>h.Date==day);
            var h=new HolidayEntry(day,name.Text.Trim(),old?.Source??HolidaySource.User,(old?.Aliases??[]).Concat(old is null?[]:[old.Name]).Where(n=>n!=name.Text.Trim()).Distinct().ToArray(),true,false);
            return Vm.Change(Vm.Current with {Holidays=HolidayCatalog.Merge(Vm.Current.Holidays,[h])});
        })),Button("DeleteHoliday","선택 휴일 삭제",()=>{if(selected is not null)Apply(()=>Vm.Change(Vm.Current with {Holidays=Vm.Current.Holidays.Select(h=>h.Date==selected.Date?h with{UserDeleted=true}:h).ToArray()}));}),
            Button("RestoreHoliday","선택 삭제 표시 복원",()=>{if(selected is not null)Apply(()=>Vm.Change(Vm.Current with{Holidays=Vm.Current.Holidays.Select(h=>h.Date==selected.Date?h with{UserDeleted=false,UserModified=true}:h).ToArray()}));}));
    }
}
