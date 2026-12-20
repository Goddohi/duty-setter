using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using DutySetter.App.Views;
using DutySetter.Domain.Model;
namespace DutySetter.App.Simple;

public static class InitialPositionsDialog
{
    public static Task<StartPositions?> OpenAsync(Window owner,Settings settings,StartPositions opening,string month,
        IReadOnlySet<string>? changed=null,StartPositions? savedOpening=null)=>
        EditAsync(owner,settings,opening,month,changed,savedOpening,continuation:false);

    public static Task<StartPositions?> ContinueAsync(Window owner,Settings settings,StartPositions opening,string month,
        StartPositions? savedOpening=null)=>EditAsync(owner,settings,opening,month,null,savedOpening,continuation:true);

    private static async Task<StartPositions?> EditAsync(Window owner,Settings settings,StartPositions opening,string month,
        IReadOnlySet<string>? changed,StartPositions? savedOpening,bool continuation)
    {
        var basis=new MonthlyQueueBasis(settings,month);
        var body=new StackPanel();
        var description=FlowUi.Id(SimpleUi.Copy(continuation
            ?"이 달에 이어갈 차례를 확인하세요. 변경한 차례는 이번 만들기에만 적용됩니다."
            :"교대·묶음별로 처음 근무할 사람을 선택하세요.",13),continuation?"RecoveryDescription":"InitialDescription");
        description.Foreground=SimpleUi.Tone("TextSecondary");description.Margin=new(0,0,0,20);body.Children.Add(description);
        var choices=new Dictionary<string,(ComboBox Control,string? Default)>();
        string prefix=continuation?"Recovery":"Initial";
        foreach(var track in settings.Tracks.Where(t=>t.Form==TrackForm.Queue))
        {
            var queue=basis.Resolve(track,opening);
            var group=new StackPanel{Margin=new(0,0,0,12)};
            var row=new DockPanel();
            group.Children.Add(row);
            string label=basis.Caption(track);
            var caption=SimpleUi.Copy(label,13,true);
            caption.Width=140;caption.VerticalAlignment=VerticalAlignment.Center;caption.Margin=new(0,0,12,0);
            DockPanel.SetDock(caption,Dock.Left);row.Children.Add(caption);
            void AddDeferredNote()
            {
                if(!continuation||basis.DeferredMessage(queue,opening) is not { } deferred)return;
                var note=FlowUi.Id(SimpleUi.Copy(deferred,12),"RecoveryDebt_"+track.Id);
                note.Foreground=SimpleUi.Tone("TextSecondary");note.Margin=new(0,4,0,0);group.Children.Add(note);
            }
            if(queue.Candidates.Count==0)
            {
                row.Children.Add(FlowUi.Id(SimpleUi.Copy("이 달에 근무할 사람이 없습니다.",13),prefix+"NoCandidate_"+track.Id));
                AddDeferredNote();
                body.Children.Add(group);
                continue;
            }

            var choice=FlowUi.Choice(prefix+"Next_"+track.Id,queue.Candidates.Select(person=>(person.Id,basis.CandidateLabel(queue,person))),queue.Next);
            choice.Margin=new(0);choice.IsEnabled=changed is null||changed.Contains(track.Id);choices[track.Id]=(choice,queue.Next);
            AutomationProperties.SetName(choice,label+(continuation?" 다음 차례":" 시작 차례"));
            var direct=FlowUi.Id(SimpleUi.Copy("직접 지정",12,true),"RecoveryDirect_"+track.Id);
            var reset=SimpleUi.Button("ResetRecoveryNext_"+track.Id,"되돌리기",()=>choice.SelectedValue=queue.Next);
            reset.SetResourceReference(FrameworkElement.StyleProperty,"GhostButton");
            reset.Margin=new(4,0,0,0);reset.Padding=new(8,0,8,0);
            if(continuation)
            {
                var action=new StackPanel{Orientation=Orientation.Horizontal};
                direct.Foreground=SimpleUi.Tone("Accent");direct.VerticalAlignment=VerticalAlignment.Center;
                direct.Margin=new(6,0,0,0);action.Children.Add(direct);action.Children.Add(reset);
                DockPanel.SetDock(action,Dock.Right);row.Children.Add(action);
            }
            row.Children.Add(choice);

            TextBlock? skip=null;
            var savedQueue=savedOpening is null||ReferenceEquals(savedOpening,opening)?queue:basis.Resolve(track,savedOpening);
            var skipNote=basis.SkipNote(queue,savedQueue);
            if(skipNote.Text is { } reason)
            {
                skip=FlowUi.Id(SimpleUi.Copy(reason,12),prefix+"Skip_"+track.Id);
                skip.Foreground=SimpleUi.Tone("TextSecondary");skip.Margin=new(0,4,0,0);group.Children.Add(skip);
            }
            AddDeferredNote();
            var firstAssignment=FlowUi.Id(SimpleUi.Copy("",12),prefix+"FirstAssignment_"+track.Id);
            firstAssignment.Foreground=SimpleUi.Tone("TextSecondary");
            firstAssignment.Margin=new(0,4,0,0);group.Children.Add(firstAssignment);
            void Update()
            {
                var worker=FlowUi.Value(choice);
                bool overridden=worker!=queue.Next;
                direct.Visibility=reset.Visibility=overridden?Visibility.Visible:Visibility.Collapsed;
                if(skip is not null)skip.Visibility=overridden&&!skipNote.FromSavedOrder?Visibility.Collapsed:Visibility.Visible;
                firstAssignment.Text="";
                if(worker is not null&&queue.FirstEligible.TryGetValue(worker,out var eligibleOn)&&eligibleOn!=queue.FirstAssignment)
                {
                    var positions=opening.QueueNext.ToDictionary(pair=>pair.Key,pair=>pair.Value);
                    positions[track.Id]=worker;
                    var actual=basis.Resolve(track,opening with {QueueNext=positions}).Next;
                    if(actual is not null)firstAssignment.Text=$"{basis.Label(worker)}의 첫 배정 가능일은 {eligibleOn:M월 d일}입니다. 첫 배정은 {basis.Label(actual)}부터 시작합니다.";
                }
                firstAssignment.Visibility=firstAssignment.Text.Length>0?Visibility.Visible:Visibility.Collapsed;
            }
            choice.SelectionChanged+=(_,_)=>Update();
            Update();
            body.Children.Add(group);
        }
        StartPositions? selected=null;
        var title=continuation?"계속 진행할까요?":changed is null?"첫 근무표 시작 기준":"근무 조건이 바뀌었습니다. 교대별 시작 사람을 정해 주세요";
        var saved=await AppModal.EditorAsync(owner,title,body,continuation?"SaveRecoveryPositions":"SaveInitialPositions",
            continuation?"이 순서로 만들기":"기준 저장하고 만들기",()=>
            {
                var next=opening.QueueNext.ToDictionary(pair=>pair.Key,pair=>pair.Value);
                foreach(var (id,choice) in choices)
                {
                    var worker=FlowUi.Value(choice.Control)??throw new ArgumentException("각 교대의 시작 차례를 골라 주세요.");
                    if(worker!=choice.Default||!next.ContainsKey(id))next[id]=worker;
                }
                selected=opening with {QueueNext=next};
                return true;
            },saveIcon:"Check");
        return saved?selected:null;
    }
}
