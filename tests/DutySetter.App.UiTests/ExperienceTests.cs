using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using DutySetter.App.Simple;
using DutySetter.Engine;
using DutySetter.Engine.Ports;
using static DutySetter.App.UiTests.Step5Fixtures;
namespace DutySetter.App.UiTests;
public class ExperienceTests
{
    [Fact] public Task OtherConfirmationsUseTheSameAppModal()=>UiThread.Run(async()=>{
        var w=await Window();w.Show();w.UseAppDialogs();try{_ = w.Dispatcher.BeginInvoke(()=>{Assert.Equal("계속 진행할까요?",UiThread.Find<TextBlock>(w,"ModalTitle").Text);UiThread.Click(w,"ModalCancel");});Assert.False(w.ConfirmUnsavedChanges("다시 만들면 수동 수정도 전체 교체합니다."));_ = w.Dispatcher.BeginInvoke(()=>UiThread.Click(w,"ModalConfirm"));Assert.True(w.ConfirmUnsavedChanges("확정할까요?"));}finally{w.ConfirmUnsavedChanges=_=>true;w.Close();}
    });
    [Theory][InlineData("A")][InlineData("B")]
    public void EitherPartnersNightRestBlocksWholeSeat(string previousNightWorker)
    {
        var m=SimpleSettingsMapper.Write(Basic(2),EmptyPositions,[SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Three)],new(true,false,false));
        string day="51a00000-0000-0000-0000-000000000000",night="51a00002-0000-0000-0000-000000000000";
        var s=m.Settings with {Rules=m.Settings.Rules.Append(Rule(RuleKind.WorkRelation,Pair(from:2,to:2),Severity.Required)).ToArray(),DateExceptions=Enumerable.Range(1,31).Select(i=>i==1?new DateException(D(1),DateExceptionKind.Work,[night],[new(night,night,1)]):i==2?new DateException(D(2),DateExceptionKind.Work,[day],[new(day,day,1)]):new DateException(D(i),DateExceptionKind.Off,[],[])).ToArray()};
        var p=m.Positions with {QueueNext=m.Positions.QueueNext.ToDictionary(x=>x.Key,x=>x.Key==night?I(previousNightWorker):I("A"))};var result=SimpleGenerationPolicy.Generate(new("2026-12",s,p,Seed:42),null,default);Assert.NotNull(result.Draft);
        Assert.Equal(I(previousNightWorker),Assert.Single(result.Draft.Cells,c=>c.Date==D(1)&&c.State==CellState.Shift).WorkerId);
        Assert.DoesNotContain(result.Draft.Cells,c=>c.Date==D(2)&&c.State==CellState.Shift);Assert.Single(result.Draft.Cells,c=>c.Date==D(2)&&c.State==CellState.Unfilled);
    }
    [Fact] public void BothPartnersObeyTwoShiftsDailyMaximum()
    {
        var m=SimpleSettingsMapper.Write(Basic(2),EmptyPositions,[SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Three)],new(false,false,false));
        var s=m.Settings with {AllowMultipleShiftsPerDay=true,MaxShiftsPerDay=2,Rules=m.Settings.Rules.Append(Rule(RuleKind.WorkRelation,Pair(),Severity.Required)).ToArray()};var r=SimpleGenerationPolicy.Generate(new("2026-12",s,m.Positions,Seed:42),null,default);Assert.NotNull(r.Draft);
        Assert.Equal(2,r.Draft.Cells.Count(c=>c.Date==D(1)&&c.WorkerId==I("A")&&c.State==CellState.Shift));Assert.Equal(2,r.Draft.Cells.Count(c=>c.Date==D(1)&&c.WorkerId==I("B")&&c.State==CellState.Shift));Assert.Equal(1,r.Draft.Cells.Count(c=>c.Date==D(1)&&c.State==CellState.Unfilled));Assert.DoesNotContain(r.Evaluation!.Violations,v=>v.RuleId=="MAX_SHIFTS_PER_DAY");
    }
    [Fact] public Task CalendarPopupMovesMonthsMarksTodayAndClears()=>UiThread.Run(async()=>{
        var w=await Window();w.Show();try{w.Navigate("Workers");var input=UiThread.Find<DateInput>(w,"EmploymentStart_"+I("A"));input.TodayProvider=()=>D(16).ToDateTime(TimeOnly.MinValue);input.SelectedDate=D(1).ToDateTime(TimeOnly.MinValue);input.IsCalendarOpen=true;await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
            Assert.Equal("2026년 12월",UiThread.Find<TextBlock>(input.CalendarCard,"DateMonth").Text);Assert.Equal(new Thickness(1),UiThread.Find<Button>(input.CalendarCard,"DateDay_2026-12-16").BorderThickness);UiThread.Click(input.CalendarCard,"DateNextMonth");Assert.Equal("2027년 1월",UiThread.Find<TextBlock>(input.CalendarCard,"DateMonth").Text);UiThread.Click(input.CalendarCard,"DatePreviousMonth");UiThread.Click(input.CalendarCard,"DateToday");Assert.Equal("2026-12-16",input.Text);input.IsCalendarOpen=true;UiThread.Click(input.CalendarCard,"DateClear");Assert.Null(input.SelectedDate);Assert.Equal("",input.Text);
        }finally{w.Close();}
    });
    [Fact] public Task InvalidTypedDateCannotSaveOrNavigateAndDiscardKeepsSavedFile()=>UiThread.Run(async()=>{
        var w=await Window();w.Show();try{w.UseAppDialogs();w.Navigate("Workers");var before=await File.ReadAllBytesAsync(Path.Combine(w.Session.Root,"configuration.json"));UiThread.Find<DateInput>(w,"EmploymentEnd_"+I("A")).Text="2026-02-30";w.Navigate("Holidays");UiThread.Click(w,"ModalSave");await w.LastNavigation;Assert.IsType<SimpleWorkersPage>(((ContentControl)w.FindName("PageHost")).Content);Assert.True(w.Session.Dirty);Assert.Equal(before,await File.ReadAllBytesAsync(Path.Combine(w.Session.Root,"configuration.json")));
            w.Navigate("Holidays");UiThread.Click(w,"ModalDiscard");await w.LastNavigation;Assert.False(w.Session.Dirty);Assert.Equal(before,await File.ReadAllBytesAsync(Path.Combine(w.Session.Root,"configuration.json")));
        }finally{w.ConfirmUnsavedChanges=_=>true;w.Close();}
    });
    [Fact] public Task LegacySeparateHiddenAndSoloHasNoPartnerAndPreservesLegacyRule()=>UiThread.Run(async()=>{
        var legacy=Rule(RuleKind.WorkRelation,new WorkRelationParams(RelationKind.Separate,I("C"),I("D"),D(1),D(31)),Severity.Required,id:"legacy-separate");var w=await Window(Own() with {Rules=[legacy]});try{w.Navigate("Workers");Assert.Throws<KeyNotFoundException>(()=>UiThread.Find<Button>(w,"RemoveRelation_"+I("C")+"_legacy-separate"));UiThread.Click(w,"AddRelation_"+I("A"));Assert.True(UiThread.Find<RadioButton>(w,"RelationSolo").IsChecked);UiThread.Find<RadioButton>(w,"RelationTogether").IsChecked=true;UiThread.Find<ComboBox>(w,"RelationPartner").SelectedValue=I("B");UiThread.Click(w,"SaveRelation");Assert.True(await w.Session.SaveAsync(),w.Session.Message);Assert.Contains(w.Session.Current.Rules,r=>r.Params is WorkRelationParams {SharedSlot:true});w.Navigate("Workers");UiThread.Click(w,"AddRelation_"+I("A"));UiThread.Find<RadioButton>(w,"RelationSolo").IsChecked=true;UiThread.Click(w,"SaveRelation");Assert.True(await w.Session.SaveAsync());var reload=new DutySetter.App.ViewModels.SettingsViewModel(w.Session.Root);await reload.LoadAsync();Assert.Equal(JsonSerializer.Serialize(legacy),JsonSerializer.Serialize(Assert.Single(reload.Current.Rules,r=>r.Kind==RuleKind.WorkRelation)));
        }finally{w.Close();}
    });
    [Fact] public Task PairOneUiCellCountsAndOutputPersistAndEditTogether()=>UiThread.Run(async()=>{
        var m=PairSettings();var s=m.Settings with {Rules=m.Settings.Rules.Append(Rule(RuleKind.WorkRelation,Pair(),Severity.Required)).ToArray()};var w=await Window(s,m.Positions);try{await Create(w.Roster,m.Positions);w.Navigate("Roster");var page=(SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content;await page.Ready;
            var first=w.Roster.Draft!.Cells.Single(c=>c.Date==D(1)&&c.WorkerId==I("A"));var button=UiThread.Find<Button>(w,$"2026-12-01_{I("A")}_{first.ShiftTypeId}");Assert.EndsWith(" — A·B",System.Windows.Automation.AutomationProperties.GetName(button));Assert.Throws<KeyNotFoundException>(()=>UiThread.Find<Button>(w,$"2026-12-01_{I("B")}_{first.ShiftTypeId}"));var model=DutySetter.Output.OutputModel.Create(w.Roster.Draft,false);var day=model.Days.Single(d=>d.Date==D(1));Assert.Equal("A·B",Assert.Single(day.Entries).WorkerName);Assert.Single(model.ForPerson(day,I("A")));Assert.Single(model.ForPerson(day,I("B")));Assert.True(await w.Roster.ConfirmAsync());var reload=new DutySetter.App.ViewModels.RosterViewModel(w.Session);Assert.True(await reload.OpenMonthAsync("2026-12"));Assert.True(((WorkRelationParams)Assert.Single(reload.Draft!.Snapshot.Settings.Rules,r=>r.Kind==RuleKind.WorkRelation).Params).SharedSlot);Assert.Equal(1,reload.Draft.Snapshot.Settings.SchemaVersion);Assert.True(await w.Roster.UnconfirmAsync());Assert.True(await w.Roster.EditAsync(first,first with {WorkerId=I("C"),Origin=CellOrigin.Manual}));Assert.Equal(I("C"),Assert.Single(w.Roster.Draft!.Cells,c=>c.Date==D(1)&&c.State==CellState.Shift).WorkerId);
        }finally{w.Close();}
    });
    internal static WorkRelationParams Pair(string a="A",string b="B",int from=1,int to=31)=>JsonSerializer.Deserialize<WorkRelationParams>("{\"Relation\":0,\"WorkerA\":\""+I(a)+"\",\"WorkerB\":\""+I(b)+"\",\"From\":\"2026-12-"+from.ToString("00")+"\",\"To\":\"2026-12-"+to.ToString("00")+"\",\"SharedSlot\":true}")!;
    internal static (Settings Settings,StartPositions Positions) PairSettings(bool auto=false)=>SimpleSettingsMapper.Write(Basic(4),EmptyPositions,[SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Duty)],new(false,false,false),auto);
    [Theory][InlineData("2026-12-01")][InlineData("20261201")]
    public Task DatesUseCustomEntryAndBothFixedFormats(string text)=>UiThread.Run(async()=>{
        var w=await Window();try{w.Navigate("Workers");var input=UiThread.Find<Control>(w,"EmploymentStart_"+I("A"));Assert.IsNotType<DatePicker>(input);UiThread.Find<TextBox>(input,"DateText").Text=text;Assert.True(await w.Session.SaveAsync(),w.Session.Message);Assert.Equal(D(1),w.Session.Current.Workers.Single(p=>p.Id==I("A")).EmploymentStart);UiThread.Find<TextBox>(input,"DateText").Text="";Assert.True(await w.Session.SaveAsync());Assert.Null(w.Session.Current.Workers.Single(p=>p.Id==I("A")).EmploymentStart);}finally{w.Close();}
    });
    [Fact] public Task NavigationShowsAppModalWithCancelAndSave()=>UiThread.Run(async()=>{
        var w=await Window();w.Show();try{w.GetType().GetMethod("UseAppDialogs")?.Invoke(w,null);if(w.GetType().GetMethod("UseAppDialogs") is null)w.ConfirmUnsavedChanges=_=>false;
            w.Navigate("Workers");UiThread.Find<TextBox>(w,"WorkerName_"+I("A")).Text="가상근무자A";UiThread.Click(w,"NavHolidays");Assert.Equal("저장하지 않은 변경 내용",UiThread.Find<TextBlock>(w,"ModalTitle").Text);UiThread.Click(w,"ModalCancel");Assert.IsType<SimpleWorkersPage>(((ContentControl)w.FindName("PageHost")).Content);Assert.True(w.Session.Dirty);
            UiThread.Click(w,"NavHolidays");UiThread.Click(w,"ModalSave");await (w.GetType().GetProperty("LastNavigation")?.GetValue(w) as Task??Task.CompletedTask);Assert.IsType<SimpleHolidaysPage>(((ContentControl)w.FindName("PageHost")).Content);Assert.False(w.Session.Dirty);Assert.Equal("가상근무자A",w.Session.Current.Workers.Single(p=>p.Id==I("A")).Name);
        }finally{w.ConfirmUnsavedChanges=_=>true;w.Close();}
    });
    [Theory][InlineData(false)][InlineData(true)]
    public void PairFillsOneSeatAndConsumesBothQueueMembers(bool auto)
    {
        var m=PairSettings(auto);var s=m.Settings with {Rules=m.Settings.Rules.Append(Rule(RuleKind.WorkRelation,Pair(),Severity.Required)).ToArray()};
        var result=SimpleGenerationPolicy.Generate(new("2026-12",s,m.Positions,Seed:42),null,default);Assert.NotNull(result.Draft);
        string Names(int day)=>string.Join(",",result.Draft.Cells.Where(c=>c.Date==D(day)&&c.State==CellState.Shift).Select(c=>s.Workers.Single(w=>w.Id==c.WorkerId).Name).Order(StringComparer.Ordinal));
        Assert.Equal("A,B",Names(1));Assert.Equal("C",Names(2));Assert.Equal("D",Names(3));Assert.Equal("A,B",Names(4));Assert.DoesNotContain(result.Draft.Cells,c=>c.Date<=D(4)&&c.State==CellState.Unfilled);Assert.DoesNotContain(result.Evaluation!.Violations,v=>v.Kind==RuleKind.DailyStaffing);
        Assert.Equal(2,result.Draft.Cells.Count(c=>c.Date<=D(4)&&c.WorkerId==I("A")&&c.State==CellState.Shift));Assert.Equal(2,result.Draft.Cells.Count(c=>c.Date<=D(4)&&c.WorkerId==I("B")&&c.State==CellState.Shift));
    }
    [Fact] public void PairPeriodEndsAndLegacySeparateDataStaysUnchanged()
    {
        var m=PairSettings();var p=Pair(to:1);var s=m.Settings with {Rules=m.Settings.Rules.Append(Rule(RuleKind.WorkRelation,p,Severity.Required)).ToArray()};var result=SimpleGenerationPolicy.Generate(new("2026-12",s,m.Positions,Seed:42),null,default);Assert.NotNull(result.Draft);Assert.Equal(new[]{I("A"),I("B")}.Order(),result.Draft.Cells.Where(c=>c.Date==D(1)&&c.State==CellState.Shift).Select(c=>c.WorkerId!).Order());Assert.Single(result.Draft.Cells,c=>c.Date==D(4)&&c.State==CellState.Shift);
        var legacy=new WorkRelationParams(RelationKind.Separate,I("A"),I("B"),null,null);Assert.DoesNotContain("SharedSlot",JsonSerializer.Serialize(legacy));
    }
}



