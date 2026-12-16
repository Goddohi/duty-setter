using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using DutySetter.Domain.Model;
using DutySetter.App.ViewModels;
using DutySetter.App.Views;
namespace DutySetter.App.Simple;

public sealed class SimpleWorkersPage : SimpleEditor
{
    private sealed record Row(Worker Worker,TextBox Name,DateInput Start,DateInput End,WrapPanel Relations,Grid View);
    private readonly List<Row> rows=[];
    private readonly StackPanel table=new();
    private StackPanel editor=new();
    private ScrollViewer? rowScroll;
    private WorkerDropBehavior? dropBehavior;
    private Row? selectedRow;
    private readonly Dictionary<string,(StackPanel Actions,TextBlock Number)> rowActions=new();
    private readonly List<RuleConfig> relations;
    private readonly List<Worker> archived;
    private Row? owner;
    private ComboBox? partner;
    private RadioButton? together;
    private DateInput? from,to;
    public SimpleWorkersPage(SettingsViewModel session):base(session,"명단","근무할 사람과 근무 기간, 함께 한 자리를 채울 사람을 한 줄에서 정합니다.")
    {
        relations=SimpleSettingsMapper.ForSimpleMode(session.Current).Rules.Where(r=>r.Kind==RuleKind.WorkRelation).ToList();archived=session.Current.Workers.Where(w=>w.Archived).ToList();
        var add=SimpleUi.Button("AddWorker","+ 사람 추가",()=>{Add(new(Guid.NewGuid().ToString(),"",rows.Count,false,[],null,null));Dirty();},true);add.HorizontalAlignment=HorizontalAlignment.Right;add.VerticalAlignment=VerticalAlignment.Bottom;add.Margin=new(0);Grid.SetColumn(add,1);Heading.Children.Add(add);
        var headings=new Grid();foreach(var width in new[]{88d,128,150,150,double.NaN,40})headings.ColumnDefinitions.Add(new(){Width=double.IsNaN(width)?new(1,GridUnitType.Star):new(width)});
        headings.Margin=new(0,0,SystemParameters.VerticalScrollBarWidth,0);headings.Background=SimpleUi.Brush("#F8F9FB");headings.Height=48;
        foreach(var (label,i) in new[]{"순서","이름","입사일","퇴사일","근무 방식","삭제"}.Select((v,i)=>(v,i))){var t=SimpleUi.Text(label,13);t.Foreground=SimpleUi.Brush("#5B6270");t.Margin=new(12,0,0,0);t.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(t,i);headings.Children.Add(t);} System.Windows.Automation.AutomationProperties.SetAutomationId(headings,"WorkersHeader");
        foreach(var w in session.Current.Workers.Where(w=>!w.Archived).OrderBy(w=>w.DisplayOrder))Add(w);
        rowScroll=FlowUi.Id(new ScrollViewer{HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Visible,HorizontalContentAlignment=HorizontalAlignment.Stretch,Content=table},"WorkersScroll");table.MinWidth=0;dropBehavior=new WorkerDropBehavior(rowScroll,()=>rows.Select(r=>(r.Worker.Id,(FrameworkElement)r.View)).ToArray(),ShowDropIndicator,MoveWorker);
        var tableLayout=new Grid();tableLayout.RowDefinitions.Add(new(){Height=GridLength.Auto});tableLayout.RowDefinitions.Add(new(){Height=new(1,GridUnitType.Star)});tableLayout.Children.Add(headings);Grid.SetRow(rowScroll,1);tableLayout.Children.Add(rowScroll);
        var tableCard=SimpleUi.Card(tableLayout);tableCard.Padding=new(0);tableCard.Margin=new(0);tableCard.ClipToBounds=true;
        var root=new DockPanel();Body.Children.Remove(Heading);DockPanel.SetDock(Heading,Dock.Top);root.Children.Add(Heading);
        var hint=SimpleUi.Text("⋮⋮를 끌어 순서를 바꾸거나 ↑ / ↓ 버튼을 누르세요. 명단 순서가 근무 순서이며 현재 다음 차례 사람은 유지됩니다.",13);hint.Margin=new(0,12,0,0);DockPanel.SetDock(hint,Dock.Bottom);root.Children.Add(hint);root.Children.Add(tableCard);Content=root;
        Loading=false;
    }
    private void Add(Worker worker)
    {
        var name=SimpleUi.Input("WorkerName_"+worker.Id,worker.Name,140);var start=SimpleUi.Date("EmploymentStart_"+worker.Id,worker.EmploymentStart);var end=SimpleUi.Date("EmploymentEnd_"+worker.Id,worker.EmploymentEnd);
        name.Width=double.NaN;name.Margin=new(8,0,8,8);name.HorizontalAlignment=HorizontalAlignment.Stretch;
        foreach(var date in new[]{start,end}){date.Width=132;date.Margin=new(8,0,8,8);date.HorizontalAlignment=HorizontalAlignment.Left;}
        var badges=new WrapPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new(8,0,4,8)};var view=new Grid{Margin=new(0,10,0,0),Focusable=true};
        foreach(var width in new[]{88d,128,150,150,double.NaN,40})view.ColumnDefinitions.Add(new(){Width=double.IsNaN(width)?new(1,GridUnitType.Star):new(width)});
        var row=new Row(worker,name,start,end,badges,view);rows.Add(row);
        var delete=SimpleUi.Button("DeleteWorker_"+worker.Id,"삭제",()=>{rows.Remove(row);table.Children.Remove(view);rowActions.Remove(worker.Id);if(selectedRow==row)selectedRow=null;RefreshRowActions();if(Session.Current.Workers.Any(w=>w.Id==worker.Id))archived.Add(worker with {Archived=true});relations.RemoveAll(r=>r.Params is WorkRelationParams p&&(p.WorkerA==worker.Id||p.WorkerB==worker.Id));Dirty();RefreshBadges();});
        delete.Content=new System.Windows.Shapes.Path{Data=System.Windows.Media.Geometry.Parse("M4,7 L20,7 M9,7 L9,4 L15,4 L15,7 M6,7 L7,20 L17,20 L18,7 M10,10 L10,17 M14,10 L14,17"),Stroke=SimpleUi.Brush("#8A919E"),StrokeThickness=1.5,Width=18,Height=18,Stretch=System.Windows.Media.Stretch.Uniform};delete.ToolTip="삭제";delete.Width=36;delete.MinHeight=36;delete.Height=36;delete.Padding=new(8);delete.BorderThickness=new(0);delete.VerticalAlignment=VerticalAlignment.Center;delete.Margin=new(0,0,8,8);
        System.Windows.Automation.AutomationProperties.SetName(delete,"삭제");name.FontWeight=FontWeights.Bold;name.BorderBrush=SimpleUi.Brush("#00FFFFFF");name.Background=SimpleUi.Brush("#00FFFFFF");
        var divider=new Border{Height=1,Background=SimpleUi.Brush("#EEF0F3"),VerticalAlignment=VerticalAlignment.Bottom};Grid.SetColumnSpan(divider,6);view.Children.Add(divider);
        foreach(var (control,i) in new UIElement[]{name,start,end,badges,delete}.Select((v,i)=>(v,i))){Grid.SetColumn(control,i+1);view.Children.Add(control);}var grip=SimpleUi.Button("DragWorker_"+worker.Id,"⋮⋮",()=>{});grip.Cursor=Cursors.SizeAll;grip.Padding=new(2);grip.MinHeight=32;grip.Margin=new(0);grip.Width=24;grip.ToolTip="끌어서 순서 변경 · Alt+위/아래";
        var controls=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new(4,0,0,8)};controls.Children.Add(grip);
        var number=FlowUi.Id(SimpleUi.Text(rows.Count.ToString(),12),"WorkerOrder_"+worker.Id);number.Width=20;number.Margin=new(0);number.TextAlignment=TextAlignment.Center;number.VerticalAlignment=VerticalAlignment.Center;number.Foreground=SimpleUi.Brush("#8A919E");controls.Children.Add(number);
        var arrows=new StackPanel{Orientation=Orientation.Horizontal};
        foreach(var (step,label) in new[]{(-1,"↑"),(1,"↓")}){var b=SimpleUi.Button((step<0?"WorkerUp_":"WorkerDown_")+worker.Id,label,()=>MoveBy(row,step));b.Width=20;b.MinHeight=24;b.Height=24;b.FontSize=12;b.Padding=new(0);b.Margin=new(0);b.ToolTip=step<0?"위로 이동 · Alt+↑":"아래로 이동 · Alt+↓";arrows.Children.Add(b);}controls.Children.Add(arrows);view.Children.Add(controls);rowActions[worker.Id]=(arrows,number);
        view.MouseEnter+=(_,_)=>RefreshRowActions();view.MouseLeave+=(_,_)=>RefreshRowActions();view.GotKeyboardFocus+=(_,_)=>RefreshRowActions();view.LostKeyboardFocus+=(_,_)=>RefreshRowActions();view.PreviewMouseDown+=(_,_)=>{selectedRow=row;RefreshRowActions();};
        RefreshRowActions();
        var marker=FlowUi.Id(new Border{Height=3,Background=SimpleUi.Brush("#2447B8"),VerticalAlignment=VerticalAlignment.Top,Visibility=Visibility.Collapsed,IsHitTestVisible=false},"DropLine_"+worker.Id);Grid.SetColumnSpan(marker,6);Panel.SetZIndex(marker,5);view.Children.Add(marker);view.Tag=marker;
        Point? startPoint=null;grip.PreviewMouseLeftButtonDown+=(_,e)=>startPoint=e.GetPosition(grip);grip.PreviewMouseMove+=(_,e)=>{if(e.LeftButton!=MouseButtonState.Pressed||startPoint is not { } first)return;var now=e.GetPosition(grip);if(Math.Abs(now.X-first.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(now.Y-first.Y)<SystemParameters.MinimumVerticalDragDistance)return;startPoint=null;try{DragDrop.DoDragDrop(grip,new DataObject("DutySetter.Worker",worker.Id),DragDropEffects.Move);}finally{dropBehavior?.Stop();ShowDropIndicator(null);}};
        foreach(var (key,step) in new[]{(Key.Up,-1),(Key.Down,1)})
        {
            var command=new CommunityToolkit.Mvvm.Input.RelayCommand(()=>{var focus=Keyboard.FocusedElement as UIElement;MoveBy(row,step);focus?.Focus();},()=>System.Windows.Automation.AutomationProperties.GetAutomationId(Keyboard.FocusedElement as DependencyObject??view)!="DateText");
            view.InputBindings.Add(new KeyBinding(command,key,ModifierKeys.Alt));
        }
        WorkerDropBehavior.EnableTargets(view);view.Loaded+=(_,_)=>WorkerDropBehavior.EnableTargets(view);
        table.Children.Add(view);Watch(name);Watch(start);Watch(end);RefreshBadges();
    }
    private void RefreshRowActions()
    {
        foreach(var (row,index) in rows.Select((value,index)=>(value,index)))if(rowActions.TryGetValue(row.Worker.Id,out var state))
        {state.Number.Text=(index+1).ToString();bool visible=row.View.IsMouseOver;state.Actions.Visibility=visible?Visibility.Visible:Visibility.Collapsed;foreach(var button in state.Actions.Children.OfType<Button>())button.Visibility=state.Actions.Visibility;}
    }
    private void MoveBy(Row row,int delta){int target=rows.IndexOf(row)+delta;if(target>=0&&target<rows.Count)MoveWorker(row.Worker.Id,rows[target].Worker.Id,delta>0);}
    public void ShowDropIndicator(string? targetId,bool after=false)
    {
        foreach(var row in rows)if(row.View.Tag is Border line){line.Visibility=row.Worker.Id==targetId?Visibility.Visible:Visibility.Collapsed;line.VerticalAlignment=after?VerticalAlignment.Bottom:VerticalAlignment.Top;}
    }
    public void MoveWorker(string workerId,string targetId,bool after=false)
    {
        var row=rows.FirstOrDefault(r=>r.Worker.Id==workerId);var target=rows.FirstOrDefault(r=>r.Worker.Id==targetId);if(row is null||target is null||row==target)return;
        rows.Remove(row);int index=rows.IndexOf(target)+(after?1:0);rows.Insert(index,row);table.Children.Clear();foreach(var item in rows)table.Children.Add(item.View);RefreshRowActions();ShowDropIndicator(null);Dirty();
    }
    private void RefreshBadges()
    {
        foreach(var row in rows)
        {
            row.Relations.Children.Clear();
            var relation=relations.FirstOrDefault(r=>r.Enabled&&r.Params is WorkRelationParams {Relation:RelationKind.Together} p&&(p.WorkerA==row.Worker.Id||p.WorkerB==row.Worker.Id));
            var param=relation?.Params as WorkRelationParams;var other=param is null?null:rows.FirstOrDefault(w=>w.Worker.Id==(param.WorkerA==row.Worker.Id?param.WorkerB:param.WorkerA));
            var badge=SimpleUi.Button("AddRelation_"+row.Worker.Id,param is null?"단독 근무 ▾":"같이 · "+other?.Name.Text+" ▾",()=>OpenRelation(row));badge.SetResourceReference(StyleProperty,"PillButton");badge.MinHeight=34;badge.Padding=new(10,5,10,5);badge.FontSize=12;badge.BorderThickness=new(0);badge.Background=SimpleUi.Brush(param is null?"#EEF0F3":"#E3EEFF");badge.Foreground=SimpleUi.Brush(param is null?"#4A5160":"#1F4AA8");badge.ToolTip=param is null?"혼자 한 자리를 채웁니다.":$"둘이 한 자리를 채웁니다. {param.From?.ToString("yyyy-MM-dd")??"계속"} ~ {param.To?.ToString("yyyy-MM-dd")??"계속"}";badge.AllowDrop=true;badge.Loaded+=(_,_)=>WorkerDropBehavior.EnableTargets(badge);row.Relations.Children.Add(badge);
        }
    }
    private void OpenRelation(Row row)
    {
        owner=row;editor=new StackPanel();
        var existing=relations.Where(r=>r.Enabled).Select(r=>r.Params).OfType<WorkRelationParams>().FirstOrDefault(p=>p.Relation==RelationKind.Together&&(p.WorkerA==row.Worker.Id||p.WorkerB==row.Worker.Id));
        var solo=FlowUi.Id(new RadioButton{Content="단독 근무 — 혼자 한 자리",GroupName="WorkRelationKind",IsChecked=existing is null,Margin=new(0,4,0,12)},"RelationSolo");
        together=FlowUi.Id(new RadioButton{Content="같이 근무 — 상대와 둘이 한 자리",GroupName="WorkRelationKind",IsChecked=existing is not null,Margin=new(0,4,0,16)},"RelationTogether");solo.SetResourceReference(StyleProperty,"RelationOption");together.SetResourceReference(StyleProperty,"RelationOption");editor.Children.Add(solo);editor.Children.Add(together);
        foreach(var option in new[]{solo,together})
        {
            option.PreviewMouseLeftButtonDown+=(_,e)=>{option.IsChecked=true;option.Focus();e.Handled=true;};
            option.PreviewKeyDown+=(_,e)=>{
                if(e.Key is Key.Up or Key.Down or Key.Left or Key.Right){var next=option==solo?together:solo;next.IsChecked=true;next.Focus();e.Handled=true;}
                else if(e.Key==Key.Space){option.IsChecked=true;e.Handled=true;}
            };
        }
        partner=FlowUi.Choice("RelationPartner",rows.Where(r=>r!=row).Select(r=>(r.Worker.Id,r.Name.Text)),existing is null?null:existing.WorkerA==row.Worker.Id?existing.WorkerB:existing.WorkerA);
        from=SimpleUi.Date("RelationFrom",existing?.From);to=SimpleUi.Date("RelationTo",existing?.To);
        var fields=FlowUi.Id(new WrapPanel{Visibility=existing is null?Visibility.Collapsed:Visibility.Visible},"RelationFields");fields.Children.Add(SimpleUi.Label("상대",partner));fields.Children.Add(SimpleUi.Label("시작",from));fields.Children.Add(SimpleUi.Label("끝",to));editor.Children.Add(fields);
        together.Checked+=(_,_)=>fields.Visibility=Visibility.Visible;solo.Checked+=(_,_)=>fields.Visibility=Visibility.Collapsed;
        _=AppModal.EditorAsync(Window.GetWindow(this),"근무 방식 · "+row.Name.Text,editor,"SaveRelation","저장",()=>{if(CommitRelation())Dirty();return true;});
        editor.Children.Add(SimpleUi.Text("기간을 비우면 계속 적용됩니다.",13));
    }
    private bool CommitRelation()
    {
        if(owner is null)throw new ArgumentException("근무자를 선택하세요.");
        if(together?.IsChecked!=true){int removed=relations.RemoveAll(r=>r.Params is WorkRelationParams {Relation:RelationKind.Together} p&&(p.WorkerA==owner.Worker.Id||p.WorkerB==owner.Worker.Id));RefreshBadges();return removed>0;}
        if(partner is null||FlowUi.Value(partner) is not { } id)throw new ArgumentException("함께 한 자리를 채울 상대를 선택하세요.");
        var first=SimpleUi.ReadDate(from!);var last=SimpleUi.ReadDate(to!);if(first>last)throw new ArgumentException("시작일은 종료일보다 늦을 수 없습니다.");
        var p=new WorkRelationParams(RelationKind.Together,owner.Worker.Id,id,first,last){SharedSlot=true};
        if(relations.Any(r=>r.Params is WorkRelationParams q&&q==p))return false;
        relations.RemoveAll(r=>r.Params is WorkRelationParams {Relation:RelationKind.Together} old&&(old.WorkerA==owner.Worker.Id||old.WorkerB==owner.Worker.Id));
        relations.Add(new(Guid.NewGuid().ToString(),RuleKind.WorkRelation,true,Severity.Required,p));RefreshBadges();return true;
    }
    protected override bool Apply()
    {
        var workers=rows.Select((r,i)=>r.Worker with {Name=r.Name.Text.Trim(),DisplayOrder=i,EmploymentStart=SimpleUi.ReadDate(r.Start),EmploymentEnd=SimpleUi.ReadDate(r.End)}).Concat(archived).ToArray();
        var mapped=SimpleSettingsMapper.Workers(Session.Current,Session.Positions,workers);
        return Session.Change(mapped.Settings with {Rules=mapped.Settings.Rules.Where(r=>r.Kind!=RuleKind.WorkRelation).Concat(relations).ToArray()},mapped.Positions);
    }
}
