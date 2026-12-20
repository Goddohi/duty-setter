using System.Windows.Controls;
using DutySetter.Domain.Model;
using DutySetter.App.ViewModels;
namespace DutySetter.App.Views;
public partial class DateExceptionsPage : SettingsPage
{
    public DateExceptionsPage(SettingsViewModel vm) { Vm=vm; InitializeComponent(); Refresh(); }
    protected override void Render()
    {
        Begin("특정 날짜 예외", "날짜 종류보다 우선합니다. 삭제하면 원래 날짜 종류와 수요를 상속합니다. 휴무 예외에는 담당자나 수요를 저장하지 않습니다.");
        DateException? selected=null; var date=Date("ExceptionDate",DateOnly.FromDateTime(DateTime.Today)); var kind=Choice("ExceptionKind",[("Off","근무하지 않는 날"),("Work","근무하는 날")],"Off");
        var chosen=Tracks.ToDictionary(t=>t.Id,t=>Check("ExceptionTrack_"+t.Id,t.Name,false)); var demands=new List<DayDemand>();bool pendingDemand=false; var demandList=new ListBox{MinHeight=60,MaxHeight=140};
        var inputs=new StackPanel(); var checks=new WrapPanel(); foreach(var c in chosen.Values)checks.Children.Add(c); inputs.Children.Add(checks); inputs.Children.Add(demandList);
        void ShowDemands(){demandList.Items.Clear();foreach(var d in demands)demandList.Items.Add($"{Vm.Current.Tracks.FirstOrDefault(t=>t.Id==d.TrackId)?.Name??"트랙 없음"} / {Vm.Current.ShiftTypes.FirstOrDefault(s=>s.Id==d.ShiftTypeId)?.Name} · {d.Required}명");}
        var track=Choice("ExceptionDemandTrack",Tracks.Prepend(("none","트랙 없음"))); var shift=Choice("ExceptionShift",Shifts);var number=Text("ExceptionPeople","1");
        track.SelectionChanged+=(_,_)=>{var t=Vm.Current.Tracks.FirstOrDefault(t=>t.Id==Value(track));if(t?.Form==TrackForm.Queue)shift.SelectedValue=t.QueueShiftTypeId;};
        track.SelectionChanged+=(_,_)=>{if(!LoadingInputs)pendingDemand=true;};shift.SelectionChanged+=(_,_)=>{if(!LoadingInputs)pendingDemand=true;};number.TextChanged+=(_,_)=>{if(!LoadingInputs)pendingDemand=true;};
        var row=new WrapPanel(); foreach(var control in new System.Windows.UIElement[]{Field("수요 순번",track),Field("근무 유형",shift),Field("필요 인원 (0–30)",number),Button("AddExceptionDemand","수요 반영",()=>{
            var d=new DayDemand(Value(track)=="none"?null:Value(track),Value(shift)??"",Int(number)); demands.RemoveAll(x=>x.TrackId==d.TrackId&&x.ShiftTypeId==d.ShiftTypeId);demands.Add(d);pendingDemand=false;ShowDemands();
        }),Button("RemoveExceptionDemand","수요 제거",()=>{if(demandList.SelectedIndex>=0){demands.RemoveAt(demandList.SelectedIndex);pendingDemand=false;ShowDemands();}})})row.Children.Add(control);inputs.Children.Add(row);
        kind.SelectionChanged+=(_,_)=>inputs.IsEnabled=Value(kind)=="Work";inputs.IsEnabled=false;
        List("ExceptionList",Vm.Current.DateExceptions,e=>$"{e.Date} · {(e.Kind==DateExceptionKind.Off?"근무 없음":"근무 예외")} · 수요 {e.Demand.Count}항목",e=>{selected=e;date.SelectedDate=e.Date.ToDateTime(TimeOnly.MinValue);kind.SelectedValue=e.Kind.ToString();foreach(var p in chosen)p.Value.IsChecked=e.TrackIds.Contains(p.Key);demands=e.Demand.ToList();pendingDemand=false;ShowDemands();});
        Row(Field("날짜",date),Field("예외",kind));Body.Children.Add(inputs);
        Row(Button("ApplyException","예외에 반영",()=>Apply(()=>{
            if(Value(date) is not { } day){Vm.Inform("날짜를 입력해 주세요.");return false;}bool work=Value(kind)=="Work";
            var proposedDemands=demands.ToList();if(work&&pendingDemand){var d=new DayDemand(Value(track)=="none"?null:Value(track),Value(shift)??"",Int(number));proposedDemands.RemoveAll(x=>x.TrackId==d.TrackId&&x.ShiftTypeId==d.ShiftTypeId);proposedDemands.Add(d);}
            var e=new DateException(day,work?DateExceptionKind.Work:DateExceptionKind.Off,work?chosen.Where(p=>p.Value.IsChecked==true).Select(p=>p.Key).ToArray():[],work?proposedDemands.ToArray():[]);
            return Vm.Change(Vm.Current with{DateExceptions=Vm.Current.DateExceptions.Where(x=>x.Date!=day).Append(e).ToArray()});
        })),Button("DeleteException","선택 예외 삭제 · 상속 복귀",()=>{if(selected is not null)Apply(()=>Vm.Change(Vm.Current with{DateExceptions=Vm.Current.DateExceptions.Where(e=>e.Date!=selected.Date).ToArray()}));}));
    }
}
