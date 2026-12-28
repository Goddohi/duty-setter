using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using DutySetter.Domain.Model;
using DutySetter.Domain.Rules;
using DutySetter.Domain.Validation;
using DutySetter.App.ViewModels;
using DutySetter.App.Views;
namespace DutySetter.App.Simple;

public sealed partial class SimpleWorkersPage : SimpleEditor
{
    private sealed record Row(Worker Worker,TextBox Name,Border ShiftBadgeSlot,DateInput Start,DateInput End,WrapPanel Relations,Grid View,Border Surface,Border DragLabel,Button DaysChip);
    private readonly List<Row> rows=[];
    private readonly HashSet<string> revealedErrors=[];
    private readonly StackPanel table=new();
    private readonly TextBlock rosterSize=FlowUi.Id(SimpleUi.Copy("",13,true),"WorkerRosterSize");
    private readonly CheckBox hideRetired;
    private static readonly double[] Columns=[94,168,161,161,double.NaN,133,52];
    private static readonly double[] CompactColumns=[70,112,132,132,double.NaN,0,40];
    private bool compact;
    private string? dragOrigin,dropTarget;

    private void SizeColumns(Grid grid)
    {
        var widths=compact?CompactColumns:Columns;
        for(int i=0;i<widths.Length;i++)
            grid.ColumnDefinitions[i].Width=double.IsNaN(widths[i])?new(1,GridUnitType.Star):new(widths[i]);
    }
    private StackPanel editor=new();
    private readonly TextBlock emptyWorkers=FlowUi.Id(SimpleUi.Copy("아직 등록한 근무자가 없습니다. ‘사람 추가’를 눌러 이름을 입력하세요."),"EmptyWorkersHint");
    private ScrollViewer? rowScroll;
    private WorkerDropBehavior? dropBehavior;
    private Row? selectedRow;
    private readonly Dictionary<string,(StackPanel Actions,TextBlock Number)> rowActions=new();
    private readonly List<RuleConfig> relations;
    private readonly List<RuleConfig> fixedDays;
    private readonly Dictionary<string,IReadOnlyList<DayOfWeek>?> dayChanges=new();
    private readonly Dictionary<string,DateOnly?> weekChanges=new();
    private readonly Dictionary<string,IReadOnlyList<string>?> shiftChanges=new();
    private readonly IReadOnlyList<ShiftType> availableTypes;
    private readonly Popup weekdayPopup=FlowUi.Id(new Popup{Placement=PlacementMode.Custom,StaysOpen=false,AllowsTransparency=true},"WorkerWeekdayEditor");
    private readonly List<Worker> archived;
    private Row? owner;
    private ComboBox? partner;
    private RadioButton? together;
    private DateInput? from,to;
    public SimpleWorkersPage(SettingsViewModel session):base(session,"명단","사람마다 가능한 요일과 근무를 정하세요.","WorkersHeading")
    {
        relations=SimpleSettingsMapper.ForSimpleMode(session.Current).Rules.Where(r=>r.Kind==RuleKind.WorkRelation).ToList();archived=session.Current.Workers.Where(w=>w.Archived).ToList();
        fixedDays=session.Current.Rules.Where(r=>r.Kind==RuleKind.FixedWeekday).ToList();
        availableTypes=ShiftEligibility.ActiveTypes(session.Current);
        var add=SimpleUi.Decorate(SimpleUi.Button("AddWorker","사람 추가",()=>{Add(new(Guid.NewGuid().ToString(),"",rows.Count,false,[],null,null));Dirty();}),"Add");
        add.Margin=new(0);add.VerticalAlignment=VerticalAlignment.Center;
        hideRetired=FlowUi.Id(new CheckBox{Content="퇴사자 숨기기",IsChecked=session.HideRetiredWorkers,VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,16,0)},"HideRetiredWorkers");
        hideRetired.Checked+=(_,_)=>RefreshVisibility();hideRetired.Unchecked+=(_,_)=>RefreshVisibility();
        hideRetired.Checked+=SaveFilter;hideRetired.Unchecked+=SaveFilter;
        var tools=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        tools.Children.Add(hideRetired);tools.Children.Add(add);Grid.SetColumn(tools,1);Heading.Children.Add(tools);
        var headings=new Grid();foreach(var width in Columns)headings.ColumnDefinitions.Add(new(){Width=double.IsNaN(width)?new(1,GridUnitType.Star):new(width)});
        headings.Height=44;
        foreach(var (label,i) in new[]{"순서","이름","입사일","퇴사일","근무 방식","가능 요일","삭제"}.Select((v,i)=>(v,i))){var t=SimpleUi.Copy(label,13,true);t.Foreground=SimpleUi.Tone("TextSecondary");t.Margin=new(i==0?20:12,0,0,0);t.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(t,i);headings.Children.Add(t);} System.Windows.Automation.AutomationProperties.SetAutomationId(headings,"WorkersHeader");
        foreach(var w in session.Current.Workers.Where(w=>!w.Archived).OrderBy(w=>w.DisplayOrder))Add(w);
        rowScroll=FlowUi.Id(new ScrollViewer{HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalContentAlignment=HorizontalAlignment.Stretch,Content=table},"WorkersScroll");
        table.MinWidth=0;
        dropBehavior=new WorkerDropBehavior(rowScroll,()=>rows.Where(r=>r.View.Visibility==Visibility.Visible).Select(r=>(r.Worker.Id,(FrameworkElement)r.View)).ToArray(),CanMoveWorker,ShowDropIndicator,MoveWorker);
        var tableLayout=new Grid();tableLayout.RowDefinitions.Add(new(){Height=GridLength.Auto});tableLayout.RowDefinitions.Add(new(){Height=new(1,GridUnitType.Star)});tableLayout.RowDefinitions.Add(new(){Height=GridLength.Auto});tableLayout.Children.Add(SimpleUi.TableHeading(headings));Grid.SetRow(rowScroll,1);tableLayout.Children.Add(rowScroll);
        emptyWorkers.HorizontalAlignment=HorizontalAlignment.Center;emptyWorkers.VerticalAlignment=VerticalAlignment.Center;
        emptyWorkers.IsHitTestVisible=false;emptyWorkers.Foreground=SimpleUi.Tone("TextSecondary");
        Grid.SetRow(emptyWorkers,1);tableLayout.Children.Add(emptyWorkers);
        var corners=(CornerRadius)FindResource("CardRadius");
        var total=new Border{Child=rosterSize,MinHeight=48,Padding=new(20,12,20,12),Background=SimpleUi.Tone("TableFooter"),CornerRadius=new(0,0,corners.BottomRight,corners.BottomLeft)};
        rosterSize.Foreground=SimpleUi.Tone("TextSecondary");rosterSize.Text=$"총 {rows.Count}명";Grid.SetRow(total,2);tableLayout.Children.Add(total);
        var tableCard=SimpleUi.Card(tableLayout);tableCard.Padding=new(0);tableCard.Margin=new(0);tableCard.ClipToBounds=true;
        tableCard.SizeChanged+=(_,e)=>
        {
            bool next=e.NewSize.Width<800;
            if(compact==next)return;
            compact=next;SizeColumns(headings);
            foreach(var row in rows)SizeRow(row);
        };
        var root=new DockPanel();Body.Children.Remove(Heading);DockPanel.SetDock(Heading,Dock.Top);root.Children.Add(Heading);
        DockPanel.SetDock(weekdayPopup,Dock.Top);root.Children.Add(weekdayPopup);
        weekdayPopup.CustomPopupPlacementCallback=PlaceWeekdays;
        TonalMotion.SetPopupDuration(weekdayPopup,170);
        weekdayPopup.Closed+=(_,_)=>{weekdayPopup.Child=null;};
        Unloaded+=(_,_)=>weekdayPopup.IsOpen=false;
        root.Children.Add(tableCard);Content=root;
        RefreshVisibility();
        Loading=false;
    }
    private void Add(Worker worker)
    {
        var name=SimpleUi.Input("WorkerName_"+worker.Id,worker.Name,140);var start=SimpleUi.Date("EmploymentStart_"+worker.Id,worker.EmploymentStart,"입사일 입력");var end=SimpleUi.Date("EmploymentEnd_"+worker.Id,worker.EmploymentEnd,"계속 근무");
        name.Width=double.NaN;name.Margin=new(4,0,2,0);name.HorizontalAlignment=HorizontalAlignment.Stretch;name.VerticalAlignment=VerticalAlignment.Center;name.FontSize=15;
        var shiftBadgeSlot=new Border{HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
        foreach(var date in new[]{start,end}){date.Width=156;date.Margin=new(12,0,12,0);date.HorizontalAlignment=HorizontalAlignment.Left;date.VerticalAlignment=VerticalAlignment.Center;}
        var badges=new WrapPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new(12,0,4,0)};var view=new Grid{Focusable=true,Background=System.Windows.Media.Brushes.Transparent};
        view.RowDefinitions.Add(new(){Height=GridLength.Auto,MinHeight=66});view.RowDefinitions.Add(new(){Height=GridLength.Auto});
        foreach(var width in Columns)view.ColumnDefinitions.Add(new(){Width=double.IsNaN(width)?new(1,GridUnitType.Star):new(width)});
        var surface=new Border{CornerRadius=new(10),Margin=new(4,2,4,2),IsHitTestVisible=false,BorderBrush=SimpleUi.Tone("BorderDefault")};
        surface.SetResourceReference(Border.BorderThicknessProperty,"ChromeBorderThickness");
        Grid.SetColumnSpan(surface,7);view.Children.Add(surface);
        var dragLabel=SimpleUi.Badge("이동 중","Accent","OnAccent",11);
        dragLabel.Visibility=Visibility.Collapsed;dragLabel.IsHitTestVisible=false;
        dragLabel.HorizontalAlignment=HorizontalAlignment.Right;dragLabel.Margin=new(0,0,6,0);
        Grid.SetColumn(dragLabel,4);Panel.SetZIndex(dragLabel,5);view.Children.Add(dragLabel);
        var daysChip=SimpleUi.Button("WorkerDays_"+worker.Id,"모든 요일",()=>{});
        daysChip.SetResourceReference(StyleProperty,"PillButton");daysChip.FontSize=12;daysChip.MinHeight=30;daysChip.Margin=new(4,0,4,0);
        daysChip.Padding=new(6,3,6,3);daysChip.VerticalAlignment=VerticalAlignment.Center;daysChip.HorizontalAlignment=HorizontalAlignment.Left;
        var row=new Row(worker,name,shiftBadgeSlot,start,end,badges,view,surface,dragLabel,daysChip);rows.Add(row);
        daysChip.Click+=(_,_)=>OpenWeekdays(row);
        Grid.SetColumn(daysChip,5);view.Children.Add(daysChip);SizeRow(row);UpdateDayChip(row);
        var delete=SimpleUi.Button("DeleteWorker_"+worker.Id,"삭제",()=>{rows.Remove(row);table.Children.Remove(view);rowActions.Remove(worker.Id);revealedErrors.Remove(worker.Id);if(selectedRow==row)selectedRow=null;RefreshVisibility();if(Session.Current.Workers.Any(w=>w.Id==worker.Id))archived.Add(worker with {Archived=true});relations.RemoveAll(r=>r.Params is WorkRelationParams p&&(p.WorkerA==worker.Id||p.WorkerB==worker.Id));fixedDays.RemoveAll(r=>r.Params is FixedWeekdayParams p&&p.WorkerId==worker.Id);Dirty();RefreshBadges();});
        SimpleUi.Decorate(delete,"Delete",true,"DeleteButton");delete.Width=36;delete.Height=36;delete.VerticalAlignment=VerticalAlignment.Center;delete.Margin=new(0);
        void DescribeDelete(){var label=string.IsNullOrWhiteSpace(name.Text)?"삭제":name.Text+" 삭제";delete.ToolTip=label;System.Windows.Automation.AutomationProperties.SetName(delete,label);}
        var hint=FlowUi.Id(SimpleUi.Copy("이름 입력",14),"WorkerNameHint_"+worker.Id);
        hint.Foreground=SimpleUi.Tone("Placeholder");hint.Margin=new(14,0,0,0);
        hint.VerticalAlignment=VerticalAlignment.Center;hint.IsHitTestVisible=false;
        void DescribeFields()
        {
            DescribeDelete();
            bool blank=string.IsNullOrWhiteSpace(name.Text);
            var person=blank?"새 근무자":name.Text.Trim();
            System.Windows.Automation.AutomationProperties.SetName(name,person+" 이름");
            start.Describe(person+" 입사일");
            end.Describe(person+" 퇴사일");
            hint.Visibility=blank?Visibility.Visible:Visibility.Collapsed;
            name.BorderBrush=blank?SimpleUi.Tone("BorderInput"):System.Windows.Media.Brushes.Transparent;
            name.Background=blank?SimpleUi.Tone("FieldSurface"):System.Windows.Media.Brushes.Transparent;
        }
        name.TextChanged+=(_,_)=>DescribeFields();DescribeFields();
        name.FontWeight=FontWeights.Bold;name.BorderThickness=new(1);

        var nameError=InputFeedback.Attach(name);nameError.Margin=new(4,0,0,0);Grid.SetRow(nameError,1);Grid.SetColumn(nameError,1);view.Children.Add(nameError);
        foreach(var (control,i) in new UIElement[]{name,start,end,badges}.Select((v,i)=>(v,i))){Grid.SetColumn(control,i+1);view.Children.Add(control);}
        Grid.SetColumn(hint,1);view.Children.Add(hint);
        Grid.SetColumn(shiftBadgeSlot,1);view.Children.Add(shiftBadgeSlot);
        Grid.SetColumn(delete,6);view.Children.Add(delete);
        var grip=SimpleUi.Decorate(SimpleUi.Button("DragWorker_"+worker.Id,"순서 이동",()=>{}),"Move",true,"GhostButton");grip.Cursor=Cursors.SizeAll;grip.MinHeight=32;grip.Margin=new(0);grip.Width=24;grip.ToolTip="끌어서 순서 변경 · Alt+위/아래";
        var controls=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new(10,0,0,0)};controls.Children.Add(grip);
        var number=FlowUi.Id(SimpleUi.Text(rows.Count.ToString(),12),"WorkerOrder_"+worker.Id);number.Width=20;number.Margin=new(0);number.TextAlignment=TextAlignment.Center;number.VerticalAlignment=VerticalAlignment.Center;number.Foreground=SimpleUi.Tone("MutedText");controls.Children.Add(number);
        var arrows=new StackPanel{Orientation=Orientation.Horizontal};
        foreach(var (step,label) in new[]{(-1,"↑"),(1,"↓")}){var b=SimpleUi.Button((step<0?"WorkerUp_":"WorkerDown_")+worker.Id,label,()=>MoveBy(row,step));b.Width=20;b.MinHeight=24;b.Height=24;b.FontSize=12;b.Padding=new(0);b.Margin=new(0);b.ToolTip=step<0?"위로 이동 · Alt+↑":"아래로 이동 · Alt+↓";arrows.Children.Add(b);}controls.Children.Add(arrows);view.Children.Add(controls);rowActions[worker.Id]=(arrows,number);SizeActions(controls,arrows,number);
        view.MouseEnter+=(_,_)=>RefreshRowActions();view.MouseLeave+=(_,_)=>RefreshRowActions();view.GotKeyboardFocus+=(_,_)=>RefreshRowActions();view.LostKeyboardFocus+=(_,_)=>RefreshRowActions();view.PreviewMouseDown+=(_,_)=>{selectedRow=row;RefreshRowActions();};
        RefreshRowActions();
        var direction=SimpleUi.Icon("ChevronDown",12);direction.Foreground=SimpleUi.Tone("OnAccent");
        var caption=SimpleUi.Copy("뒤에 놓기",11,true);caption.Foreground=SimpleUi.Tone("OnAccent");caption.Margin=new(4,0,0,0);
        var dropLabel=new StackPanel{Orientation=Orientation.Horizontal};dropLabel.Children.Add(direction);dropLabel.Children.Add(caption);
        var marker=FlowUi.Id(new Border{Padding=new(8,1,8,1),CornerRadius=new(8),Child=dropLabel,HorizontalAlignment=HorizontalAlignment.Center,Background=SimpleUi.Tone("Accent"),VerticalAlignment=VerticalAlignment.Top,Visibility=Visibility.Collapsed,IsHitTestVisible=false},"DropLine_"+worker.Id);Grid.SetColumnSpan(marker,7);Panel.SetZIndex(marker,5);view.Children.Add(marker);view.Tag=marker;
        Point? startPoint=null;grip.PreviewMouseLeftButtonDown+=(_,e)=>startPoint=e.GetPosition(grip);grip.PreviewMouseMove+=(_,e)=>{if(e.LeftButton!=MouseButtonState.Pressed||startPoint is not { } first)return;var now=e.GetPosition(grip);if(Math.Abs(now.X-first.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(now.Y-first.Y)<SystemParameters.MinimumVerticalDragDistance)return;startPoint=null;dragOrigin=worker.Id;RefreshRowActions();try{DragDrop.DoDragDrop(grip,new DataObject("DutySetter.Worker",worker.Id),DragDropEffects.Move);}finally{dragOrigin=null;dropBehavior?.Stop();ShowDropIndicator(null);}};
        foreach(var (key,step) in new[]{(Key.Up,-1),(Key.Down,1)})
        {
            var command=new CommunityToolkit.Mvvm.Input.RelayCommand(()=>{var focus=Keyboard.FocusedElement as UIElement;MoveBy(row,step);focus?.Focus();},()=>System.Windows.Automation.AutomationProperties.GetAutomationId(Keyboard.FocusedElement as DependencyObject??view)!="DateText");
            view.InputBindings.Add(new KeyBinding(command,key,ModifierKeys.Alt));
        }
        WorkerDropBehavior.EnableTargets(view);view.Loaded+=(_,_)=>WorkerDropBehavior.EnableTargets(view);
        void ShowErrorRow()
        {
            if(row.View.Visibility!=Visibility.Collapsed)return;
            revealedErrors.Add(worker.Id);
            RefreshVisibility();
        }
        foreach(var field in new FrameworkElement[]{name,start,end})InputFeedback.RevealOnError(field,ShowErrorRow);
        table.Children.Add(view);Watch(name);Watch(start);Watch(end);
        name.TextChanged+=(_,_)=>RefreshBadges();
        RefreshBadges();RefreshVisibility();
    }

    private void SizeRow(Row row)
    {
        SizeColumns(row.View);
        foreach(var date in new[]{row.Start,row.End})
        {
            date.Width=compact?122:145;
            date.Margin=compact?new(4,0,4,0):new(8,0,8,0);
        }
        Grid.SetColumn(row.DaysChip,compact?4:5);
        row.DaysChip.VerticalAlignment=compact?VerticalAlignment.Bottom:VerticalAlignment.Center;
        row.Relations.VerticalAlignment=compact?VerticalAlignment.Top:VerticalAlignment.Center;
        row.DaysChip.Margin=compact?new(12,0,4,2):new(4,0,4,0);
        row.Relations.Margin=compact?new(12,3,4,0):new(12,0,4,0);
        if(rowActions.TryGetValue(row.Worker.Id,out var state)&&state.Actions.Parent is StackPanel controls)
            SizeActions(controls,state.Actions,state.Number);
    }

    private void SizeActions(StackPanel controls,StackPanel arrows,TextBlock number)
    {
        controls.Margin=new(compact?2:10,0,0,0);
        if(controls.Children[0] is Button grip)grip.Width=compact?20:24;
        number.Width=compact?14:20;
        foreach(var button in arrows.Children.OfType<Button>())button.Width=compact?16:20;
    }

    private async void SaveFilter(object sender,RoutedEventArgs e)
    {
        bool hide=hideRetired.IsChecked==true;
        if(Loading||hide==Session.HideRetiredWorkers)return;
        hideRetired.IsEnabled=false;
        try
        {
            if(!await Session.SaveHideRetiredWorkersAsync(hide))hideRetired.IsChecked=Session.HideRetiredWorkers;
        }
        finally{hideRetired.IsEnabled=true;}
    }

    private bool IsFiltered(Row row)=>hideRetired.IsChecked==true&&row.End.SelectedDate is { } end&&end.Date<DateTime.Today;

    private void RefreshVisibility()
    {
        emptyWorkers.Visibility=rows.Count==0?Visibility.Visible:Visibility.Collapsed;
        int hidden=0;
        foreach(var row in rows)
        {
            bool retired=IsFiltered(row)&&!revealedErrors.Contains(row.Worker.Id);
            row.View.Visibility=retired?Visibility.Collapsed:Visibility.Visible;
            if(retired)hidden++;
        }
        rosterSize.Text=hidden==0?$"총 {rows.Count}명":$"총 {rows.Count}명 · 퇴사 {hidden}명 숨김";
        RefreshRowActions();
    }
    private void RefreshRowActions()
    {
        int visibleCount=rows.Count(IsVisibleRow);
        int visibleNumber=0;
        foreach(var row in rows)if(rowActions.TryGetValue(row.Worker.Id,out var state))
        {
            bool visible=IsVisibleRow(row);
            state.Number.Text=visible?(++visibleNumber).ToString():"";
            state.Actions.Visibility=visible&&row.View.IsMouseOver?Visibility.Visible:Visibility.Collapsed;
            row.DragLabel.Visibility=row.Worker.Id==dragOrigin?Visibility.Visible:Visibility.Collapsed;
            string? background=row.Worker.Id==dragOrigin?"RowDragging":
                row.Worker.Id==dropTarget||row==selectedRow&&row.View.IsKeyboardFocusWithin?"RowSelected":
                row.View.IsMouseOver?"RowHover":null;
            row.Surface.Background=background is null?System.Windows.Media.Brushes.Transparent:SimpleUi.Tone(background);
            foreach(var (button,i) in state.Actions.Children.OfType<Button>().Select((button,i)=>(button,i)))
            {
                button.Visibility=state.Actions.Visibility;
                button.IsEnabled=visible&&(i==0?visibleNumber>1:visibleNumber<visibleCount);
            }
        }
    }
    private static bool IsVisibleRow(Row row)=>row.View.Visibility==Visibility.Visible;

    private void MoveBy(Row row,int delta)
    {
        var visible=rows.Where(IsVisibleRow).ToArray();
        int source=Array.IndexOf(visible,row);
        int target=source+delta;
        if(source>=0&&target>=0&&target<visible.Length)
            MoveWorker(row.Worker.Id,visible[target].Worker.Id,delta>0);
    }
    public void ShowDropIndicator(string? targetId,bool after=false)
    {
        dropTarget=targetId;
        foreach(var row in rows)if(row.View.Tag is Border line)
        {
            line.Visibility=row.Worker.Id==targetId?Visibility.Visible:Visibility.Collapsed;
            line.VerticalAlignment=after?VerticalAlignment.Bottom:VerticalAlignment.Top;
            if(line.Visibility==Visibility.Visible&&line.Child is StackPanel label)
            {
                ((UiGlyph)label.Children[0]).Glyph=SimpleUi.Glyph(after?"ChevronDown":"ChevronUp");
                ((TextBlock)label.Children[1]).Text=after?"뒤에 놓기":"앞에 놓기";
            }
        }
        RefreshRowActions();
    }
    public void MoveWorker(string workerId,string targetId,bool after=false)
    {
        if(FindMove(workerId,targetId,after) is not { } move)return;
        var row=rows[move.From];
        rows.RemoveAt(move.From);
        rows.Insert(move.To,row);
        table.Children.Remove(row.View);
        table.Children.Insert(move.To,row.View);
        RefreshRowActions();
        ShowDropIndicator(null);
        Dirty();
    }

    private bool CanMoveWorker(string workerId,string targetId,bool after)=>FindMove(workerId,targetId,after) is not null;

    private (int From,int To)? FindMove(string workerId,string targetId,bool after)
    {
        int source=rows.FindIndex(row=>row.Worker.Id==workerId),target=rows.FindIndex(row=>row.Worker.Id==targetId);
        if(source<0||target<0||source==target||!IsVisibleRow(rows[source])||!IsVisibleRow(rows[target]))return null;

        int boundary=target+(after?1:0);
        int before=boundary-1,next=boundary;
        while(before>=0&&(before==source||!IsVisibleRow(rows[before])))before--;
        while(next<rows.Count&&(next==source||!IsVisibleRow(rows[next])))next++;

        // In the visible gap, keep the source on its original side of as many hidden rows as possible.
        int first=before+1-(source<before?1:0);
        int last=next-(source<next?1:0);
        int destination=Math.Clamp(source,first,last);
        return destination==source?null:(source,destination);
    }
    private IReadOnlyDictionary<string,string> CurrentLabels()=>WorkerLabels.For(rows.Select(r=>r.Worker with {Name=r.Name.Text.Trim()}).Concat(archived));

    private void RefreshBadges()
    {
        var labels=CurrentLabels();
        foreach(var row in rows)
        {
            row.Relations.Children.Clear();
            var relation=relations.FirstOrDefault(r=>r.Enabled&&r.Params is WorkRelationParams {Relation:RelationKind.Together} p&&(p.WorkerA==row.Worker.Id||p.WorkerB==row.Worker.Id));
            var param=relation?.Params as WorkRelationParams;
            var other=param is null?null:labels.GetValueOrDefault(param.WorkerA==row.Worker.Id?param.WorkerB:param.WorkerA);
            var badge=SimpleUi.Button("AddRelation_"+row.Worker.Id,param is null?"단독 근무":"같이 · "+other,()=>OpenRelation(row));
            badge.SetResourceReference(StyleProperty,"PillButton");if(param is not null)UiChrome.SetIcon(badge,SimpleUi.Glyph("People"));
            badge.MinHeight=32;badge.Padding=new(12,0,12,0);badge.Margin=new(0);badge.FontSize=13;badge.SetResourceReference(BorderThicknessProperty,"ChromeBorderThickness");badge.Background=SimpleUi.Tone(param is null?"DraftBackground":"SelectionBackground");badge.Foreground=SimpleUi.Tone(param is null?"TextControl":"NavigationSelectedText");badge.ToolTip=param is null?"혼자 한 자리를 채웁니다.":$"둘이 한 자리를 채웁니다. {param.From?.ToString("yyyy-MM-dd")??"계속"} ~ {param.To?.ToString("yyyy-MM-dd")??"계속"}";badge.AllowDrop=true;badge.Loaded+=(_,_)=>WorkerDropBehavior.EnableTargets(badge);row.Relations.Children.Add(badge);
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
        var labels=CurrentLabels();
        partner=FlowUi.Choice("RelationPartner",rows.Where(r=>r!=row).Select(r=>(r.Worker.Id,labels[r.Worker.Id])),existing is null?null:existing.WorkerA==row.Worker.Id?existing.WorkerB:existing.WorkerA);
        from=SimpleUi.Date("RelationFrom",existing?.From,"시작일 제한 없음");to=SimpleUi.Date("RelationTo",existing?.To,"종료일 제한 없음");
        var overlap=SimpleUi.Copy("",13,true);
        void RefreshOverlap(){var mate=rows.FirstOrDefault(r=>r.Worker.Id==FlowUi.Value(partner));DescribeOverlap(overlap,mate is null?null:labels[mate.Worker.Id],DaysOf(row),mate is null?null:DaysOf(mate),mate is not null&&OppositeWeeks(WeekOf(row),WeekOf(mate)));}
        partner.SelectionChanged+=(_,_)=>RefreshOverlap();RefreshOverlap();
        var fields=FlowUi.Id(new WrapPanel{Visibility=existing is null?Visibility.Collapsed:Visibility.Visible},"RelationFields");fields.Children.Add(SimpleUi.Label("상대",partner));fields.Children.Add(SimpleUi.Label("시작",from));fields.Children.Add(SimpleUi.Label("끝",to));editor.Children.Add(fields);editor.Children.Add(overlap);overlap.Visibility=existing is null?Visibility.Collapsed:overlap.Visibility;
        together.Checked+=(_,_)=>{fields.Visibility=Visibility.Visible;RefreshOverlap();};
        solo.Checked+=(_,_)=>{fields.Visibility=Visibility.Collapsed;overlap.Visibility=Visibility.Collapsed;};
        _=AppModal.EditorAsync(Window.GetWindow(this),"근무 방식 · "+labels[row.Worker.Id],editor,"SaveRelation","저장",()=>{if(CommitRelation())Dirty();return true;});
        editor.Children.Add(SimpleUi.Text("기간을 비우면 계속 적용됩니다.",13));
    }
    private bool CommitRelation()
    {
        if(owner is null)throw new ArgumentException("근무자를 선택하세요.");
        if(together?.IsChecked!=true){int removed=relations.RemoveAll(r=>r.Params is WorkRelationParams {Relation:RelationKind.Together} p&&(p.WorkerA==owner.Worker.Id||p.WorkerB==owner.Worker.Id));RefreshBadges();return removed>0;}
        if(partner is null||FlowUi.Value(partner) is not { } id)throw new ArgumentException("함께 한 자리를 채울 상대를 선택하세요.");
        var first=SimpleUi.ReadDate(from!);var last=SimpleUi.ReadDate(to!);if(first>last)throw to!.Invalid("종료일은 시작일과 같거나 그 이후여야 합니다.");
        var p=new WorkRelationParams(RelationKind.Together,owner.Worker.Id,id,first,last){SharedSlot=true};
        if(relations.Any(r=>r.Params is WorkRelationParams q&&q==p))return false;
        relations.RemoveAll(r=>r.Params is WorkRelationParams {Relation:RelationKind.Together} old&&(old.WorkerA==owner.Worker.Id||old.WorkerB==owner.Worker.Id));
        relations.Add(new(Guid.NewGuid().ToString(),RuleKind.WorkRelation,true,Severity.Required,p));RefreshBadges();return true;
    }
    protected override bool Apply()
    {
        var workers=rows.Select((r,i)=>
        {
            var name=r.Name.Text.Trim();
            if(name.Length==0)throw InputFeedback.Invalid(r.Name,"이름을 입력하세요.");
            if(!SettingsValidator.IsValidWorkerName(name))
                throw InputFeedback.Invalid(r.Name,$"이름은 한 줄에 {SettingsValidator.MaxWorkerNameLength}자까지 입력하세요.");
            var start=SimpleUi.ReadDate(r.Start);var end=SimpleUi.ReadDate(r.End);
            if(start>end)throw r.End.Invalid("퇴사일은 입사일과 같거나 그 이후여야 합니다.");
            return r.Worker with {Name=name,DisplayOrder=i,EmploymentStart=start,EmploymentEnd=end,AvailableDays=DaysOf(r),
                BiweeklyStart=WeekOf(r),AvailableShiftTypeIds=ShiftsOf(r)};
        }).Concat(archived).ToArray();
        var mapped=SimpleSettingsMapper.Workers(Session.Current,Session.Positions,workers);
        bool applied=Session.Change(mapped.Settings with {Rules=mapped.Settings.Rules.Where(r=>r.Kind is not (RuleKind.WorkRelation or RuleKind.FixedWeekday)).Concat(relations).Concat(fixedDays).ToArray()},mapped.Positions);
        if(applied){revealedErrors.Clear();RefreshVisibility();}
        return applied;
    }
}
