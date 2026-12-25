using System.Windows.Controls;
using DutySetter.App.Simple;
using DutySetter.App.ViewModels;
using DutySetter.Engine;
using DutySetter.Storage;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class V2FourthRecheckFlowTests
{
    [Theory]
    [InlineData(false,false,true)]
    [InlineData(false,true,true)]
    [InlineData(true,false,true)]
    [InlineData(true,true,true)]
    [InlineData(false,false,false)]
    [InlineData(false,true,false)]
    [InlineData(true,false,false)]
    [InlineData(true,true,false)]
    public Task ManualMonthEndSeatCarriesOnlyTurnsThatWereActuallyTaken(bool automatic,bool shared,bool blank) => UiThread.Run(async () =>
    {
        var (s,p)=SimpleSettingsMapper.Write(Basic(4),EmptyPositions,
            Enum.GetValues<SimpleDay>().Select(day=>SimpleSettingsMapper.Preset(day,ShiftPreset.Duty)).ToArray(),
            new(false,automatic,false),automatic,ScheduleGrouping.AllTogether);
        var track=Assert.Single(s.Tracks) with {LeaveTurnPolicy=LeaveTurnPolicy.ReturnFirst};
        var jan5=new DateOnly(2027,1,5);
        s=s with
        {
            Tracks=[track],
            Workers=s.Workers.Select(w=>w.Id==I(blank?"D":"A")?w with
                {AvailableDays=[DayOfWeek.Tuesday,DayOfWeek.Wednesday,DayOfWeek.Friday]}:w).ToArray(),
            DayClasses=s.DayClasses.Select(day=>day with {Working=false}).ToArray(),
            DateExceptions=new[]{D(31),jan5,jan5.AddDays(1)}.Select(date=>new DateException(date,DateExceptionKind.Work,[track.Id],[])).ToArray()
        };
        if(shared)s=s with {Rules=[..s.Rules,Rule(RuleKind.WorkRelation,
            new WorkRelationParams(RelationKind.Together,I("A"),I("B"),null,null){SharedSlot=true},Severity.Required)]};
        var window=await Window(s,p);
        window.Roster.Confirm=_=>true;
        window.Show();
        try
        {
            await Create(window.Roster,p);
            window.Navigate("Roster");
            var page=Assert.IsType<SimpleRosterPage>(((ContentControl)window.FindName("PageHost")).Content);
            await page.Ready;
            string before=blank?"A":shared?"C":"B";
            UiThread.Click(window,$"2026-12-31_{I(before)}_{track.QueueShiftTypeId}");
            if(blank)UiThread.Click(window,"RemoveCell");
            else
            {
                UiThread.Find<ComboBox>(window,"EditWorker").SelectedValue=I("A");
                UiThread.Click(window,"ApplyCell");
            }
            await page.LastOperation;
            Assert.True(await window.Roster.ConfirmAsync(),window.Roster.Message);
            var december=window.Roster.Confirmed!;
            string next=blank?"A":shared?"C":"B";
            Assert.Empty(december.EndPositions.QueueDeferred[track.Id]);
            Assert.Equal(I(next),december.EndPositions.QueueNext[track.Id]);
            Assert.DoesNotContain(december.TurnEvents,e=>e.Kind==TurnEventKind.Deferred);
            if(blank)
            {
                var cell=Assert.Single(december.Cells);
                Assert.Equal((CellState.Unfilled,CellOrigin.Manual),(cell.State,cell.Origin));
            }
            else
            {
                Assert.Equal(shared?new[]{I("A"),I("B")}.Order():new[]{I("A")}.Order(),december.Cells.Select(c=>c.WorkerId).Order());
                Assert.Contains(december.RetainedViolations,v=>v.Dates.Contains(D(31))&&v.WorkerIds.Contains(I("A")));
            }
            var session=new SettingsViewModel(window.Session.Root);await session.LoadAsync();
            var january=new RosterViewModel(session){Confirm=_=>true,GenerateOperation=SimpleGenerationPolicy.Generate};
            Assert.True(await january.OpenMonthAsync("2027-01"));
            Assert.Equal(I(next),january.Positions!.QueueNext[track.Id]);
            Assert.Empty(january.Positions.QueueDeferred[track.Id]);
            Assert.True(january.AcceptPositions(january.Positions));
            Assert.True(await january.GenerateAsync(),january.Message);
            Assert.Equal(I(next),Assert.Single(january.Draft!.Cells,c=>c.Date==jan5&&c.WorkerId==I(next)).WorkerId);
            Assert.DoesNotContain(january.Draft.Cells,c=>c.FulfillsDeferredTurn);
            if(!automatic)
                Assert.Equal(blank?(shared?"AB/C":"A/B"):(shared?"C/D":"B/C"),string.Join("/",january.Draft.Cells
                    .GroupBy(c=>c.Date).OrderBy(group=>group.Key).Select(group=>string.Concat(group
                        .Select(c=>s.Workers.Single(w=>w.Id==c.WorkerId).Name).Order()))));
        }
        finally{window.Close();}
    });

    [Theory]
    [InlineData(false,false)]
    [InlineData(true,false)]
    [InlineData(false,true)]
    public Task OlderAutomaticRosterRequiresAgreementBeforeChangingItsSavedTurn(bool useProposal,bool conditionsChanged) => UiThread.Run(async () =>
    {
        var saved=OwnPositions with {QueueNext=new Dictionary<string,string>{{I("week"),I("E")},{I("sat"),I("B")}}};
        var s=Own() with {Mode=ScheduleMode.Fairness,Fairness=new(new(true,1),new(true,1),new(true,1),new(true,480)),
            Rules=[Rule(RuleKind.Fairness)]};
        // Version-one format: the opening and saved pointers are identical.
        // The 26 cells end with C on December 31 and D on December 26.
        int[] weekdays=[1,2,3,4,7,8,9,10,11,14,15,16,17,18,21,22,23,24,28,29,30,31];
        var cells=weekdays.Zip("ABCDEABCDEABCDEABCDEBC",(day,name)=>Cell(day,name.ToString(),"weekday","week"))
            .Concat(new[]{5,12,19,26}.Zip("ABCD",(day,name)=>Cell(day,name.ToString(),"saturday","sat"))).ToArray();
        Assert.Equal(26,cells.Length);
        var original=Confirm(s,new RosterView(cells)) with
        {
            Snapshot=new RosterSnapshot(s,saved,[],42,new([],[])),
            EndPositions=saved
        };
        var window=await Window(s,saved);window.Roster.Confirm=_=>true;window.Show();
        const string path="confirmed/2026-12.json";
        try
        {
            var store=new JsonStore(window.Session.Root);
            await store.SaveAsync(path,original);
            var rawPath=Path.Combine(window.Session.Root,path);
            var raw=await File.ReadAllBytesAsync(rawPath);
            if(conditionsChanged)
            {
                window.Roster.SelectInitialPositions=null;
                Assert.True(window.Session.Change(window.Session.Current with {Workers=window.Session.Current.Workers
                    .Select(w=>w.Id==I("C")?w with {EmploymentEnd=new DateOnly(2027,1,28)}:w).ToArray()}));
                Assert.True(await window.Session.SaveAsync());
            }
            Assert.True(await window.Roster.OpenMonthAsync("2027-01"));
            window.Navigate("Roster");
            var page=Assert.IsType<SimpleRosterPage>(((ContentControl)window.FindName("PageHost")).Content);
            await page.Ready;
            Assert.True(window.Roster.Recovery!.NeedsConfirmation);
            Assert.False(window.Roster.PositionsConfirmed);
            Assert.Equal(I("E"),window.Roster.Positions!.QueueNext[I("week")]);
            Assert.Equal(I("B"),window.Roster.Positions.QueueNext[I("sat")]);
            Assert.False(await window.Roster.GenerateAsync());

            UiThread.Click(window,"GenerateRoster");await MonthlyQueueUiTests.WaitForDialog(window,page);
            var prefix=conditionsChanged?"Initial":"Recovery";
            var week=UiThread.Find<ComboBox>(window,prefix+"Next_"+I("week"));
            var saturday=UiThread.Find<ComboBox>(window,prefix+"Next_"+I("sat"));
            Assert.Equal(I(conditionsChanged?"A":"E"),week.SelectedValue);
            Assert.Equal(I(conditionsChanged?"A":"B"),saturday.SelectedValue);
            var recommended=conditionsChanged?" · 조건 변경 후 권장 A":"";
            Assert.Equal("저장한 차례 E · 재계산 제안 D"+recommended,UiThread.Find<TextBlock>(window,"RecoveryCarryDetail_"+I("week")).Text);
            Assert.Equal("저장한 차례 B · 재계산 제안 E"+recommended,UiThread.Find<TextBlock>(window,"RecoveryCarryDetail_"+I("sat")).Text);
            UiThread.Click(window,"ModalCancel");await page.LastOperation;
            Assert.Null(window.Roster.Draft);
            Assert.False(window.Roster.PositionsConfirmed);

            UiThread.Click(window,"GenerateRoster");await MonthlyQueueUiTests.WaitForDialog(window,page);
            if(useProposal)
            {
                UiThread.Click(window,"UseCarryProposal_"+I("week"));
                UiThread.Click(window,"UseCarryProposal_"+I("sat"));
            }
            UiThread.Click(window,conditionsChanged?"SaveInitialPositions":"SaveRecoveryPositions");await page.LastOperation;
            var january=Assert.IsType<DraftRoster>(window.Roster.Draft);
            Assert.Equal(I(conditionsChanged?"A":useProposal?"E":"B"),Assert.Single(january.Cells,c=>c.Date==new DateOnly(2027,1,2)).WorkerId);
            Assert.Equal(I(conditionsChanged?"A":useProposal?"D":"E"),Assert.Single(january.Cells,c=>c.Date==new DateOnly(2027,1,4)).WorkerId);
            Assert.Equal(raw,await File.ReadAllBytesAsync(rawPath));
        }
        finally{if(AppModal.IsOpen(window))UiThread.Click(window,"ModalCancel");window.Close();}
    });
}
