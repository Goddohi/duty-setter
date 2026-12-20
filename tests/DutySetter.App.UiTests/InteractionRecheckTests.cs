using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using DutySetter.App.Simple;
using DutySetter.App.ViewModels;
using DutySetter.Domain.Calendar;
using DutySetter.Domain.Rules;
using DutySetter.Storage;
using static DutySetter.App.UiTests.Step5Fixtures;
namespace DutySetter.App.UiTests;
public class InteractionRecheckTests
{
    internal static Settings Shared(){var m=SimpleSettingsMapper.Write(Basic(4),EmptyPositions,[SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Duty)],new(false,false,false),grouping:ScheduleGrouping.AllTogether);return m.Settings with {Tracks=m.Settings.Tracks.Select(t=>t with {LeaveTurnPolicy=LeaveTurnPolicy.ReturnFirst}).ToArray(),Rules=m.Settings.Rules.Append(Rule(RuleKind.WorkRelation,new WorkRelationParams(RelationKind.Together,I("A"),I("C"),null,null){SharedSlot=true},Severity.Required)).ToArray()};}
    [Fact] public void AnalysisOnlySixSeatCapacityHasAValidConstantNightTeamExample()
    {
        var card=SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Three);card=card with {Shifts=card.Shifts.Select(t=>t with {Count=2}).ToArray()};var m=SimpleSettingsMapper.Write(Basic(7),EmptyPositions,[card],new(true,false,false),grouping:ScheduleGrouping.AllTogether);var s=m.Settings with {Rules=m.Settings.Rules.Append(Rule(RuleKind.WorkRelation,new WorkRelationParams(RelationKind.Together,I("A"),I("C"),null,null){SharedSlot=true},Severity.Required)).ToArray()};
        var cells=new List<RosterCell>();for(int day=1;day<=31;day++)foreach(var (type,people) in new[]{(s.ShiftTypes[0],new[]{"A","C","B"}),(s.ShiftTypes[1],new[]{"D","E"}),(s.ShiftTypes[2],new[]{"F","G"})})foreach(var id in people)cells.Add(new(new(2027,1,day),I(id),type.Id,s.Tracks.Single(t=>t.QueueShiftTypeId==type.Id).Id,CellState.Shift,CellOrigin.Manual));
        var ctx=new EvaluationContext("2027-01",s,new HashSet<DateOnly>(),DayResolver.ResolveMonth("2027-01",s),m.Positions,[],[],DutySetter.Domain.Metrics.FairnessGroupBuilder.Build(s,"2027-01"));var evaluated=RosterEvaluator.Evaluate(new RosterView(cells),ctx);Assert.DoesNotContain(evaluated.Violations,v=>v.Severity==Severity.Required);Assert.Equal(217,cells.Count);Assert.Equal(186,SharedSeats.Group(cells,s).Count);Assert.Equal(31,cells.Count(c=>c.WorkerId==I("F")));Assert.Equal(31,cells.Count(c=>c.WorkerId==I("G")));
    }    private static DragEventArgs Drag(FrameworkElement target,string id,RoutedEvent routed,Point point){var ctor=typeof(DragEventArgs).GetConstructors(BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public).Single(c=>c.GetParameters().Length==5);var e=(DragEventArgs)ctor.Invoke([new DataObject("DutySetter.Worker",id),DragDropKeyStates.LeftMouseButton,DragDropEffects.Move,target,point]);e.RoutedEvent=routed;e.Handled=true;e.Effects=DragDropEffects.None;return e;}
    [Theory][InlineData("name")][InlineData("date")][InlineData("badge")]
    public Task DropAcrossInputControlsWinsEvenWhenChildHandledEvent(string area)=>UiThread.Run(async()=>{
        var m=UsabilityFeedbackTests.Setup();var w=await Window(m.Settings,m.Positions);w.Show();try{w.Navigate("Workers");w.UpdateLayout();FrameworkElement target=area switch {"name"=>UiThread.Find<TextBox>(w,"WorkerName_"+I("C")),"date"=>UiThread.Find<TextBox>(UiThread.Find<DateInput>(w,"EmploymentStart_"+I("C")),"DateText"),_=>UiThread.Find<Button>(w,"AddRelation_"+I("C"))};Assert.True(target.AllowDrop);var point=new Point(5,target.ActualHeight-1);var over=Drag(target,I("A"),DragDrop.DragOverEvent,point);target.RaiseEvent(over);Assert.Equal(DragDropEffects.Move,over.Effects);target.RaiseEvent(Drag(target,I("A"),DragDrop.DropEvent,point));Assert.True(await w.Session.SaveAsync());Assert.Equal(new[]{I("B"),I("C"),I("A"),I("D")},w.Session.Current.Workers.OrderBy(p=>p.DisplayOrder).Select(p=>p.Id));}finally{w.Close();}
    });
    [Theory]
    [InlineData("A","D",false,"BACDE","BADE",true)]
    [InlineData("E","B",true,"ABCED","ABED",true)]
    [InlineData("A","D",true,"BCDAE","BDAE",true)]
    [InlineData("D","B",true,"ABCDE","ABDE",false)]
    public Task DropBetweenVisibleRowsPreservesHiddenPositionsWhenPossible(
        string source,string target,bool after,string storedOrder,string visibleOrder,bool moves) => UiThread.Run(async () =>
    {
        var today=DateOnly.FromDateTime(DateTime.Today);
        var initial=Own();
        var employees=initial.Workers.Select(worker=>worker with
        {
            Name="가상"+worker.Name,
            EmploymentEnd=worker.Id==I("C")?today.AddDays(-1):null
        }).ToArray();
        var w=await Window(initial with {Workers=employees},OwnPositions);w.Show();
        try
        {
            w.Navigate("Workers");
            var filter=UiThread.Find<CheckBox>(w,"HideRetiredWorkers");
            filter.IsChecked=true;
            for(int i=0;i<100&&!filter.IsEnabled;i++)await Task.Delay(10);
            Assert.True(w.Session.HideRetiredWorkers);
            await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
            w.UpdateLayout();
            var field=UiThread.Find<TextBox>(w,"WorkerName_"+I(target));
            var row=Assert.IsType<Grid>(field.Parent);
            var point=row.TranslatePoint(new Point(field.TranslatePoint(new Point(6,0),row).X,row.ActualHeight*(after ? .7 : .3)),field);
            var over=Drag(field,I(source),DragDrop.DragOverEvent,point);
            var drop=Drag(field,I(source),DragDrop.DropEvent,point);
            field.RaiseEvent(over);
            var indicator=UiThread.Find<Border>(w,"DropLine_"+I(target));
            Assert.Equal(moves?Visibility.Visible:Visibility.Collapsed,indicator.Visibility);
            if(moves)Assert.Equal(after?VerticalAlignment.Bottom:VerticalAlignment.Top,indicator.VerticalAlignment);
            field.RaiseEvent(drop);
            Assert.Equal(moves?DragDropEffects.Move:DragDropEffects.None,over.Effects);
            Assert.Equal(over.Effects,drop.Effects);
            Assert.Equal(moves,w.Session.Dirty);
            Assert.Equal(new[]{"1","2","3","4"},visibleOrder.Select(worker=>UiThread.Find<TextBlock>(w,"WorkerOrder_"+I(worker.ToString())).Text));
            Assert.True(await w.Session.SaveAsync(),w.Session.Message);
            var reloaded=new SettingsViewModel(w.Session.Root);await reloaded.LoadAsync();
            var expected=storedOrder.Select(worker=>I(worker.ToString())).ToArray();
            Assert.Equal(expected,reloaded.Current.Workers.OrderBy(worker=>worker.DisplayOrder).Select(worker=>worker.Id));
            Assert.All(reloaded.Current.Tracks,track=>Assert.Equal(expected,track.QueueWorkerIds));
            Assert.Equal(I("A"),reloaded.Positions.QueueNext[I("week")]);
            Assert.Equal(I("D"),reloaded.Positions.QueueNext[I("sat")]);
        }
        finally{w.Close();}
    });

    [Fact]
    public Task DropOnTemporarilyRevealedRetireeUsesItsActualVisibleRow() => UiThread.Run(async () =>
    {
        var today=DateOnly.FromDateTime(DateTime.Today);
        var original=Own();
        var workers=original.Workers.Select(worker=>worker with
        {
            Name="가상"+worker.Name,
            EmploymentEnd=worker.Id==I("C")?today.AddDays(-1):null
        }).ToArray();
        var w=await Window(original with {Workers=workers},OwnPositions);w.Show();
        try
        {
            w.Navigate("Workers");w.UpdateLayout();
            var viewport=UiThread.Find<ScrollViewer>(w,"WorkersScroll");
            var middle=UiThread.Find<TextBox>(w,"WorkerName_"+I("C"));
            var row=Assert.IsType<Grid>(middle.Parent);
            var erroneousStart=UiThread.Find<DateInput>(w,"EmploymentStart_"+I("C"));
            erroneousStart.Text=today.ToString("yyyy-MM-dd");
            var filter=UiThread.Find<CheckBox>(w,"HideRetiredWorkers");
            filter.IsChecked=true;
            for(int i=0;i<100&&!filter.IsEnabled;i++)await Task.Delay(10);
            Assert.True(w.Session.HideRetiredWorkers);
            Assert.False(await w.Session.SaveAsync());
            await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
            w.UpdateLayout();
            Assert.True(row.IsVisible);
            Assert.Equal("3",UiThread.Find<TextBlock>(w,"WorkerOrder_"+I("C")).Text);
            var handle=UiThread.Find<Button>(w,"DragWorker_"+I("D"));
            var source=handle.TranslatePoint(new Point(handle.ActualWidth/2,handle.ActualHeight/2),viewport);
            var rowPoint=new Point(middle.TranslatePoint(new Point(middle.ActualWidth/2,0),row).X,row.ActualHeight*.4);
            var target=row.TranslatePoint(rowPoint,viewport);
            Assert.True(source.Y>target.Y);
            Assert.InRange(target.Y,0,viewport.ActualHeight);
            var input=Assert.IsAssignableFrom<FrameworkElement>(viewport.InputHitTest(target));
            var inputPoint=viewport.TranslatePoint(target,input);
            var over=Drag(input,I("D"),DragDrop.DragOverEvent,inputPoint);
            Assert.InRange(over.GetPosition(row).Y,row.ActualHeight*.4-.01,row.ActualHeight*.4+.01);
            var expected=new[]{I("A"),I("B"),I("D"),I("C"),I("E")};
            var originalBytes=await File.ReadAllBytesAsync(Path.Combine(w.Session.Root,"configuration.json"));
            input.RaiseEvent(over);
            Assert.Equal(Visibility.Visible,UiThread.Find<Border>(w,"DropLine_"+I("C")).Visibility);
            Assert.Equal(Visibility.Collapsed,UiThread.Find<Border>(w,"DropLine_"+I("E")).Visibility);
            var drop=Drag(input,I("D"),DragDrop.DropEvent,inputPoint);
            input.RaiseEvent(drop);

            Assert.Equal(DragDropEffects.Move,over.Effects);
            Assert.Equal(DragDropEffects.Move,drop.Effects);
            Assert.Equal(new[]{"1","2","3","4","5"},expected.Select(id=>UiThread.Find<TextBlock>(w,"WorkerOrder_"+id).Text));
            Assert.Equal(originalBytes,await File.ReadAllBytesAsync(Path.Combine(w.Session.Root,"configuration.json")));

            erroneousStart.Text=today.AddDays(-2).ToString("yyyy-MM-dd");
            Assert.True(await w.Session.SaveAsync(),w.Session.Message);
            var reloaded=new SettingsViewModel(w.Session.Root);await reloaded.LoadAsync();
            Assert.True(reloaded.HideRetiredWorkers);
            Assert.Equal(expected,reloaded.Current.Workers.OrderBy(worker=>worker.DisplayOrder).Select(worker=>worker.Id));
            Assert.All(reloaded.Current.Tracks,track=>Assert.Equal(expected,track.QueueWorkerIds));
            Assert.Equal(I("A"),reloaded.Positions.QueueNext[I("week")]);
            Assert.Equal(I("D"),reloaded.Positions.QueueNext[I("sat")]);
        }
        finally{w.Close();}
    });

    [Theory][InlineData(false)][InlineData(true)] public Task DragAtViewportEdgeScrollsWithoutFurtherMouseMotion(bool top)=>UiThread.Run(async()=>{
        var m=UsabilityFeedbackTests.Setup(30);var w=await Window(m.Settings,m.Positions);w.Show();try{w.Navigate("Workers");w.UpdateLayout();var scroll=UiThread.Find<ScrollViewer>(w,"WorkersScroll");if(top)scroll.ScrollToEnd();w.UpdateLayout();double before=scroll.VerticalOffset;var e=Drag(scroll,I("A"),DragDrop.DragOverEvent,new Point(10,top?1:scroll.ActualHeight-1));scroll.RaiseEvent(e);await Task.Delay(350);Assert.True(top?scroll.VerticalOffset<before:scroll.VerticalOffset>before); }finally{w.Close();}
    });
    [Fact] public Task BadgeIsOnlyEditorAndUsesSoloTogetherRadios()=>UiThread.Run(async()=>{
        var m=UsabilityFeedbackTests.Setup();var w=await Window(m.Settings,m.Positions);try{w.Navigate("Workers");Assert.Equal("단독 근무",UiThread.Find<Button>(w,"AddRelation_"+I("A")).Content);UiThread.Click(w,"AddRelation_"+I("A"));Assert.Throws<KeyNotFoundException>(()=>UiThread.Find<ComboBox>(w,"RelationKind"));Assert.True(UiThread.Find<RadioButton>(w,"RelationSolo").IsChecked);Assert.Equal(Visibility.Collapsed,UiThread.Find<WrapPanel>(w,"RelationFields").Visibility);UiThread.Find<RadioButton>(w,"RelationTogether").IsChecked=true;Assert.Equal(Visibility.Visible,UiThread.Find<WrapPanel>(w,"RelationFields").Visibility);UiThread.Find<ComboBox>(w,"RelationPartner").SelectedValue=I("B");UiThread.Click(w,"SaveRelation");Assert.True(await w.Session.SaveAsync());Assert.Equal("같이 · B",UiThread.Find<Button>(w,"AddRelation_"+I("A")).Content);UiThread.Click(w,"AddRelation_"+I("A"));UiThread.Find<RadioButton>(w,"RelationSolo").IsChecked=true;UiThread.Click(w,"SaveRelation");Assert.True(await w.Session.SaveAsync());Assert.DoesNotContain(w.Session.Current.Rules,r=>r.Kind==RuleKind.WorkRelation);}finally{if(AppModal.IsOpen(w))UiThread.Click(w,"ModalCancel");w.Close();}
    });
    [Fact] public Task RulesAreInlineWithHoverOnlyHelpAndTruthfulNightExplanation()=>UiThread.Run(async()=>{
        var m=UsabilityFeedbackTests.Setup();var w=await Window(m.Settings,m.Positions);w.Show();try{w.Navigate("Shifts");w.UpdateLayout();await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);Assert.Throws<KeyNotFoundException>(()=>UiThread.Find<Button>(w,"OpenRules"));Assert.Throws<KeyNotFoundException>(()=>UiThread.Find<Button>(w,"GoRoster"));var help=UiThread.Find<Button>(w,"HelpNightRest");Assert.Equal(14,help.Width);var tip=UiThread.Find<Popup>(w,"HelpNightRest_Popup");UiThread.Click(w,"HelpNightRest");Assert.False(tip.IsOpen);help.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,0){RoutedEvent=Mouse.MouseEnterEvent});await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);Assert.True(tip.IsOpen);var text=Assert.IsType<TextBlock>(Assert.IsType<Border>(tip.Child).Child).Text;Assert.Contains("화·수",text);Assert.Contains("목요일",text);help.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice,0){RoutedEvent=Mouse.MouseLeaveEvent});Assert.False(tip.IsOpen);}finally{w.Close();}
    });
    [Theory][InlineData(false,false)][InlineData(true,false)][InlineData(false,true)][InlineData(true,true)]
    public Task StoredStartCIsUsedInBothModesWhenNoMatchingPreviousQueue(bool auto,bool previous)=>UiThread.Run(async()=>{
        var m=UsabilityFeedbackTests.Setup();var settings=m.Settings with {Mode=auto?ScheduleMode.Fairness:ScheduleMode.Sequential};var p=m.Positions with {QueueNext=m.Settings.Tracks.ToDictionary(t=>t.Id,_=>I("C"))};var w=await Window(previous?Own():settings,previous?OwnPositions:p);try{if(previous){await Create(w.Roster,OwnPositions);Assert.True(await w.Roster.ConfirmAsync());Assert.True(w.Session.Change(settings,p));Assert.True(await w.Session.SaveAsync());}Assert.True(await w.Roster.OpenMonthAsync("2027-01"));Assert.All(settings.Tracks,t=>Assert.Equal(I("C"),w.Roster.Positions!.QueueNext[t.Id]));Assert.True(w.Roster.AcceptPositions(w.Roster.Positions!));Assert.True(await w.Roster.GenerateAsync());Assert.Equal(I("C"),Assert.Single(w.Roster.Draft!.Cells,c=>c.Date==new DateOnly(2027,1,1)&&c.State==CellState.Shift).WorkerId);}finally{w.Close();}
    });
    [Theory][InlineData(false)][InlineData(true)] public Task SharedSeatReorderPreservesDebtDatesFifoAndNextPerson(bool tiedSharedDebt)=>UiThread.Run(async()=>{
        var s=Shared();var t=s.Tracks[0];var debt=tiedSharedDebt?new[]{new DeferredTurn(I("C"),D(1),0),new DeferredTurn(I("B"),D(1),1)}:new[]{new DeferredTurn(I("D"),new(2026,11,30),3),new DeferredTurn(I("B"),D(1),1)};var p=EmptyPositions with {QueueNext=new Dictionary<string,string>{{t.Id,I("C")}},QueueDeferred=new Dictionary<string,IReadOnlyList<DeferredTurn>>{{t.Id,debt}}};var w=await Window(s,p);try{w.Navigate("Workers");var page=(SimpleWorkersPage)((ContentControl)w.FindName("PageHost")).Content;page.MoveWorker(I("A"),I("C"),true);Assert.True(await w.Session.SaveAsync());var reload=new SettingsViewModel(w.Session.Root);await reload.LoadAsync();Assert.Equal(new[]{I("B"),I("C"),I("A"),I("D")},reload.Current.Tracks[0].QueueWorkerIds);Assert.Equal(I("C"),reload.Positions.QueueNext[t.Id]);Assert.Equal(debt,reload.Positions.QueueDeferred[t.Id]);var r=SimpleGenerationPolicy.Generate(new("2027-01",reload.Current,reload.Positions,Seed:42),null,default);Assert.NotNull(r.Draft);string Names(int d)=>string.Join(",",r.Draft.Cells.Where(c=>c.Date==new DateOnly(2027,1,d)&&c.State==CellState.Shift).Select(c=>reload.Current.Workers.Single(w=>w.Id==c.WorkerId).Name).Order(StringComparer.Ordinal));Assert.Equal(tiedSharedDebt?"A,C":"D",Names(1));Assert.Equal("B",Names(2));Assert.Equal("A,C",Names(3));Assert.Equal("D",Names(4));}finally{w.Close();}
    });
    [Theory][InlineData(false)][InlineData(true)] public Task RecoveryUsesPlainLanguageAndOnlyShowsMissedTurnsWhenPresent(bool debt)=>UiThread.Run(async()=>{
        var s=Shared();if(debt)s=s with {Workers=s.Workers.Select(w=>w.Id==I("B")?w with {UnavailableDates=Enumerable.Range(1,31).Select(D).ToArray()}:w).ToArray()};var t=s.Tracks[0];var p=EmptyPositions with {QueueNext=new Dictionary<string,string>{{t.Id,I("A")}}};var w=await Window(s,p);try{await Create(w.Roster,p);Assert.True(await w.Roster.ConfirmAsync());var store=new JsonStore(w.Session.Root);var saved=(await store.LoadAsync<ConfirmedRoster>("confirmed/2026-12.json")).Value!;await store.SaveAsync("confirmed/2026-12.json",saved with {EndPositions=saved.EndPositions with {QueueDeferred=new Dictionary<string,IReadOnlyList<DeferredTurn>>()}});Assert.True(await w.Roster.OpenMonthAsync("2027-01"));w.Navigate("Roster");await ((SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content).Ready;string text=UiThread.Find<TextBlock>(w,"RecoverySummary").Text;Assert.DoesNotContain("보류",text);Assert.DoesNotContain("평일·토요일·휴일",text);Assert.Contains("당직 · B부터",text);if(debt)Assert.Contains("지난달 빠진 차례 1건: B (2026-12-02, 휴가·근무 불가) — 근무할 수 있는 날 먼저 배정합니다.",text);else Assert.DoesNotContain("빠진 차례",text);}finally{w.Close();}
    });
}
