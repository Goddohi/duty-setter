using System.Windows;
using System.Windows.Controls;
using DutySetter.Domain.Model;
using DutySetter.App.ViewModels;
using DutySetter.App.Views;
namespace DutySetter.App.Simple;

public sealed class SimpleWorkersPage : SimpleEditor
{
    private sealed record Row(Worker Worker,TextBox Name,DateInput Start,DateInput End,WrapPanel Relations,Grid View);
    private readonly List<Row> rows=[];
    private readonly StackPanel table=new();
    private readonly StackPanel editor=new(){Visibility=Visibility.Collapsed};
    private readonly Border editorCard;
    private readonly List<RuleConfig> relations;
    private readonly List<Worker> archived;
    private Row? owner;
    private ComboBox? kind,partner;
    private DateInput? from,to;
    private bool relationPending;
    public SimpleWorkersPage(SettingsViewModel session):base(session,"명단","근무할 사람과 근무 기간, 함께 한 자리를 채울 사람을 한 줄에서 정합니다.")
    {
        relations=SimpleSettingsMapper.ForSimpleMode(session.Current).Rules.Where(r=>r.Kind==RuleKind.WorkRelation).ToList();archived=session.Current.Workers.Where(w=>w.Archived).ToList();
        var add=SimpleUi.Button("AddWorker","+ 사람 추가",()=>{Add(new(Guid.NewGuid().ToString(),"",rows.Count,false,[],null,null));Dirty();},true);add.HorizontalAlignment=HorizontalAlignment.Right;add.VerticalAlignment=VerticalAlignment.Bottom;add.Margin=new(0);Grid.SetColumn(add,1);Heading.Children.Add(add);
        var headings=new Grid();foreach(var width in new[]{150d,155,155,double.NaN,60})headings.ColumnDefinitions.Add(new(){Width=double.IsNaN(width)?new(1,GridUnitType.Star):new(width)});
        headings.Background=SimpleUi.Brush("#F8F9FB");headings.Height=48;
        foreach(var (label,i) in new[]{"이름","입사일","퇴사일","근무 방식","삭제"}.Select((v,i)=>(v,i))){var t=SimpleUi.Text(label,13);t.Foreground=SimpleUi.Brush("#5B6270");t.Margin=new(12,0,0,0);t.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(t,i);headings.Children.Add(t);} table.Children.Add(headings);
        foreach(var w in session.Current.Workers.Where(w=>!w.Archived).OrderBy(w=>w.DisplayOrder))Add(w);
        var scroll=new ScrollViewer{HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=table};table.MinWidth=760;var tableCard=SimpleUi.Card(scroll);tableCard.Padding=new(0);tableCard.ClipToBounds=true;Body.Children.Add(tableCard);
        editorCard=SimpleUi.Card(editor);editorCard.Visibility=Visibility.Collapsed;Body.Children.Add(editorCard);Body.Children.Add(SimpleUi.Text("명단 순서가 근무 순서입니다. 입사일과 퇴사일 당일까지 근무할 수 있습니다. 기간을 비우면 계속 적용됩니다.",13));
        Loading=false;
    }
    private void Add(Worker worker)
    {
        var name=SimpleUi.Input("WorkerName_"+worker.Id,worker.Name,140);var start=SimpleUi.Date("EmploymentStart_"+worker.Id,worker.EmploymentStart);var end=SimpleUi.Date("EmploymentEnd_"+worker.Id,worker.EmploymentEnd);
        var badges=new WrapPanel{VerticalAlignment=VerticalAlignment.Center};var view=new Grid{Margin=new(12,10,8,0)};
        foreach(var width in new[]{150d,155,155,double.NaN,60})view.ColumnDefinitions.Add(new(){Width=double.IsNaN(width)?new(1,GridUnitType.Star):new(width)});
        var row=new Row(worker,name,start,end,badges,view);rows.Add(row);
        var delete=SimpleUi.Button("DeleteWorker_"+worker.Id,"삭제",()=>{rows.Remove(row);table.Children.Remove(view);if(Session.Current.Workers.Any(w=>w.Id==worker.Id))archived.Add(worker with {Archived=true});relations.RemoveAll(r=>r.Params is WorkRelationParams p&&(p.WorkerA==worker.Id||p.WorkerB==worker.Id));if(owner==row){editor.Visibility=Visibility.Collapsed;relationPending=false;}Dirty();RefreshBadges();});
        delete.Content=new System.Windows.Shapes.Path{Data=System.Windows.Media.Geometry.Parse("M4,7 L20,7 M9,7 L9,4 L15,4 L15,7 M6,7 L7,20 L17,20 L18,7 M10,10 L10,17 M14,10 L14,17"),Stroke=SimpleUi.Brush("#8A919E"),StrokeThickness=1.5,Width=18,Height=18,Stretch=System.Windows.Media.Stretch.Uniform};delete.ToolTip="삭제";delete.Width=36;delete.MinHeight=36;delete.Height=36;delete.Padding=new(8);delete.BorderThickness=new(0);delete.VerticalAlignment=VerticalAlignment.Center;delete.Margin=new(0,0,8,8);
        System.Windows.Automation.AutomationProperties.SetName(delete,"삭제");name.FontWeight=FontWeights.Bold;name.BorderBrush=SimpleUi.Brush("#00FFFFFF");name.Background=SimpleUi.Brush("#00FFFFFF");
        var divider=new Border{Height=1,Background=SimpleUi.Brush("#EEF0F3"),VerticalAlignment=VerticalAlignment.Bottom};Grid.SetColumnSpan(divider,5);view.Children.Add(divider);
        foreach(var (control,i) in new UIElement[]{name,start,end,badges,delete}.Select((v,i)=>(v,i))){Grid.SetColumn(control,i);view.Children.Add(control);}table.Children.Add(view);Watch(name);Watch(start);Watch(end);RefreshBadges();
    }
    private void RefreshBadges()
    {
        foreach(var row in rows)
        {
            row.Relations.Children.Clear();
            foreach(var rule in relations.Where(r=>r.Params is WorkRelationParams {Relation:RelationKind.Together} p&&(p.WorkerA==row.Worker.Id||p.WorkerB==row.Worker.Id)).ToArray())
            {
                var p=(WorkRelationParams)rule.Params;var other=rows.FirstOrDefault(w=>w.Worker.Id==(p.WorkerA==row.Worker.Id?p.WorkerB:p.WorkerA));
                var b=SimpleUi.Button("RemoveRelation_"+row.Worker.Id+"_"+rule.RuleId,$"{(p.SharedSlot?"같이(한 자리)":"같은 날")} · {other?.Name.Text} ({p.From?.ToString("yy.MM.dd")??"계속"} ~ {p.To?.ToString("yy.MM.dd")??"계속"}) ×",()=>{relations.Remove(rule);Dirty();RefreshBadges();});
                b.ToolTip=p.SharedSlot?"두 사람이 한 자리를 함께 채우고 횟수는 각자 1회입니다.":"이전 같은 날 근무 조건입니다. 근무 방식을 다시 저장하면 둘이 한 자리를 채우는 방식으로 바뀝니다.";b.SetResourceReference(StyleProperty,"PillButton");b.BorderThickness=new(0);b.Background=SimpleUi.Brush(p.Relation==RelationKind.Together?"#E3EEFF":"#FFF0E0");b.Foreground=SimpleUi.Brush(p.Relation==RelationKind.Together?"#1F4AA8":"#8A4A00");b.FontSize=12;b.MinHeight=34;b.Padding=new(10,5,10,5);row.Relations.Children.Add(b);
            }
            if(row.Relations.Children.Count==0)row.Relations.Children.Add(SimpleUi.Badge("단독 근무","#EEF0F3","#4A5160",12));
            var add=SimpleUi.Button("AddRelation_"+row.Worker.Id,"근무 방식",()=>OpenRelation(row));add.SetResourceReference(StyleProperty,"PillButton");add.MinHeight=34;add.Padding=new(10,5,10,5);add.FontSize=13;row.Relations.Children.Add(add);
        }
    }
    private void OpenRelation(Row row)
    {
        if(relationPending&&!Session.ConfirmInputDiscard("작성 중인 근무 방식 입력을 버릴까요?"))return;
        owner=row;relationPending=false;editor.Children.Clear();editor.Visibility=Visibility.Visible;editorCard.Visibility=Visibility.Visible;editor.Children.Add(SimpleUi.Text("근무 방식 · "+row.Name.Text,17,true));
        var existing=relations.Select(r=>r.Params).OfType<WorkRelationParams>().FirstOrDefault(p=>p.Relation==RelationKind.Together&&(p.WorkerA==row.Worker.Id||p.WorkerB==row.Worker.Id));
        kind=FlowUi.Choice("RelationKind",[("Solo","단독 근무(혼자, 기본값)"),("Together","같이 근무(둘이 한 자리)")],existing is null?"Solo":"Together");partner=FlowUi.Choice("RelationPartner",rows.Where(r=>r!=row).Select(r=>(r.Worker.Id,r.Name.Text)),existing is null?null:existing.WorkerA==row.Worker.Id?existing.WorkerB:existing.WorkerA);
        from=SimpleUi.Date("RelationFrom",existing?.From);to=SimpleUi.Date("RelationTo",existing?.To);
        editor.Children.Add(SimpleUi.Label("근무 방식",kind));var fields=new WrapPanel{Visibility=existing is null?Visibility.Collapsed:Visibility.Visible};fields.Children.Add(SimpleUi.Label("상대",partner));fields.Children.Add(SimpleUi.Label("시작",from));fields.Children.Add(SimpleUi.Label("끝",to));editor.Children.Add(fields);
        void Changed(){relationPending=true;Dirty();}kind.SelectionChanged+=(_,_)=>{fields.Visibility=FlowUi.Value(kind)=="Together"?Visibility.Visible:Visibility.Collapsed;Changed();};partner.SelectionChanged+=(_,_)=>Changed();from.SelectedDateChanged+=(_,_)=>Changed();to.SelectedDateChanged+=(_,_)=>Changed();Watch(from);Watch(to);
        foreach(var picker in new[]{from,to})picker.TextChanged+=(_,_)=>Changed();
        editor.Children.Add(SimpleUi.Button("SaveRelation","근무 방식 저장",()=>{try{CommitRelation();Dirty();}catch(ArgumentException ex){Session.Inform(ex.Message);}},true));
        editor.Children.Add(SimpleUi.Text("기간을 비워 두면 계속 적용됩니다. 등록된 표시를 누르면 관계를 삭제합니다.",13));
    }
    private void CommitRelation()
    {
        if(owner is null)throw new ArgumentException("근무자를 선택하세요.");
        if(FlowUi.Value(kind!)=="Solo"){relations.RemoveAll(r=>r.Params is WorkRelationParams {Relation:RelationKind.Together} p&&(p.WorkerA==owner.Worker.Id||p.WorkerB==owner.Worker.Id));relationPending=false;editor.Visibility=editorCard.Visibility=Visibility.Collapsed;RefreshBadges();return;}
        if(partner is null||FlowUi.Value(partner) is not { } id)throw new ArgumentException("함께 한 자리를 채울 상대를 선택하세요.");
        var first=SimpleUi.ReadDate(from!);var last=SimpleUi.ReadDate(to!);if(first>last)throw new ArgumentException("시작일은 종료일보다 늦을 수 없습니다.");
        var p=new WorkRelationParams(RelationKind.Together,owner.Worker.Id,id,first,last){SharedSlot=true};
        if(relations.Any(r=>r.Params is WorkRelationParams q&&q==p))throw new ArgumentException("이미 등록한 관계입니다.");
        relations.RemoveAll(r=>r.Params is WorkRelationParams {Relation:RelationKind.Together} old&&(old.WorkerA==owner.Worker.Id||old.WorkerB==owner.Worker.Id));
        relations.Add(new(Guid.NewGuid().ToString(),RuleKind.WorkRelation,true,Severity.Required,p));relationPending=false;editor.Visibility=Visibility.Collapsed;editorCard.Visibility=Visibility.Collapsed;RefreshBadges();
    }
    protected override bool Apply()
    {
        if(relationPending)CommitRelation();
        var workers=rows.Select((r,i)=>r.Worker with {Name=r.Name.Text.Trim(),DisplayOrder=i,EmploymentStart=SimpleUi.ReadDate(r.Start),EmploymentEnd=SimpleUi.ReadDate(r.End)}).Concat(archived).ToArray();
        var mapped=SimpleSettingsMapper.Workers(Session.Current,Session.Positions,workers);
        return Session.Change(mapped.Settings with {Rules=mapped.Settings.Rules.Where(r=>r.Kind!=RuleKind.WorkRelation).Concat(relations).ToArray()},mapped.Positions);
    }
}



