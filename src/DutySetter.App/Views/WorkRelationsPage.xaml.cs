using DutySetter.Domain.Model;
using DutySetter.App.ViewModels;
namespace DutySetter.App.Views;
public partial class WorkRelationsPage : SettingsPage
{
    public WorkRelationsPage(SettingsViewModel vm) {Vm=vm;InitializeComponent();Refresh();}
    protected override void Render()
    {
        Begin("같이 / 분리 근무", "같은 날짜 전체를 기준으로 판단합니다. 같이 근무는 두 사람 모두 근무하거나 둘 다 쉬는 조건이며, 근무 시각이 겹치는지와는 별개입니다.");
        RuleConfig? selected=null;var first=Choice("RelationFirst",Workers);var second=Choice("RelationSecond",Workers);if(second.Items.Count>1)second.SelectedIndex=1;
        var kind=Choice("RelationKind",[("Together","같은 날 같이 근무"),("Separate","같은 날 분리 근무")]);var enabled=Check("RelationEnabled","관계 사용",true);
        var strength=Choice("RelationSeverity",[("Required","반드시 지키기"),("Recommended","가급적 지키기")],"Required");var from=Date("RelationFrom");var to=Date("RelationTo");
        string Person(string id)=>Vm.Current.Workers.FirstOrDefault(w=>w.Id==id)?.Name??"보관된 사람";
        List("RelationList",Vm.Current.Rules.Where(r=>r.Params is WorkRelationParams),r=>{var p=(WorkRelationParams)r.Params;return $"{Person(p.WorkerA)} / {Person(p.WorkerB)} · {(p.Relation==RelationKind.Together?"같이":"분리")} · {(r.Enabled?"켬":"끔")} · {(r.Severity==Severity.Required?"반드시":"가급적")} · {p.From} ~ {p.To}";},r=>{selected=r;var p=(WorkRelationParams)r.Params;first.SelectedValue=p.WorkerA;second.SelectedValue=p.WorkerB;kind.SelectedValue=p.Relation.ToString();enabled.IsChecked=r.Enabled;strength.SelectedValue=r.Severity.ToString();from.SelectedDate=p.From?.ToDateTime(TimeOnly.MinValue);to.SelectedDate=p.To?.ToDateTime(TimeOnly.MinValue);});
        Row(Field("첫 사람",first),Field("둘째 사람",second),Field("조건",kind));Row(enabled,Field("강도",strength),Field("시작일 (선택)",from),Field("종료일 (선택)",to));
        Row(Button("NewRelation","새 관계",()=>{selected=null;enabled.IsChecked=true;strength.SelectedValue="Required";}),Button("ApplyRelation","관계에 반영",()=>Apply(()=>{
            var rule=new RuleConfig(selected?.RuleId??Guid.NewGuid().ToString(),RuleKind.WorkRelation,enabled.IsChecked==true,Value(strength)=="Required"?Severity.Required:Severity.Recommended,
                new WorkRelationParams(Value(kind)=="Together"?RelationKind.Together:RelationKind.Separate,Value(first)??"",Value(second)??"",Value(from),Value(to)));
            return Vm.Change(Vm.Current with{Rules=Vm.Current.Rules.Where(r=>r.RuleId!=rule.RuleId).Append(rule).ToArray()});
        })),Button("DeleteRelation","선택 관계 삭제",()=>{if(selected is not null)Apply(()=>Vm.Change(Vm.Current with{Rules=Vm.Current.Rules.Where(r=>r.RuleId!=selected.RuleId).ToArray()}));}));
    }
}
