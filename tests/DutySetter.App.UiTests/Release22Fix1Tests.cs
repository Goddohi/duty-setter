using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using DutySetter.App.Simple;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class Release22Fix1Tests
{
    internal static async Task<MainWindow> December(bool requiredStaffing=false, bool borderless=true)
    {
        var workers=Basic(6).Workers.Select(w=>w with
        {
            Name="가상"+w.Name, UnavailableDates=w.Name is "E" or "F"?[D(31)]:[]
        }).ToArray();
        var s=Own();
        var settings=s with
        {
            Workers=workers,
            Tracks=s.Tracks.Select(t=>t with {QueueWorkerIds=workers.Select(w=>w.Id).ToArray()}).ToArray(),
            ShiftTypes=[s.ShiftTypes[0] with {Name="주간",ShortLabel="주"},
                s.ShiftTypes[1] with {Name="야간",ShortLabel="야",Start=new(22,0),End=new(6,0)}],
            Rules=[Rule(RuleKind.Unavailable,severity:Severity.Required),
                Rule(RuleKind.DailyStaffing,new DailyStaffingParams([]),Severity.Required,requiredStaffing)]
        };
        var w=await Window(settings);
        if(borderless){w.WindowStyle=WindowStyle.None;w.ResizeMode=ResizeMode.NoResize;}
        w.Show();
        try
        {
            w.Roster.Confirm=_=>true;
            await Create(w.Roster);
            w.Navigate("Roster");await w.LastNavigation;
            await ((SimpleRosterPage)((ContentControl)w.FindName("PageHost")).Content).Ready;
            Section(w).IsExpanded=false;
            return w;
        }
        catch { w.Close();throw; }
    }

    private static Expander Section(MainWindow w)=>UiThread.Find<Expander>(w,"RosterWarnings");
    private static RosterCell CellAt(MainWindow w,int day)=>w.Roster.Draft!.Cells.Single(c=>c.Date==D(day));
    internal static async Task Edit(MainWindow w,int day,string? worker)
    {
        var before=CellAt(w,day);
        Assert.True(await w.Roster.EditAsync(before,before with
        {
            WorkerId=worker,State=worker is null?CellState.Unfilled:CellState.Shift,Origin=CellOrigin.Manual
        }),w.Roster.Message);
        w.UpdateLayout();
    }

    private static string Name(FrameworkElement element)=>UIElementAutomationPeer.CreatePeerForElement(element)!.GetName();
    private static void CheckSummary(MainWindow w,string person,int count)
    {
        var section=Section(w);
        Assert.False(section.IsExpanded);
        Assert.Equal($"확인할 항목 {count}개",section.Header);
        var toggle=Assert.IsType<ToggleButton>(section.Template.FindName("PART_HeaderSite",section));
        foreach(var text in new[]{Assert.IsType<string>(section.Tag),Name(section),Name(toggle)})
        {
            Assert.Contains("12월 31일",text);
            Assert.Contains("가상"+person,text);
            Assert.Contains("휴가·불가일",text);
        }
    }

    [Theory]
    [InlineData(false,false)]
    [InlineData(true,false)]
    [InlineData(true,true)]
    public Task LatestVacationAndKeyboardNameTrackTheNewPerson(bool empty,bool replace)=>UiThread.Run(async()=>
    {
        var w=await December();
        try
        {
            var original=CellAt(w,31).WorkerId;
            if(empty)
            {
                await Edit(w,31,I("F"));
                Assert.Contains("가상F",Assert.IsType<string>(Section(w).Tag));
                await Edit(w,31,original);
                await Edit(w,1,null);
            }
            await Edit(w,31,I("F"));
            if(replace)
            {
                var old=Name(Section(w));
                await Edit(w,31,I("E"));
                Assert.NotEqual(old,Name(Section(w)));
                Assert.DoesNotContain("가상F",Name(Section(w)));
            }
            CheckSummary(w,replace?"E":"F",empty?2:1);
            Section(w).IsExpanded=true;
            await Edit(w,31,original);
            if(empty)Assert.True(Section(w).IsExpanded);
            Assert.DoesNotContain("휴가·불가일",Name(Section(w)));
        }
        finally{w.Close();}
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task FourteenWarningsKeepEveryRequiredReason(bool confirm)=>UiThread.Run(async()=>
    {
        var w=await December();
        try
        {
            await Edit(w,1,null);
            var earlier=w.Roster.Draft!.Cells.Where(c=>c.State==CellState.Shift).OrderBy(c=>c.Date).Take(12).ToArray();
            var s=w.Session.Current;
            Assert.True(w.Session.Change(s with {Workers=s.Workers.Select(p=>p with
            {
                UnavailableDates=p.UnavailableDates.Concat(earlier.Where(c=>c.WorkerId==p.Id).Select(c=>c.Date)).ToArray()
            }).ToArray()}));
            Assert.True(await w.Session.SaveAsync());
            Assert.True(await w.Roster.ApplyCurrentSettingsAsync(),w.Roster.Message);
            Assert.Equal("확인할 항목 13개",Section(w).Header);
            await Edit(w,31,I("F"));
            Assert.Equal("확인할 항목 14개",Section(w).Header);
            var required=w.Roster.Evaluation!.Violations.Where(v=>v.Severity==Severity.Required).ToArray();
            Assert.Equal(13,required.Length);
            if(!confirm)
            {
                CheckSummary(w,"F",14);
                Assert.Contains("필수 위반 13건",Name(Section(w)));
                await MonthlyRosterActionsTests.Capture(w,"Fix1Summary");
                Section(w).IsExpanded=true;w.UpdateLayout();
                UiThread.Click(w,"Violation_UNAVAILABLE_2026-12-31");
                Assert.Equal(I("F"),UiThread.Find<ComboBox>(w,"EditWorker").SelectedValue);
                return;
            }
            string prompt="";
            w.Roster.Confirm=message=>{prompt=message;return false;};
            Assert.False(await w.Roster.ConfirmAsync());
            Assert.Null(w.Roster.Confirmed);
            Assert.Contains("12월 31일",prompt);
            Assert.Contains("필수 위반 13건",prompt);
            foreach(var v in required)Assert.Contains(RosterNoticeFormatter.Message(w.Roster.Draft!,v),prompt);
            Assert.Contains("채우지 못했습니다",prompt);
            Assert.DoesNotContain("나머지 항목",prompt);
            var choice=AppModal.OpenAsync(w,"확정",prompt);
            await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
            w.UpdateLayout();
            var message=UiThread.Find<TextBlock>(w,"ModalMessage");
            Assert.Equal(prompt,message.Text);
            var scroll=Assert.IsType<ScrollViewer>(message.Parent);
            Assert.True(scroll.ScrollableHeight>0);
            Assert.True(prompt.IndexOf("12월 31일",StringComparison.Ordinal)<prompt.IndexOf("12월 2일",StringComparison.Ordinal));
            await MonthlyRosterActionsTests.Capture(w,"Fix1Confirmation");
            scroll.ScrollToEnd();w.UpdateLayout();
            Assert.True(scroll.VerticalOffset>0);
            UiThread.Click(w,"ModalCancel");await choice;
        }
        finally{w.Close();}
    });


    [Fact]
    public Task GenerationSummaryKeepsRequiredCountAlongsideMissingSeats()=>UiThread.Run(async()=>
    {
        var w=await December();
        try
        {
            await Edit(w,1,null);
            await Edit(w,31,I("F"));
            var text=RosterGuidance.Summary(w.Roster.Draft!,w.Roster.Evaluation!.Violations);
            Assert.Contains("필수 위반 1건",text);
            Assert.Contains("채우지 못했습니다",text);
        }
        finally{w.Close();}
    });

    [Fact]
    public Task EditingThePreviousDayPrioritizesTheNewRestViolation()=>UiThread.Run(async()=>
    {
        var w=await December();
        try
        {
            var s=w.Session.Current;
            Assert.True(w.Session.Change(s with
            {
                Rules=[..s.Rules,Rule(RuleKind.MaxConsecutiveWork,new MaxConsecutiveParams(1),Severity.Required)]
            }));
            Assert.True(await w.Session.SaveAsync());
            Assert.True(await w.Roster.ApplyCurrentSettingsAsync());
            await Edit(w,1,null);
            await Edit(w,2,CellAt(w,3).WorkerId);
            Assert.Contains(w.Roster.Evaluation!.Violations,v=>v.Dates.Contains(D(3))&&v.Kind==RuleKind.MaxConsecutiveWork);
            Assert.Contains("12월 3일",Name(Section(w)));
            Assert.Contains("연속 근무",Name(Section(w)));
        }
        finally{w.Close();}
    });

    [Fact]
    public Task ReopeningStillShowsRequiredReasonsAheadOfOlderGaps()=>UiThread.Run(async()=>
    {
        var w=await December();
        try
        {
            await Edit(w,1,null);
            await Edit(w,31,I("F"));
            Assert.True(await w.Roster.OpenMonthAsync("2026-12"));
            w.UpdateLayout();
            Assert.Contains("가상F",Name(Section(w)));
            Assert.DoesNotContain("최근",Name(Section(w)));
        }
        finally{w.Close();}
    });

    [Fact]
    public Task NewBlankInTheSameShiftHasItsOwnDateAndJumpTarget()=>UiThread.Run(async()=>
    {
        var w=await December(true);
        try
        {
            await Edit(w,1,null);
            await Edit(w,31,null);
            Assert.Contains("12월 31일",Name(Section(w)));
            Assert.Contains("채우지 못했습니다",Name(Section(w)));
            Section(w).IsExpanded=true;w.UpdateLayout();
            UiThread.Click(w,"Violation_DAILY_STAFFING_2026-12-31");
            Assert.True(UiThread.Find<ComboBox>(w,"EditWorker").IsVisible);
            string prompt="";
            w.Roster.Confirm=message=>{prompt=message;return false;};
            Assert.False(await w.Roster.ConfirmAsync());
            Assert.Contains("12월 1일",prompt);Assert.Contains("12월 31일",prompt);
        }
        finally{w.Close();}
    });
}
