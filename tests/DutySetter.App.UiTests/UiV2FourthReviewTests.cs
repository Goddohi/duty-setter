using System.Windows.Controls;
using DutySetter.App.Simple;
using DutySetter.App.ViewModels;
using DutySetter.Domain.Validation;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class UiV2FourthReviewTests
{
    [Fact]
    public Task CandidatesRequireAnActualShiftDayAndAnEligiblePartner() => UiThread.Run(async () =>
    {
        var settings=Named(Own());
        var workers=settings.Workers.ToArray();
        workers[1]=workers[1] with {EmploymentEnd=D(1)};
        workers[2]=workers[2] with {EmploymentEnd=new(2026,11,30)};
        workers[3]=workers[3] with {EmploymentStart=D(31)};
        settings=settings with {Workers=workers,Rules=settings.Rules.Append(
            Rule(RuleKind.WorkRelation,new WorkRelationParams(RelationKind.Together,I("C"),I("E"),null,null){SharedSlot=true},Severity.Required)).ToArray()};
        var start=EmptyPositions with {QueueNext=new Dictionary<string,string>{[I("week")]=I("D"),[I("sat")]=I("E")}};
        var window=await Window(settings,start);
        window.Roster.SelectInitialPositions=null;
        try
        {
            var page=await Open(window);
            UiThread.Click(window,"GenerateRoster");
            await MonthlyQueueUiTests.WaitForDialog(window,page);
            var weekday=UiThread.Find<ComboBox>(window,"InitialNext_"+I("week"));
            var saturday=UiThread.Find<ComboBox>(window,"InitialNext_"+I("sat"));
            Assert.Equal(new[]{"A","B","D"}.Select(I),Options(weekday,"Id"));
            Assert.Equal(new[]{I("A")},Options(saturday,"Id"));
            Assert.Equal(I("A"),weekday.SelectedValue);
            Assert.Equal(I("A"),saturday.SelectedValue);
            Assert.Contains("가상D · 12월 31일부터 · 첫 배정 가능 12월 31일",Options(weekday,"Name"));
            weekday.SelectedValue=I("D");
            Assert.Equal("가상D의 첫 배정 가능일은 12월 31일입니다. 첫 배정은 가상A부터 시작합니다.",
                UiThread.Find<TextBlock>(window,"InitialFirstAssignment_"+I("week")).Text);
            UiThread.Click(window,"SaveInitialPositions");
            await page.LastOperation;
            Assert.Equal(I("A"),Assert.Single(window.Roster.Draft!.Cells,cell=>cell.Date==D(1)).WorkerId);
            Assert.Equal(I("A"),Assert.Single(window.Roster.Draft.Cells,cell=>cell.Date==D(5)).WorkerId);
        }
        finally { if(AppModal.IsOpen(window))UiThread.Click(window,"ModalCancel");window.Close(); }
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ThisRunStartsAtTheDirectChoiceAndCarriesItsActualEnd(bool automatic) => UiThread.Run(async () =>
    {
        var mapped=QueueSettings();
        var opening=EmptyPositions with {QueueNext=new Dictionary<string,string>{[mapped.TrackId]=I("D")}};
        var window=await Window(mapped.Settings,opening);
        try
        {
            await Create(window.Roster,opening,"2026-11");
            Assert.True(await window.Roster.ConfirmAsync(),window.Roster.Message);
            Assert.Equal(I("E"),window.Roster.Confirmed!.EndPositions.QueueNext[mapped.TrackId]);
            if(automatic)
            {
                Assert.True(window.Session.Change(window.Session.Current with {Mode=ScheduleMode.Fairness,AdjustmentEnabled=true}));
                Assert.True(await window.Session.SaveAsync(),window.Session.Message);
            }
            string settingsPath=Path.Combine(window.Session.Root,"configuration.json");
            string novemberPath=Path.Combine(window.Session.Root,"confirmed/2026-11.json");
            var configuration=await File.ReadAllBytesAsync(settingsPath);
            var november=await File.ReadAllBytesAsync(novemberPath);
            var page=await Open(window);
            UiThread.Click(window,"ChangeNextPositions");
            await MonthlyQueueUiTests.WaitForDialog(window,page);
            var next=UiThread.Find<ComboBox>(window,"RecoveryNext_"+mapped.TrackId);
            Assert.Equal(I("E"),next.SelectedValue);
            next.SelectedValue=I("B");
            UiThread.Click(window,"SaveRecoveryPositions");
            await page.LastOperation;
            Assert.Equal(I("B"),Assert.Single(window.Roster.Draft!.Cells,cell=>cell.Date==D(1)).WorkerId);
            Assert.Equal(I("C"),window.Roster.Draft.EndPositions.QueueNext[mapped.TrackId]);
            Assert.Equal("이번 초안은 가상B부터",UiThread.Find<TextBlock>(window,"DraftNextTurn_"+mapped.TrackId).Text);
            Assert.Equal("다시 만들기 기본값은 가상E",UiThread.Find<TextBlock>(window,"TurnDetails_"+mapped.TrackId).Text);
            Assert.True(await window.Roster.ConfirmAsync(),window.Roster.Message);
            Assert.True(await window.Roster.OpenMonthAsync("2027-01"),window.Roster.Message);
            Assert.Equal(I("C"),window.Roster.Positions!.QueueNext[mapped.TrackId]);
            Assert.Equal(configuration,await File.ReadAllBytesAsync(settingsPath));
            Assert.Equal(november,await File.ReadAllBytesAsync(novemberPath));
        }
        finally { if(AppModal.IsOpen(window))UiThread.Click(window,"ModalCancel");window.Close(); }
    });

    [Fact]
    public Task ConflictingAutoStartsKeepAFeasibleChoiceAndReportTheActualAlternative() => UiThread.Run(async () =>
    {
        var mapped=SimpleSettingsMapper.Write(Named(Basic(2)),EmptyPositions,
            [SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Two)],new(false,true,false),automaticAdjustment:true);
        var settings=mapped.Settings with
        {
            DateExceptions=Enumerable.Range(2,30).Select(day=>new DateException(D(day),DateExceptionKind.Off,[],[])).ToArray()
        };
        var day=settings.Tracks[0];
        var night=settings.Tracks[1];
        var opening=EmptyPositions with {QueueNext=new Dictionary<string,string>{[day.Id]=I("B"),[night.Id]=I("B")}};
        var window=await Window(settings,opening);
        try
        {
            var page=await Open(window);
            UiThread.Click(window,"GenerateRoster");
            await page.LastOperation;
            var draft=Assert.IsType<DraftRoster>(window.Roster.Draft);
            Assert.Equal(I("B"),Assert.Single(draft.Cells,cell=>cell.TrackId==day.Id).WorkerId);
            Assert.Equal(I("A"),Assert.Single(draft.Cells,cell=>cell.TrackId==night.Id).WorkerId);
            Assert.Equal(I("A"),draft.EndPositions.QueueNext[day.Id]);
            Assert.Equal(I("B"),draft.EndPositions.QueueNext[night.Id]);
            Assert.Equal("이번 초안은 가상A부터",UiThread.Find<TextBlock>(window,"DraftNextTurn_"+night.Id).Text);
            Assert.Contains("선택한 가상B의 시작 차례를 유지하는 배정을 찾지 못했습니다.",
                Assert.IsType<string>(UiThread.Find<TextBlock>(window,"TurnDetails_"+night.Id).ToolTip));
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task QueueWithoutAnyEligibleDayDoesNotOfferOrNameAnArbitraryWorker() => UiThread.Run(async () =>
    {
        var settings=Named(Own()) with
        {
            DateExceptions=new[]{5,12,19,26}.Select(day=>new DateException(D(day),DateExceptionKind.Off,[],[])).ToArray()
        };
        var window=await Window(settings,OwnPositions);
        window.Roster.SelectInitialPositions=null;
        try
        {
            var page=await Open(window);
            Assert.Equal("토요일 · 이 달에 근무할 사람 없음",UiThread.Find<TextBlock>(window,"NextTurn_"+I("sat")).Text);
            UiThread.Click(window,"GenerateRoster");
            await MonthlyQueueUiTests.WaitForDialog(window,page);
            Assert.Equal("이 달에 근무할 사람이 없습니다.",UiThread.Find<TextBlock>(window,"InitialNoCandidate_"+I("sat")).Text);
            Assert.Throws<KeyNotFoundException>(()=>UiThread.Find<ComboBox>(window,"InitialNext_"+I("sat")));
            UiThread.Click(window,"ModalCancel");
            await page.LastOperation;
        }
        finally { if(AppModal.IsOpen(window))UiThread.Click(window,"ModalCancel");window.Close(); }
    });

    [Fact]
    public Task CardEditAfterConditionsChangeDoesNotSaveBeforeOverwriteConsent() => UiThread.Run(async () =>
    {
        var mapped=QueueSettings();
        var opening=EmptyPositions with {QueueNext=new Dictionary<string,string>{[mapped.TrackId]=I("A")}};
        var window=await Window(mapped.Settings,opening);
        try
        {
            await Create(window.Roster,opening,"2026-11");
            Assert.True(await window.Roster.ConfirmAsync());
            await Create(window.Roster,opening);
            Assert.True(window.Session.Change(window.Session.Current with
            {
                Tracks=[window.Session.Current.Tracks[0] with {PeoplePerDay=2}]
            }));
            Assert.True(await window.Session.SaveAsync());
            var names=new[]{"configuration.json","confirmed/2026-11.json","drafts/2026-12.json"};
            var originals=await Task.WhenAll(names.Select(name=>File.ReadAllBytesAsync(Path.Combine(window.Session.Root,name))));
            var page=await Open(window);
            Assert.True(window.Roster.NeedsStartBasisReview);
            window.Roster.SelectInitialPositions=null;
            window.ConfirmUnsavedChanges=_=>false;
            UiThread.Click(window,"ChangeNextPositions");
            await MonthlyQueueUiTests.WaitForDialog(window,page);
            Assert.Equal("계속 진행할까요?",UiThread.Find<TextBlock>(window,"ModalTitle").Text);
            var choice=UiThread.Find<ComboBox>(window,"RecoveryNext_"+mapped.TrackId);
            Assert.Equal(I("A"),choice.SelectedValue);
            choice.SelectedValue=I("E");
            UiThread.Click(window,"ResetRecoveryNext_"+mapped.TrackId);
            Assert.Equal(I("A"),choice.SelectedValue);
            choice.SelectedValue=I("E");
            UiThread.Click(window,"SaveRecoveryPositions");
            await page.LastOperation;
            for(int index=0;index<names.Length;index++)
                Assert.Equal(originals[index],await File.ReadAllBytesAsync(Path.Combine(window.Session.Root,names[index])));
        }
        finally { if(AppModal.IsOpen(window))UiThread.Click(window,"ModalCancel");window.Close(); }
    });

    [Fact]
    public Task EditingOneQueueAfterSplittingALongSharedTypeKeepsOtherTimesAndRemapsDemand() => UiThread.Run(async () =>
    {
        string name=new string('가',48)+"지원";
        var settings=Named(Own());
        var type=settings.ShiftTypes[0] with {Name=name};
        settings=settings with
        {
            ScheduleGrouping=ScheduleGrouping.AllTogether,ShiftTypes=[type],
            Tracks=[settings.Tracks[0] with {DayClasses=Enum.GetValues<DayClass>()}]
        };
        var opening=EmptyPositions with {QueueNext=new Dictionary<string,string>{[I("week")]=I("A")}};
        var split=SimpleSettingsMapper.Write(settings,opening,SimpleSettingsMapper.Read(settings),new(false,false,false),
            grouping:ScheduleGrouping.Separate);
        Assert.Empty(SettingsValidator.ValidateStored(split.Settings));
        var saturday=split.Settings.Tracks.Single(track=>track.DayClasses.SequenceEqual(new[]{DayClass.Saturday}));
        var exception=new DateException(D(5),DateExceptionKind.Work,[saturday.Id],[new(saturday.Id,type.Id,0)]);
        var window=await Window(split.Settings with {DateExceptions=[exception]},split.Positions);
        try
        {
            window.Navigate("Shifts");
            UiThread.Find<TextBox>(window,"Start_Saturday_0").Text="10:00";
            Assert.True(await window.Session.SaveAsync(),window.Session.Message);
            var reopened=new SettingsViewModel(window.Session.Root);
            await reopened.LoadAsync();
            var saved=reopened.Current;
            var saturdayTrack=Assert.Single(saved.Tracks,track=>track.Id==saturday.Id);
            Assert.NotEqual(type.Id,saturdayTrack.QueueShiftTypeId);
            var shortened=Assert.Single(saved.ShiftTypes,value=>value.Id==saturdayTrack.QueueShiftTypeId);
            Assert.StartsWith("토요일 ",shortened.Name);
            Assert.Equal(new TimeOnly(10,0),shortened.Start);
            Assert.Equal(new TimeOnly(17,0),shortened.End);
            var unchanged=Assert.Single(saved.ShiftTypes,value=>value.Id==type.Id);
            Assert.Equal(name,unchanged.Name);
            Assert.Equal(new TimeOnly(9,0),unchanged.Start);
            Assert.All(saved.Tracks.Where(track=>track.Id!=saturday.Id),track=>Assert.Equal(type.Id,track.QueueShiftTypeId));
            var demand=Assert.Single(Assert.Single(saved.DateExceptions).Demand);
            Assert.Equal(saturday.Id,demand.TrackId);
            Assert.Equal(shortened.Id,demand.ShiftTypeId);
            Assert.Equal(0,demand.Required);
            Assert.Empty(SettingsValidator.ValidateStored(saved));
        }
        finally { window.Close(); }
    });

    private static Settings Named(Settings settings)=>settings with
    {
        Workers=settings.Workers.Select(worker=>worker with {Name="가상"+worker.Name}).ToArray()
    };

    private static (Settings Settings,string TrackId) QueueSettings()
    {
        var mapped=SimpleSettingsMapper.Write(Named(Basic(5)),EmptyPositions,
            [SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Duty)],new(false,true,false));
        var settings=mapped.Settings with
        {
            Fairness=mapped.Settings.Fairness with {Total=new(true,0)},
            DateExceptions=Enumerable.Range(1,30).Where(day=>day!=2)
                .Select(day=>new DateException(new(2026,11,day),DateExceptionKind.Off,[],[]))
                .Concat(Enumerable.Range(2,30).Select(day=>new DateException(D(day),DateExceptionKind.Off,[],[]))).ToArray()
        };
        return(settings,Assert.Single(settings.Tracks).Id);
    }

    private static async Task<SimpleRosterPage> Open(MainWindow window)
    {
        Assert.True(await window.Roster.OpenMonthAsync("2026-12"),window.Roster.Message);
        window.Navigate("Roster");
        var page=Assert.IsType<SimpleRosterPage>(((ContentControl)window.FindName("PageHost")).Content);
        await page.Ready;
        return page;
    }

    private static IEnumerable<string> Options(ComboBox box,string property)=>
        box.Items.Cast<object>().Select(item=>(string)item.GetType().GetProperty(property)!.GetValue(item)!);
}
