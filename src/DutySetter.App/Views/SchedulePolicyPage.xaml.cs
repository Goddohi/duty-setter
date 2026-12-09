using DutySetter.Domain.Defaults;
using DutySetter.Domain.Model;
using DutySetter.App.ViewModels;
namespace DutySetter.App.Views;
public partial class SchedulePolicyPage : SettingsPage
{
    public SchedulePolicyPage(SettingsViewModel vm) { Vm=vm; InitializeComponent(); Refresh(); }
    protected override void Render()
    {
        Begin("기본 배정 방식", "순서대로는 설정한 차례를 이어갑니다. 공정성 자동 배치는 켜 둔 공평 기준을 사용합니다. 설정 변경은 과거 확정본을 바꾸지 않습니다.");
        var s=Vm.Current; var mode=Choice("ScheduleMode",[("Sequential","정한 순번대로"),("Fairness","공정성 자동 배치")],s.Mode.ToString());
        var carry=Choice("CarryMode",[("Continue","지난달에 이어서"),("Equalize","이어가기 + 횟수 차이 보정")],s.Carry.ToString());
        var adjust=Check("AdjustmentEnabled","자동으로 담당자 조정",s.AdjustmentEnabled); var credit=Check("CorrectLeaveDaysNextMonth","휴가로 빠진 횟수를 다음 달에 보정",s.CorrectLeaveDaysNextMonth);
        var multi=Check("AllowMultipleShiftsPerDay","하루 여러 근무 허용",s.AllowMultipleShiftsPerDay); var max=Text("MaxShiftsPerDay",s.MaxShiftsPerDay.ToString());
        var staffing=Choice("StaffingMode",[("Exact","필요 인원 정확히"),("Minimum","필요 인원 이상")],s.Staffing.ToString());
        var week=Choice("WeekStart",[("Sunday","일요일부터"),("Monday","월요일부터"),("Tuesday","화요일부터"),("Wednesday","수요일부터"),("Thursday","목요일부터"),("Friday","금요일부터"),("Saturday","토요일부터")],s.WeekStart.ToString());
        Row(Field("배정 방법",mode),Field("월 연결",carry),Field("필요 인원 방식",staffing)); Row(adjust,credit); Row(multi,Field("하루 최대 근무 수 (2–10)",max),Field("주 시작",week));
        var f=s.Fairness; var total=Check("FairTotal","전체 횟수",f.Total.Enabled); var weekends=Check("FairWeekend","주말·공휴일",f.WeekendHoliday.Enabled); var types=Check("FairTypes","근무 종류별 횟수",f.PerShiftType.Enabled); var hours=Check("FairHours","근무 시간",f.Hours.Enabled);
        var a=Text("TotalTolerance",f.Total.Tolerance.ToString()); var b=Text("WeekendTolerance",f.WeekendHoliday.Tolerance.ToString()); var c=Text("TypeTolerance",f.PerShiftType.Tolerance.ToString()); var d=Text("HoursToleranceMinutes",f.Hours.ToleranceMinutes.ToString());
        Row(total,Field("허용 횟수 편차",a),weekends,Field("허용 횟수 편차",b)); Row(types,Field("허용 횟수 편차",c),hours,Field("허용 시간 편차 (분)",d));
        mode.SelectionChanged+=(_,_)=> { if(Value(mode)=="Fairness"&&!s.FairnessCriteriaInitialized){total.IsChecked=weekends.IsChecked=types.IsChecked=hours.IsChecked=true; a.Text=b.Text=c.Text="1"; d.Text=((long)((s.ShiftTypes.Count==0?8:s.ShiftTypes.Max(t=>t.Hours))*60)).ToString();} };
        Row(Button("ApplyPolicy","방식에 반영",()=>Apply(()=>{
            var selectedMode=Value(mode)=="Fairness"?ScheduleMode.Fairness:ScheduleMode.Sequential; var next=DefaultSettings.SelectMode(s,selectedMode);
            return Vm.Change(next with {Carry=Value(carry)=="Equalize"?CarryMode.Equalize:CarryMode.Continue,AdjustmentEnabled=adjust.IsChecked==true,CorrectLeaveDaysNextMonth=credit.IsChecked==true,
                AllowMultipleShiftsPerDay=multi.IsChecked==true,MaxShiftsPerDay=Int(max),Staffing=Value(staffing)=="Minimum"?StaffingMode.Minimum:StaffingMode.Exact,WeekStart=Enum.Parse<DayOfWeek>(Value(week)!),
                Fairness=new(new(total.IsChecked==true,Int(a)),new(weekends.IsChecked==true,Int(b)),new(types.IsChecked==true,Int(c)),new(hours.IsChecked==true,long.Parse(d.Text)))});
        })));
    }
}
