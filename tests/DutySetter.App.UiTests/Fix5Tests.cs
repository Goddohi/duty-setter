using System.Windows;
using System.Windows.Controls;
using DutySetter.App.ViewModels;
using DutySetter.Storage;
using static DutySetter.App.UiTests.Step5Fixtures;
using static DutySetter.App.UiTests.Fix3Tests;
using static DutySetter.App.UiTests.Fix4Tests;

namespace DutySetter.App.UiTests;

public class Fix5Tests
{
    private const string Nov="2026-11", Dec="2026-12";
    private static async Task<bool> Assign(RosterViewModel vm,string name)
    {
        var cell=vm.Draft!.Cells.First();
        return await vm.EditAsync(cell,cell with { WorkerId=I(name) });
    }

    // Include absent paths, backups and the recalculation request in the comparison.
    internal static Dictionary<string,byte[]> Files(string root) =>
        Directory.EnumerateFiles(root,"*",SearchOption.AllDirectories)
            .Where(p=>p.EndsWith(".json",StringComparison.Ordinal)||p.EndsWith(".bak",StringComparison.Ordinal))
            .ToDictionary(p=>Path.GetRelativePath(root,p),File.ReadAllBytes);

    internal static void Unchanged(string root,Dictionary<string,byte[]> before)
    {
        var after=Files(root);
        Assert.Equal(before.Keys.Order(),after.Keys.Order());
        foreach(var (key,bytes) in before)Assert.Equal(bytes,after[key]);
    }

    [Theory]
    [InlineData("reconfirm")]
    [InlineData("remove")]
    [InlineData("add")]
    [InlineData("current")]
    public Task RegenerationCannotOverwriteConfirmationChangesDuringApproval(string change) => UiThread.Run(async () =>
    {
        var w=await Window(Boundary(),Starts);
        try
        {
            var first=w.Roster;
            await Create(first,Starts);
            Assert.Equal(I("A"),first.Draft!.Cells.First().WorkerId);
            Assert.True(await first.ConfirmAsync());
            await Create(first,Starts,Nov);
            Assert.True(await Assign(first,"D"));
            Assert.True(await first.ConfirmAsync());
            var page=await Show(w);
            var other=await Second(w.Session);
            Assert.True(await other.OpenMonthAsync(change=="current"?Nov:Dec));
            Dictionary<string,byte[]>? saved=null;
            async Task<bool> ChangeWhileOpen()
            {
                if(change=="add")
                {
                    await Create(other,Starts,"2027-01");
                    Assert.True(await other.ConfirmAsync());
                }
                else
                {
                    Assert.True(await other.UnconfirmAsync());
                    if(change!="remove")
                    {
                        Assert.True(await Assign(other,"F"));
                        Assert.True(await other.ConfirmAsync());
                        var read=await new JsonStore(w.Session.Root).LoadAsync<ConfirmedRoster>($"confirmed/{other.YearMonth}.json");
                        Assert.Equal(I("F"),read.Value!.Cells.First().WorkerId);
                    }
                }
                saved=Files(w.Session.Root);
                return true;
            }
            first.Confirm=message=>{
                Assert.Contains("1칸",message);
                Assert.Contains("후속",message);
                return DuringConfirmation(ChangeWhileOpen());
            };
            UiThread.Click(w,"GenerateRoster");
            await page.LastOperation;
            Assert.NotNull(saved);
            Unchanged(w.Session.Root,saved);
            Assert.NotNull(first.Confirmed);
            Assert.Contains("다시 만들기",first.Message);
            Assert.Contains("미리보기",first.Message);
            if(change=="reconfirm")
            {
                string? nextPreview=null;
                first.Confirm=m=>{nextPreview=m;return true;};
                UiThread.Click(w,"GenerateRoster");
                await page.LastOperation;
                Assert.NotNull(nextPreview);
                Assert.Null(first.Confirmed);
                Assert.Equal(I("A"),Assert.Single(first.Draft!.Cells).WorkerId);
                Assert.True(await first.OpenMonthAsync(Dec));
                Assert.Equal(I("F"),first.Confirmed!.Cells.First().WorkerId);
            }
        }
        finally {w.Close();}
    });

