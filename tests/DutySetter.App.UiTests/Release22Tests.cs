using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using DutySetter.App.Simple;
using DutySetter.App.ViewModels;
using DutySetter.Storage;
using DutySetter.Engine.Fairness;
using DutySetter.Engine.Ports;
using Xunit.Abstractions;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class Release22Tests(ITestOutputHelper output)
{
    private static (Settings Settings, StartPositions Positions) Six()
    {
        var s=Basic(6);
        return SimpleSettingsMapper.Write(s with
        {
            Workers=s.Workers.Select(w=>w with { Name="가상"+w.Name }).ToArray(), ShiftTypes=[],
            Holidays=DutySetter.Domain.Holidays.HolidayCatalog.BuiltIn()
        },EmptyPositions,[
            SimpleSettingsMapper.Preset(SimpleDay.Weekday,ShiftPreset.Three),
            SimpleSettingsMapper.Preset(SimpleDay.Saturday,ShiftPreset.Two),
            SimpleSettingsMapper.Preset(SimpleDay.Holiday,ShiftPreset.Two)
        ],new(true,true,true),true);
    }

    private sealed class SearchProbe : IFairnessSolver
    {
        public List<long> StrictNodes { get; } = [];
        public SolveOutcome Solve(SolveRequest request,CancellationToken cancellationToken)
        {
            var outcome=new BacktrackingSolver().Solve(request,cancellationToken);
            if(!request.AllowQueueStartChanges)StrictNodes.Add(outcome.Trace.Nodes);
            return outcome;
        }
    }

    [Fact]
    public Task SixWorkersDecemberGenerationAndPreview() => UiThread.Run(async () =>
    {
        var (settings,positions)=Six();
        var s=await Session(settings,positions);
        var search=new SearchProbe();
        var vm=new RosterViewModel(s){Solver=search};
        Assert.True(await vm.OpenMonthAsync("2026-12"));
        var results=new List<string>();
        vm.GenerateOperation=(input,solver,ct)=>{
            var result=SimpleGenerationPolicy.Generate(input,solver,ct);
            results.Add(Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(result.Draft,JsonStore.Options))));
            return result;
        };
        var clock=Stopwatch.StartNew();
        Assert.True(await vm.GenerateAsync(false,positions),vm.Message);
        double creation=clock.Elapsed.TotalMilliseconds;
        var changed=positions with {QueueNext=positions.QueueNext.ToDictionary(k=>k.Key,k=>I("D"))};
        bool asked=false;
        vm.Confirm=_=>{asked=true;return false;};
        clock.Restart();
        Assert.False(await vm.GenerateAsync(true,changed));
        double preview=clock.Elapsed.TotalMilliseconds;
        Assert.True(asked,vm.Message);
        asked=false;
        clock.Restart();
        Assert.False(await vm.GenerateAsync(true,positions));
        double originalPreview=clock.Elapsed.TotalMilliseconds;
        output.WriteLine($"generation={creation:F1}ms preview={preview:F1}ms defaultPreview={originalPreview:F1}ms strictNodes={string.Join(",",search.StrictNodes)} {string.Join(" ",results)}");
        Assert.True(asked,vm.Message);
        // Full serialized drafts recorded before the queue-start shortcut.
        Assert.Equal(new[]{
            "8474EA5F4697EC7C93FA8B2709DABD383D435D4DDBB427D0BBA4EA0B24EE0A35",
            "CA505C50E604F5B3DC048B24F0AF3A7902BFFA2C9158E22B23486545177DE77F",
            "2C9DC79A188E78755995D89AE756EC3867C2C2C36E80C8B39BCEF5D48247B70F"
        },results);
        // Saturday and Sunday require incompatible starts for the same worker.
        Assert.Equal(new long[]{0,0,0},search.StrictNodes);
        Assert.True(creation<5000 && preview<5000 && originalPreview<5000,
            $"generation={creation:F1}ms preview={preview:F1}ms defaultPreview={originalPreview:F1}ms");
    });

    private static IEnumerable<DependencyObject> Tree(DependencyObject root)
    {
        yield return root;
        foreach(var item in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            foreach(var child in Tree(item)) yield return child;
    }
    private static async Task<SimpleRosterPage> Show(MainWindow w)
    {
        w.Navigate("Roster"); await w.LastNavigation;
        var page=Assert.IsType<SimpleRosterPage>(((ContentControl)w.FindName("PageHost")).Content);
        await page.Ready;
        await w.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
        w.UpdateLayout();
        return page;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task UnconfirmExplainsOnlyRealLaterMonths(bool later)=>UiThread.Run(async ()=>
    {
        var vm=new RosterViewModel(await Session()){Confirm=_=>true};
        if(later){await Create(vm); Assert.True(await vm.ConfirmAsync());}
        await Create(vm,OwnPositions,"2026-11"); Assert.True(await vm.ConfirmAsync());
        string prompt="";
        vm.Confirm=m=>{prompt=m;return false;};
        Assert.False(await vm.UnconfirmAsync());
        Assert.DoesNotContain("경계",prompt);
        Assert.DoesNotContain("장부",prompt);
        Assert.Contains("?\n",prompt);
        Assert.Contains(later?"2026년 12월":"이후에 확정한 근무표가 없습니다.",prompt);
        Assert.Equal(later,prompt.Contains("경고"));
    });

    [Theory]
    [InlineData("manual")]
    [InlineData("style")]
    public Task PreviewHighlightsOnlyChangedTurns(string check)=>UiThread.Run(async ()=>
    {
        var w=await Window();
        try
        {
            await Create(w.Roster);
            string prompt="";
            w.Roster.Confirm=m=>{prompt=m;return false;};
            var next=OwnPositions with {QueueNext=new Dictionary<string,string>(OwnPositions.QueueNext){[I("week")]=I("C")}};
            Assert.False(await w.Roster.GenerateAsync(true,next));
            Assert.Contains("→",prompt);
            if(check=="manual"){Assert.DoesNotContain("수동 수정",prompt);return;}
            var task=AppModal.OpenAsync(w,"다시 만들기",prompt);
            var message=UiThread.Find<TextBlock>(w,"ModalMessage");
            var runs=message.Inlines.OfType<System.Windows.Documents.Run>().ToArray();
            Assert.Contains(runs,r=>r.Text.Contains("→")&&r.FontWeight==FontWeights.Bold);
            Assert.Contains(runs,r=>r.Text.Contains("saturday")&&r.FontWeight!=FontWeights.Bold&&r.Foreground!=message.Foreground);
            UiThread.Click(w,"ModalCancel");await task;
        }
        finally{w.Close();}
    });

    [Theory]
    [InlineData("clean")]
    [InlineData("empty")]
    [InlineData("hint")]
    [InlineData("name")]
    [InlineData("dates")]
    [InlineData("roster")]
    public Task FirstRunAndAccessibleFields(string check)=>UiThread.Run(async ()=>
    {
        var w=new MainWindow(UiThread.Root(),false){ConfirmUnsavedChanges=_=>true};
        w.Show();
        try
        {
            w.UpdateLayout();
            if(check=="clean")
            {
                Assert.False(w.Session.Dirty);
                Assert.Equal("변경 내용 저장",((Button)w.FindName("SaveButton")).Content);
                return;
            }
            if(check=="roster")
            {
                await Show(w);
                Assert.Contains(Tree(w).OfType<TextBlock>(),b=>b.IsVisible&&b.Text.Contains("목록")&&b.Text.Contains("명단")&&b.Text.Contains("추가"));
                return;
            }
            if(check=="empty")Assert.True(UiThread.Find<TextBlock>(w,"EmptyWorkersHint").IsVisible);
            UiThread.Click(w,"AddWorker"); w.UpdateLayout();
            if(check=="empty"){Assert.False(UiThread.Find<TextBlock>(w,"EmptyWorkersHint").IsVisible);return;}
            var box=Tree(w).OfType<TextBox>().Single(b=>AutomationProperties.GetAutomationId(b).StartsWith("WorkerName_"));
            if(check=="hint")
            {
                var hint=UiThread.Find<TextBlock>(w,"WorkerNameHint_"+AutomationProperties.GetAutomationId(box)["WorkerName_".Length..]);
                Assert.True(hint.IsVisible);Assert.Contains("이름",hint.Text);
                Assert.True(box.BorderThickness.Left>=1&&((SolidColorBrush)box.BorderBrush).Color.A>0);
                box.Text="가상가";Assert.False(hint.IsVisible); Assert.True(w.Session.Dirty);return;
            }
            if(check=="name")Assert.Contains("이름",new TextBoxAutomationPeer(box).GetName());
            box.Text="가상가";
            var id=AutomationProperties.GetAutomationId(box)["WorkerName_".Length..];
            foreach(var (key,caption) in new[]{("EmploymentStart_","입사일"),("EmploymentEnd_","퇴사일")})
            {
                var field=UiThread.Find<DateInput>(w,key+id);
                var input=UiThread.Find<TextBox>(field,"DateText");
                var label=new TextBoxAutomationPeer(input).GetName();
                Assert.Contains(caption,label); Assert.Contains("가상가",label);
                Assert.Contains(caption,AutomationProperties.GetName(UiThread.Find<Button>(field,"DateOpen")));
            }
        }
        finally{w.Close();}
    });

    [Theory]
    [InlineData("GenerateRoster","Initial")]
    [InlineData("ChangeNextPositions","Recovery")]
    public Task InitialTurnIsNotPresentedAsASavedChoice(string button,string prefix)=>UiThread.Run(async ()=>
    {
        var w=await Window();
        try
        {
            w.Roster.SelectInitialPositions=null;
            await w.Roster.OpenMonthAsync("2026-12");
            var page=await Show(w);
            UiThread.Click(w,button);await MonthlyQueueUiTests.WaitForDialog(w,page);
            var label=UiThread.Find<TextBlock>(w,prefix+"BasisDetail_"+I("week")).Text;
            Assert.DoesNotContain("저장한 차례",label);Assert.Contains("기본",label);
            UiThread.Click(w,"ModalCancel");await page.LastOperation;
        }
        finally{if(AppModal.IsOpen(w))UiThread.Click(w,"ModalCancel");w.Close();}
    });

    [Fact]
    public Task WideTurnCardUsesAvailableRoom()=>UiThread.Run(async ()=>
    {
        var s=Own();
        s=s with { Tracks=s.Tracks.Select(t=>t.Id==I("week")?t with {Name="평일 주간 근무 담당 순번"}:t).ToArray() };
        var w=await Window(s);
        w.Width=1560;w.Height=900;w.Show();
        try
        {
            await Create(w.Roster); var c=w.Roster.Draft!.Cells.First(c=>c.Date==D(1));
            Assert.True(await w.Roster.EditAsync(c,c with {WorkerId=I("C")}));
            await Show(w);
            var title=UiThread.Find<TextBlock>(w,"NextTurn_"+I("week"));
            var row=UiThread.Find<StackPanel>(w,"TurnItem_"+I("week"));
            Assert.True(row.ActualWidth>310);
            var text=new FormattedText(title.Text,System.Globalization.CultureInfo.CurrentCulture,FlowDirection.LeftToRight,
                new Typeface(title.FontFamily,title.FontStyle,title.FontWeight,title.FontStretch),title.FontSize,title.Foreground,VisualTreeHelper.GetDpi(title).PixelsPerDip);
            Assert.True(title.ActualWidth+1>=text.Width,$"{title.ActualWidth} / {text.Width}");
        }
        finally{w.Close();}
    });

    [Fact]
    public Task KeyboardAndAutomationCanExpandReview()=>UiThread.Run(async ()=>
    {
        var w=await Window();w.Show();
        try
        {
            await Create(w.Roster);
            var c=w.Roster.Draft!.Cells.First(x=>x.Date==D(1));
            Assert.True(await w.Roster.EditAsync(c,c with {WorkerId=null,State=CellState.Unfilled}));
            await Show(w);
            var exp=UiThread.Find<Expander>(w,"RosterWarnings");
            Assert.False(exp.IsExpanded);
            Assert.Equal(UiThread.Find<Button>(w,"Violation_DAILY_STAFFING_2026-12-01").Content,exp.Tag);
            var peer=UIElementAutomationPeer.CreatePeerForElement(exp)!;
            Assert.Contains("확인할 항목",peer.GetName());
            var control=Assert.IsAssignableFrom<IExpandCollapseProvider>(peer.GetPattern(PatternInterface.ExpandCollapse));
            control.Collapse(); Assert.False(exp.IsExpanded); control.Expand(); Assert.True(exp.IsExpanded);
            var toggle=Assert.IsType<System.Windows.Controls.Primitives.ToggleButton>(exp.Template.FindName("PART_HeaderSite",exp));
            Assert.True(toggle.Focusable&&toggle.IsTabStop&&toggle.Focus());
            foreach(var keyEvent in new[]{System.Windows.Input.Keyboard.KeyDownEvent,System.Windows.Input.Keyboard.KeyUpEvent})
                toggle.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,
                    PresentationSource.FromVisual(toggle)!,Environment.TickCount,System.Windows.Input.Key.Space){RoutedEvent=keyEvent});
            Assert.False(exp.IsExpanded);
            control.Expand();
            var togglePeer=UIElementAutomationPeer.CreatePeerForElement(toggle)!;
            ((IToggleProvider)togglePeer.GetPattern(PatternInterface.Toggle)).Toggle(); Assert.False(exp.IsExpanded);
        }
        finally{w.Close();}
    });

    [Fact]
    public void ThreeConsecutiveNightsRestAfterTheLastNight()
    {
        var (s,_)=Six();
        var night=s.ShiftTypes.First(t=>t.Name.Contains("야간"));
        var worker=s.Workers[0].Id;
        var rule=RosterEvaluator.CreateRule(s.Rules.Single(r=>r.Params is RestAfterShiftParams p&&p.ShiftTypeId==night.Id));
        var days=new RosterView(Enumerable.Range(29,3).Select(day=>new RosterCell(D(day),worker,night.Id,null,CellState.Shift,CellOrigin.Generated)));
        Assert.Empty(rule.Evaluate(days,Context(s)));
        var previous=Confirm(s,days);
        var next=new RosterView([new RosterCell(new(2027,1,1),worker,s.ShiftTypes.First(t=>t.ShortLabel=="주").Id,null,CellState.Shift,CellOrigin.Generated)]);
        Assert.Single(rule.Evaluate(next,Context(s,"2027-01",history:[previous])));
    }
}
