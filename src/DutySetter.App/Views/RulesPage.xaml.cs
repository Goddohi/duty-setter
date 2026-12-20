using System.Windows.Controls;
using DutySetter.Domain.Model;
using DutySetter.App.ViewModels;
namespace DutySetter.App.Views;
public partial class RulesPage : SettingsPage
{
    public RulesPage(SettingsViewModel vm) { Vm = vm; InitializeComponent(); Refresh(); }
    protected override void Render()
    {
        Begin("휴가·규칙", "끔은 생성·평가에서 제외합니다. 반드시 지키기와 가급적 지키기를 규칙별로 고를 수 있습니다. 유형별 항목은 여러 개 등록할 수 있습니다.");
        RuleConfig? selected = null; bool ruleChanged=false;
        (string Id, string Name)[] families = [("DailyStaffing","필요 인원"),("Fairness","공평한 배정"),("Unavailable","휴가·근무 불가일"),("MaxConsecutiveWork","연속 근무 상한"),("PatternOrder","패턴 근무 순서"),("PatternRunLength","패턴 구간 길이"),("MinRestHours","최소 휴식 (분)"),("DayBalance","누적 배정 균형"),("ShiftMax","유형별 연속 상한"),("RestAfter","근무 구간 후 휴무"),("Forbidden","다음 달력일 금지 쌍"),("Allowed","유형별 가능자 목록")];
        var family = Choice("RuleFamily", families); var on = Check("RuleEnabled", "규칙 사용", true);
        var strength = Choice("RuleSeverity", [("Required","반드시 지키기"),("Recommended","가급적 지키기")],"Recommended");
        var number = Text("RuleNumber", "6"); var shift = Choice("RuleShift", Shifts); var to = Choice("RuleToShift", Shifts);
        var allowed = Workers.ToDictionary(w => w.Id, w => Check("Allowed_" + w.Id, w.Name, true));
        foreach(var input in new[]{family,strength,shift,to})input.SelectionChanged+=(_,_)=>{if(!LoadingInputs)ruleChanged=true;};
        on.Checked+=(_,_)=>{if(!LoadingInputs)ruleChanged=true;};on.Unchecked+=(_,_)=>{if(!LoadingInputs)ruleChanged=true;};
        number.TextChanged+=(_,_)=>{if(!LoadingInputs)ruleChanged=true;};
        foreach(var input in allowed.Values){input.Checked+=(_,_)=>{if(!LoadingInputs)ruleChanged=true;};input.Unchecked+=(_,_)=>{if(!LoadingInputs)ruleChanged=true;};}
        var demands = Vm.Current.Rules.Select(r=>r.Params).OfType<DailyStaffingParams>().FirstOrDefault()?.Demands.ToList() ?? []; bool demandChanged=false; bool pendingDemand=false; var demandList = new ListBox { MaxHeight = 170, MinHeight = 55, Margin = new(0,8,0,12) };
        void ShowDemands() { demandList.Items.Clear(); foreach (var d in demands) demandList.Items.Add($"{Day(d.Class)} · {Vm.Current.Tracks.FirstOrDefault(t => t.Id == d.TrackId)?.Name ?? "트랙 없음"} · {Vm.Current.ShiftTypes.FirstOrDefault(s => s.Id == d.ShiftTypeId)?.Name} {d.Required}명"); }
        static string Family(RuleConfig r) => r.Params switch { ShiftMaxConsecutiveParams => "ShiftMax",RestAfterShiftParams => "RestAfter",ForbiddenNextParams => "Forbidden",AllowedWorkersParams => "Allowed",_=>r.Kind.ToString() };
        List("RuleList", Vm.Current.Rules.Where(r => r.Kind != RuleKind.WorkRelation), r => $"{families.First(f=>f.Id==Family(r)).Name} · {(r.Enabled ? "켬" : "끔")} · {(r.Severity==Severity.Required?"반드시":"가급적")} · {Describe(r.Params)}", r => {
            selected = r; family.SelectedValue = Family(r); on.IsChecked = r.Enabled; strength.SelectedValue = r.Severity.ToString();
            number.Text = r.Params switch { MaxConsecutiveParams p=>p.Days.ToString(),MinRestParams p=>p.Minutes.ToString(),DayBalanceParams p=>p.Tolerance.ToString(),ShiftMaxConsecutiveParams p=>p.Days.ToString(),RestAfterShiftParams p=>p.RestDays.ToString(),_=>"1" };
            shift.SelectedValue = r.Params switch { ShiftMaxConsecutiveParams p=>p.ShiftTypeId,RestAfterShiftParams p=>p.ShiftTypeId,ForbiddenNextParams p=>p.FromShiftTypeId,AllowedWorkersParams p=>p.ShiftTypeId,_=>Value(shift) };
            if(r.Params is ForbiddenNextParams n) to.SelectedValue=n.ToShiftTypeId;
            foreach(var p in allowed) p.Value.IsChecked = r.Params is not AllowedWorkersParams a || a.WorkerIds.Contains(p.Key);
            if(r.Params is DailyStaffingParams d)demands=d.Demands.ToList();pendingDemand=false;demandChanged=false;ruleChanged=false;ShowDemands();
        });
        Row(Field("규칙", family),on,Field("강도",strength),Field("일수 / 분 / 편차",number));
        Row(Field("대상 근무 유형",shift),Field("금지할 다음 날 유형",to));
        var advanced = new Expander { Header="유형별 가능자 목록 (모두 해제하면 가능한 사람 0명)", Content=new WrapPanel(), Margin=new(0,8,0,16) };
        foreach(var c in allowed.Values) ((WrapPanel)advanced.Content).Children.Add(c); Body.Children.Add(advanced);
        var demandBody = new StackPanel(); demandBody.Children.Add(demandList);
        var day=Choice("DemandDay",Enum.GetValues<DayClass>().Select(d=>(d.ToString(),Day(d)))); var track=Choice("DemandTrack",Tracks.Prepend(("none","트랙 없음"))); var type=Choice("DemandShift",Shifts); var count=Text("DemandCount","1");
        day.SelectionChanged+=(_,_)=>{if(!LoadingInputs)pendingDemand=true;};track.SelectionChanged+=(_,_)=>{if(!LoadingInputs)pendingDemand=true;};type.SelectionChanged+=(_,_)=>{if(!LoadingInputs)pendingDemand=true;};count.TextChanged+=(_,_)=>{if(!LoadingInputs)pendingDemand=true;};
        var demandRow=new WrapPanel(); foreach(var control in new System.Windows.UIElement[]{Field("날짜 종류",day),Field("순번",track),Field("유형",type),Field("필요 인원",count),Button("AddDemand","수요 반영",()=>{
            var trackId=Value(track)=="none"?null:Value(track); var t=Vm.Current.Tracks.FirstOrDefault(t=>t.Id==trackId);
            if(t?.Form==TrackForm.Queue) { Apply(()=>Vm.PutTrack(t with {PeoplePerDay=Int(count)},Vm.Positions.QueueNext.GetValueOrDefault(t.Id))); return; }
            var d=new StaffingDemand(Enum.Parse<DayClass>(Value(day)!),trackId,Value(type)??"",Int(count)); demands.RemoveAll(x=>x.Class==d.Class&&x.TrackId==d.TrackId&&x.ShiftTypeId==d.ShiftTypeId); demands.Add(d); pendingDemand=false;demandChanged=true;ShowDemands();
        }),Button("RemoveDemand","선택 수요 제거",()=>{if(demandList.SelectedIndex>=0){demands.RemoveAt(demandList.SelectedIndex);pendingDemand=false;demandChanged=true;ShowDemands();}})}) demandRow.Children.Add(control);
        demandBody.Children.Add(demandRow); Body.Children.Add(new Expander{Header="필요 인원 편집 · 대기열 수요는 하루 인원과 함께 바뀝니다",Content=demandBody,Margin=new(0,8,0,12)});
        Row(Button("NewRule","새 항목",()=>{selected=null;on.IsChecked=true;strength.SelectedValue="Recommended";ruleChanged=true;}),Button("ApplyRule","규칙에 반영",()=>Apply(()=>{
            var applyRule=!ApplyingInputs||ruleChanged;
            var proposedDemands=demands.ToList();var tracks=Vm.Current.Tracks;bool updateDemands=demandChanged;
            if(pendingDemand)
            {
                var trackId=Value(track)=="none"?null:Value(track);var queue=tracks.FirstOrDefault(t=>t.Id==trackId&&t.Form==TrackForm.Queue);
                if(queue is not null)tracks=tracks.Select(t=>t.Id==queue.Id?t with{PeoplePerDay=Int(count)}:t).ToArray();
                else {var d=new StaffingDemand(Enum.Parse<DayClass>(Value(day)!),trackId,Value(type)??"",Int(count));proposedDemands.RemoveAll(x=>x.Class==d.Class&&x.TrackId==d.TrackId&&x.ShiftTypeId==d.ShiftTypeId);proposedDemands.Add(d);updateDemands=true;}
            }
            var rules=Vm.Current.Rules.ToArray();RuleKind? appliedKind=null;
            if(applyRule)
            {
                var f=Value(family)!;var kind=f switch {"ShiftMax" or "RestAfter" or "Forbidden" or "Allowed"=>RuleKind.ShiftSpecific,_=>Enum.Parse<RuleKind>(f)};
                RuleParams p=f switch {"MaxConsecutiveWork"=>new MaxConsecutiveParams(Int(number)),"MinRestHours"=>new MinRestParams(Int(number)),"DayBalance"=>new DayBalanceParams(Int(number)),"ShiftMax"=>new ShiftMaxConsecutiveParams(Value(shift)??"",Int(number)),"RestAfter"=>new RestAfterShiftParams(Value(shift)??"",Int(number)),"Forbidden"=>new ForbiddenNextParams(Value(shift)??"",Value(to)??""),"Allowed"=>new AllowedWorkersParams(Value(shift)??"",allowed.Where(a=>a.Value.IsChecked==true).Select(a=>a.Key).ToArray()),"DailyStaffing"=>new DailyStaffingParams(proposedDemands.ToArray()),_=>new NoParams()};
                var id=selected?.Kind==kind?selected.RuleId:kind==RuleKind.ShiftSpecific?Guid.NewGuid().ToString():rules.FirstOrDefault(r=>r.Kind==kind)?.RuleId??kind.ToString();
                var rule=new RuleConfig(id,kind,on.IsChecked==true,Value(strength)=="Required"?Severity.Required:Severity.Recommended,p);
                rules=rules.Where(r=>r.RuleId!=id).Append(rule).ToArray();appliedKind=kind;
            }
            if(updateDemands&&appliedKind!=RuleKind.DailyStaffing)
            {
                var staffing=rules.FirstOrDefault(r=>r.Kind==RuleKind.DailyStaffing)??new RuleConfig("DAILY_STAFFING",RuleKind.DailyStaffing,false,Severity.Required,new DailyStaffingParams([]));
                rules=rules.Where(r=>r.RuleId!=staffing.RuleId).Append(staffing with{Params=new DailyStaffingParams(proposedDemands.ToArray())}).ToArray();
            }
            return Vm.Change(Vm.Current with{Rules=rules,Tracks=tracks});
        })),Button("DeleteRule","선택 항목 삭제",()=>{if(selected is not null)Apply(()=>Vm.Change(Vm.Current with{Rules=Vm.Current.Rules.Where(r=>r.RuleId!=selected.RuleId).ToArray()}));}));
    }
    private string Describe(RuleParams p) => p switch {
        ShiftMaxConsecutiveParams x=>$"{ShiftName(x.ShiftTypeId)} {x.Days}일",RestAfterShiftParams x=>$"{ShiftName(x.ShiftTypeId)} 후 {x.RestDays}일",ForbiddenNextParams x=>$"{ShiftName(x.FromShiftTypeId)} → {ShiftName(x.ToShiftTypeId)}",
        AllowedWorkersParams x=>$"{ShiftName(x.ShiftTypeId)} 가능 {x.WorkerIds.Count}명",MaxConsecutiveParams x=>$"{x.Days}일",MinRestParams x=>$"{x.Minutes}분",DayBalanceParams x=>$"편차 {x.Tolerance}",DailyStaffingParams x=>$"수요 {x.Demands.Count}항목",_=>""};
    private string ShiftName(string id)=>Vm.Current.ShiftTypes.FirstOrDefault(s=>s.Id==id)?.Name??"유형 선택";
}