    [Theory]
    [InlineData("edit")]
    [InlineData("delete")]
    [InlineData("confirm")]
    [InlineData("settings")]
    public Task DraftPreviewProtectsSameMonthAndOpeningSettings(string change) => UiThread.Run(async () =>
    {
        var session=await Session(Boundary(),Starts);
        var first=new RosterViewModel(session);
        await Create(first,Starts,Nov);
        var second=new SettingsViewModel(session.Root);
        await second.LoadAsync();
        var other=new RosterViewModel(second){Confirm=_=>true};
        Assert.True(await other.OpenMonthAsync(Nov));
        var start=Starts with { QueueNext=new Dictionary<string,string>(Starts.QueueNext){[I("sat")]=I("C")} };
        Dictionary<string,byte[]>? saved=null;
        async Task<bool> ChangeWhileOpen()
        {
            if(change=="edit")Assert.True(await Assign(other,"F"));
            if(change=="delete")Assert.True(await other.DeleteMonthAsync(_=>Task.FromResult(true)));
            if(change=="confirm")Assert.True(await other.ConfirmAsync());
            if(change=="settings")
            {
                Assert.True(second.Change(second.Current with {Workers=second.Current.Workers.Select((p,i)=>i==0?p with {Name="가상변경"}:p).ToArray()}));
                Assert.True(await second.SaveAsync());
            }
            saved=Files(session.Root);
            return true;
        }
        first.Confirm=_=>DuringConfirmation(ChangeWhileOpen());
        var success=await first.GenerateAsync(true,start,start);
        Assert.NotNull(saved);
        Assert.False(success);
        Unchanged(session.Root,saved);
        Assert.Contains("다시",first.Message);
        Assert.Equal(I("A"),session.Positions.QueueNext[I("sat")]);
    });

    [Theory]
    [InlineData("edit")]
    [InlineData("lock")]
    [InlineData("apply")]
    [InlineData("output")]
    [InlineData("confirmed-output")]
    [InlineData("deleted")]
    [InlineData("confirmed")]
    [InlineData("create")]
    public Task StaleWritersPreserveOtherWindowsFiles(string change) => UiThread.Run(async () =>
    {
        var session=await Session(Boundary(),Starts);
        var first=new RosterViewModel(session){Confirm=_=>true};
        if(change=="create")Assert.True(await first.OpenMonthAsync(Nov));
        else await Create(first,Starts,Nov);
        if(change=="confirmed-output")Assert.True(await first.ConfirmAsync());
        var other=await Second(session);
        Assert.True(await other.OpenMonthAsync(Nov));
        if(change=="create")await Create(other,Starts,Nov);
        if(change=="deleted")Assert.True(await other.DeleteMonthAsync(_=>Task.FromResult(true)));
        else if(change=="confirmed")Assert.True(await other.ConfirmAsync());
        else if(change=="confirmed-output")Assert.True(await other.SaveOutputAsync(other.Draft!.Output with {Title="가상 제목"}));
        else Assert.True(await Assign(other,"F"));
        var saved=Files(session.Root);
        bool ok=change switch
        {
            "create"=>await first.GenerateAsync(thisRun:Starts),
            "lock"=>await first.SetDateLockAsync(first.Draft!.Cells.First(),true),
            "apply"=>await first.ApplyCurrentSettingsAsync(),
            "output" or "confirmed-output"=>await first.SaveOutputAsync(first.Draft!.Output with {Title="이전 제목"}),
            _=>await Assign(first,"B")
        };
        Assert.False(ok);
        Unchanged(session.Root,saved);
        Assert.Contains("다시",first.Message);
    });

    [Fact]
    public Task StaleSettingsCannotReplaceOtherWindowsRoster() => UiThread.Run(async () =>
    {
        var first=await Session(Boundary(),Starts);
        var second=new SettingsViewModel(first.Root);
        await second.LoadAsync();
        Assert.True(second.Change(second.Current with {Workers=second.Current.Workers.Select((p,i)=>i==0?p with {Name="가상변경"}:p).ToArray()}));
        Assert.True(await second.SaveAsync());
        var saved=Files(first.Root);
        Assert.True(first.Change(first.Current,Starts));
        Assert.False(await first.SaveAsync());
        Unchanged(first.Root,saved);
        Assert.True(first.Dirty);
        Assert.True(await first.RevertAsync());
        Assert.Equal("가상변경",first.Current.Workers[0].Name);
        Assert.True(await first.SaveAsync());
    });

    [Fact]
    public Task DraftPreviewRechecksNextMonthUsedForAdjustment() => UiThread.Run(async () =>
    {
        var session=await Session(Boundary(),Starts);
        var first=new RosterViewModel(session){Confirm=_=>true};
        await Create(first,Starts);
        Assert.True(await first.ConfirmAsync());
        await Create(first,Starts,Nov);
        Assert.True(await Assign(first,"D"));
        var other=await Second(session);
        Assert.True(await other.OpenMonthAsync(Dec));
        first.Confirm=_=>DuringConfirmation(other.UnconfirmAsync());
        Assert.False(await first.GenerateAsync(true,Starts));
        Assert.False(File.Exists(Path.Combine(session.Root,"confirmed",Dec+".json")));
        Assert.True(await first.OpenMonthAsync(Nov));
        Assert.Equal(I("D"),Assert.Single(first.Draft!.Cells).WorkerId);
    });

