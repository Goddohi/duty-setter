using System.Windows.Controls;
using DutySetter.App.Simple;
using DutySetter.Storage;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class V2FifthRecheckFlowTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task OlderStrictRosterSeparatesItsSavedTurnFromTheManualAssignmentProposal(bool useProposal) => UiThread.Run(async () =>
    {
        var s=Own();
        var opening=OwnPositions with {QueueNext=new Dictionary<string,string>{{I("week"),I("A")},{I("sat"),I("A")}}};
        var saved=opening with {QueueNext=new Dictionary<string,string>{{I("week"),I("C")},{I("sat"),I("E")}}};
        // The original v1 sequence ended with B on December 31. The edited
        // file records D there while its saved next turn remains C.
        int[] workdays=[1,2,3,4,7,8,9,10,11,14,15,16,17,18,21,22,23,24,28,29,30,31];
        var cells=workdays.Zip("ABCDEABCDEABCDEABCDEAD",(day,name)=>Cell(day,name.ToString(),"weekday","week",
                origin:day==31?CellOrigin.Manual:CellOrigin.Generated))
            .Concat(new[]{5,12,19,26}.Zip("ABCD",(day,name)=>Cell(day,name.ToString(),"saturday","sat"))).ToArray();
        Assert.Equal(26,cells.Length);
        var december=Confirm(s,new RosterView(cells)) with {Snapshot=new(s,opening,[],42,new([],[])),EndPositions=saved};
        var window=await Window(s,opening);window.Roster.Confirm=_=>true;window.Show();
        const string path="confirmed/2026-12.json";
        try
        {
            await new JsonStore(window.Session.Root).SaveAsync(path,december);
            var rawPath=Path.Combine(window.Session.Root,path);
            var raw=await File.ReadAllBytesAsync(rawPath);
            Assert.True(await window.Roster.OpenMonthAsync("2026-12"));
            Assert.Equal(I("D"),Assert.Single(window.Roster.Confirmed!.Cells,c=>c.Date==D(31)).WorkerId);
            Assert.True(await window.Roster.OpenMonthAsync("2027-01"));
            window.Navigate("Roster");
            await window.LastNavigation;
            var page=Assert.IsType<SimpleRosterPage>(((ContentControl)window.FindName("PageHost")).Content);
            await page.Ready;
            Assert.False(window.Roster.PositionsConfirmed);
            Assert.Equal(I("C"),window.Roster.Positions!.QueueNext[I("week")]);
            Assert.Equal(I("E"),window.Roster.Positions.QueueNext[I("sat")]);
            Assert.False(await window.Roster.GenerateAsync());

            UiThread.Click(window,"GenerateRoster");await MonthlyQueueUiTests.WaitForDialog(window,page);
            Assert.Equal(I("C"),UiThread.Find<ComboBox>(window,"RecoveryNext_"+I("week")).SelectedValue);
            Assert.Equal("저장한 차례 C · 재계산 제안 E",UiThread.Find<TextBlock>(window,"RecoveryCarryDetail_"+I("week")).Text);
            Assert.Throws<KeyNotFoundException>(()=>UiThread.Find<TextBlock>(window,"RecoveryCarryDetail_"+I("sat")));
            Assert.Throws<KeyNotFoundException>(()=>UiThread.Find<Button>(window,"UseCarryProposal_"+I("sat")));
            UiThread.Click(window,"ModalCancel");await page.LastOperation;
            Assert.Null(window.Roster.Draft);
            Assert.False(window.Roster.PositionsConfirmed);

            UiThread.Click(window,"GenerateRoster");await MonthlyQueueUiTests.WaitForDialog(window,page);
            if(useProposal)UiThread.Click(window,"UseCarryProposal_"+I("week"));
            UiThread.Click(window,"SaveRecoveryPositions");await page.LastOperation;
            var january=Assert.IsType<DraftRoster>(window.Roster.Draft);
            Assert.Equal(I("E"),Assert.Single(january.Cells,c=>c.Date==new DateOnly(2027,1,2)).WorkerId);
            Assert.Equal(I(useProposal?"E":"C"),Assert.Single(january.Cells,c=>c.Date==new DateOnly(2027,1,4)).WorkerId);
            Assert.Equal(raw,await File.ReadAllBytesAsync(rawPath));
        }
        finally{if(AppModal.IsOpen(window))UiThread.Click(window,"ModalCancel");window.Close();}
    });
}
