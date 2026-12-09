using System.Windows.Controls;
using DutySetter.Domain.Model;
using DutySetter.Domain.Defaults;
using DutySetter.App.ViewModels;
namespace DutySetter.App.Views;
public partial class FirstRunPage : SettingsPage
{
    private int step;
    private bool patternBranch;
    public FirstRunPage(SettingsViewModel vm) {Vm=vm;InitializeComponent();Refresh();}
    protected override void Render()
    {
        Begin("우리 근무표, 차근차근 시작해요", "근무자 → 근무 종류 → 근무하는 날 → 순번 → 다음 차례. 아래 항목을 반영한 뒤 다음으로 진행하세요.");
        Note($"{step+1} / 5 단계 · 변경 내용은 위쪽 ‘변경 내용 저장’으로 이 PC에 보관합니다.");
        UserControl page=step switch{0=>new WorkersPage(Vm),1=>new ShiftTypesPage(Vm),2=>new DayClassesPage(Vm),_ when Vm.Current.Mode==ScheduleMode.Fairness=>new SchedulePolicyPage(Vm),_ when patternBranch=>new PatternPage(Vm),_=>new QueueEditor(Vm)};
        Body.Children.Add(page);
        Row(Button("WizardPrevious","이전",()=>{step=Math.Max(0,step-1);Refresh();}),Button("WizardNext",step==4?"설정 저장하고 시작":"다음",()=>{
            if(step==0&&!Vm.Current.Workers.Any(w=>!w.Archived)){Vm.Inform("먼저 근무자를 한 명 이상 등록해 주세요.");return;}
            if(step==1&&!Vm.Current.ShiftTypes.Any(s=>!s.Archived)){Vm.Inform("먼저 근무 종류를 등록해 주세요.");return;}
            if(step==3&&Vm.Current.Mode==ScheduleMode.Sequential&&Vm.Current.Tracks.Count==0){Vm.Inform("순번을 등록하거나 패턴 없이 공정성 자동 배치를 선택하세요.");return;}
            if(step<4){step++;Refresh();}else _=Vm.SaveAsync();
        }),Button("CreateDefaultQueues","평일·토요일 기본 순번 만들기",()=>{
            if(!Vm.Current.Workers.Any(w=>!w.Archived)||!Vm.Current.ShiftTypes.Any(s=>!s.Archived)){Vm.Inform("근무자와 근무 종류부터 등록하세요.");return;}
            if(Vm.Current.Tracks.Count>0){Vm.Inform("이미 순번이 있습니다. 명단·순번에서 수정하세요.");return;}
            var ids=Vm.Current.Workers.Where(w=>!w.Archived).OrderBy(w=>w.DisplayOrder).Select(w=>w.Id).ToArray();
            var types=Vm.Current.ShiftTypes.Where(s=>!s.Archived).ToArray();
            foreach(var pair in new[]{(DayClass.Weekday,"평일 순번",types[0].Id),(DayClass.Saturday,"토요일 순번",types[Math.Min(1,types.Length-1)].Id)})
                Vm.PutTrack(new(Guid.NewGuid().ToString(),pair.Item2,[pair.Item1],TrackForm.Queue,[],[],ids,pair.Id,1,LeaveTurnPolicy.LoseTurn),ids[0]);
            // I-29 queue defaults: only pattern rules remain enabled (inactive on queues); adjustment and leave stay off.
            Vm.Change(Vm.Current with{Rules=DefaultSettings.Create().Rules,AdjustmentEnabled=false});Refresh();
        }));
        Row(Button("WizardPattern","패턴 형식으로 설정",()=>{if(!patternBranch&&!Vm.Current.Tracks.Any(t=>t.Form==TrackForm.Pattern))Vm.Change(Vm.Current with{Rules=Vm.Current.Rules.Where(r=>r.Kind!=RuleKind.MaxConsecutiveWork).Append(new RuleConfig("MAX_CONSECUTIVE_WORK",RuleKind.MaxConsecutiveWork,true,Severity.Recommended,new MaxConsecutiveParams(6))).ToArray()});patternBranch=true;step=3;Refresh();}),Button("WizardFairness","패턴 없이 공정성 자동 배치",()=>{
            if(Vm.SetMode(ScheduleMode.Fairness)){Vm.Inform("공정성 자동 배치를 선택했습니다. 트랙 없이 사용할 수 있으며 공평 기준 4종이 처음 한 번 켜집니다.");step=4;Refresh();}
        }));
        // Keep the next action visible above the long editor, including on smaller work areas.
        var navigation=Body.Children[5];Body.Children.RemoveAt(5);Body.Children.Insert(4,navigation);
        ((System.Windows.Controls.Panel)navigation).Children.OfType<System.Windows.Controls.Button>().First(b=>System.Windows.Automation.AutomationProperties.GetAutomationId(b)=="CreateDefaultQueues").Visibility=step>=3?System.Windows.Visibility.Visible:System.Windows.Visibility.Collapsed;
    }
}