    [Fact]
    public Task RecalculationCommitsAllFollowingMonthsTogetherOrRetries() => UiThread.Run(async () =>
    {
        var session=await Session(Boundary() with {Carry=CarryMode.Equalize},Starts);
        var vm=new RosterViewModel(session){Confirm=_=>true};
        await Create(vm,Starts);
        Assert.True(await vm.ConfirmAsync());
        await Create(vm,Starts,"2027-01");
        Assert.True(await vm.ConfirmAsync());
        await Create(vm,Starts,Nov);
        var dec=Path.Combine(session.Root,"confirmed",Dec+".json");
        var jan=Path.Combine(session.Root,"confirmed","2027-01.json");
        var before=File.ReadAllBytes(dec);
        var beforeJan=File.ReadAllBytes(jan);
        using(var held=File.Open(jan+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
        {
            Assert.False(await vm.ConfirmAsync());
            Assert.True(vm.RecalculationRequired);
            Assert.Equal(before,File.ReadAllBytes(dec));
            Assert.Equal(beforeJan,File.ReadAllBytes(jan));
        }
        Assert.True(await vm.RetryRecalculationAsync(),vm.Message);
        Assert.False(vm.RecalculationRequired);
        Assert.False(File.Exists(Path.Combine(session.Root,"maintenance","recalculate.json")));
        Assert.NotEqual(before,File.ReadAllBytes(dec));
    });

    [Fact]
    public Task LockedApprovalIsRetryableWithLatestWarningFromTheSameScreen() => UiThread.Run(async () =>
    {
        var w=await Window(Boundary(),Starts);
        try
        {
            var vm=w.Roster;
            await Create(vm,Starts);
            Assert.True(await vm.ConfirmAsync());
            Assert.True(await vm.OpenMonthAsync(Nov));
            var page=await Show(w);
            string? approval=null;
            vm.Confirm=m=>{approval=m;return true;};
            var path=Path.Combine(w.Session.Root,"confirmed",Dec+".json");
            var bytes=File.ReadAllBytes(path);
            using(var locked=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.None))
            {
                UiThread.Click(w,"GenerateRoster");await page.LastOperation;
                Assert.Contains("잠겨",vm.Message);
                Assert.Equal(I("A"),Assert.Single(vm.Draft!.Cells).WorkerId);
                UiThread.Click(w,"ConfirmRoster");await page.LastOperation;
                Assert.Null(approval);
                Assert.False(File.Exists(Path.Combine(w.Session.Root,"confirmed",Nov+".json")));
            }
            Assert.Equal(bytes,File.ReadAllBytes(path));
            foreach(var id in new[]{"ConfirmRoster","GenerateRoster","PreviousMonth","NextMonth"})
                Assert.True(UiThread.Find<Button>(w,id).IsEnabled,id);
            Assert.False(vm.ReadOnly);
            UiThread.Click(w,"ConfirmRoster");await page.LastOperation;
            Assert.Contains("12월(확정)에 새 경고 1건",approval);
            Assert.Contains("근무 구간 후 휴무 1일",approval);
            Assert.NotNull(vm.Confirmed);
        }
        finally {w.Close();}
    });

    [Fact]
    public Task MissingMonthLinkNeverShiftsCardOrCalendar() => UiThread.Run(async () =>
    {
        var w=await Window(Six(),Starts);
        w.Width=1280;w.Height=820;w.Show();
        try
        {
            await Create(w.Roster,Starts,"2027-01");
            Assert.True(await w.Roster.ConfirmAsync());
            await Create(w.Roster,Starts,"2027-03");
            var page=await Show(w);
            var bar=Tree(page).OfType<ProgressBar>().Single(b=>b.Height==4);
            var card=UiThread.Find<Button>(page,"ChangeNextPositions");
            var calendar=UiThread.Find<ScrollViewer>(page,"CalendarScroll");
            double Top(FrameworkElement c)=>c.TranslatePoint(new Point(),page).Y;
            var initial=(Top(card),Top(calendar));
            bool flashed=false;
            bar.IsVisibleChanged+=(_,_)=>flashed|=bar.IsVisible;
            UiThread.Click(w,"GoPreviousUnconfirmed");
            w.UpdateLayout();
            var during=(Top(card),Top(calendar));
            Assert.True(page.IsBusy);
            foreach(var id in new[]{"GoPreviousUnconfirmed","PreviousMonth","NextMonth"})
                Assert.False(UiThread.Find<Button>(page,id).IsEnabled);
            await page.LastOperation;
            Assert.Equal("2027-02",w.Roster.YearMonth);
            Assert.Equal(initial,during);
            Assert.False(flashed);
            Assert.True(UiThread.Find<Button>(page,"NextMonth").IsEnabled);
        }
        finally {w.Close();}
    });
}
