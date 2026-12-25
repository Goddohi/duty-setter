using System.Windows.Controls;
using DutySetter.App.Simple;
using static DutySetter.App.UiTests.Step5Fixtures;

namespace DutySetter.App.UiTests;

public class UiV2SixthReviewTests
{
    [Theory]
    [InlineData(null,null)]
    [InlineData("ChangeNextPositions","Recovery")]
    [InlineData("RegenerateWithCurrentSettings","Initial")]
    public Task RetiredSavedTurnIsExplainedSeparatelyFromTheRecommendation(string? button,string? prefix) => UiThread.Run(async () =>
    {
        var settings=SingleQueue(5);
        settings=settings with {Workers=settings.Workers.Select(person=>person with {Name="가상"+person.Name}).ToArray()};
        var opening=EmptyPositions with {QueueNext=new Dictionary<string,string>{[I("week")]=I("C")}};
        var window=await Window(settings,opening);
        try
        {
            await Create(window.Roster,opening,"2026-10");
            Assert.True(await window.Roster.ConfirmAsync(),window.Roster.Message);
            await Create(window.Roster,opening);
            Assert.Equal(I("C"),Assert.Single(window.Roster.Draft!.Cells,cell=>cell.Date==D(1)).WorkerId);

            Assert.True(window.Session.Change(window.Session.Current with
            {
                Workers=window.Session.Current.Workers.Select(person=>person.Id==I("C")
                    ?person with {EmploymentEnd=new(2026,11,30)}:person).ToArray()
            }));
            Assert.True(await window.Session.SaveAsync(),window.Session.Message);
            window.Roster.SelectInitialPositions=null;
            Assert.True(await window.Roster.OpenMonthAsync("2026-12"),window.Roster.Message);
            window.Navigate("Roster");
            var page=Assert.IsType<SimpleRosterPage>(((ContentControl)window.FindName("PageHost")).Content);
            await page.Ready;
            Assert.True(window.Roster.NeedsStartBasisReview);
            Assert.Equal(I("C"),window.Session.Positions.QueueNext[I("week")]);
            Assert.Equal(I("C"),window.Roster.Draft!.Snapshot.OpeningPositions.QueueNext[I("week")]);
            Assert.Equal("이번 초안은 가상C부터",UiThread.Find<TextBlock>(window,"DraftNextTurn_"+I("week")).Text);
            Assert.Equal("권장 가상A",UiThread.Find<TextBlock>(window,"TurnDetails_"+I("week")).Text);

            const string reason="저장한 순번은 가상C(퇴사)를 건너뛰고 가상D부터입니다.";
            if(button is null)
            {
                var detail=Assert.IsType<string>(UiThread.Find<TextBlock>(window,"TurnDetails_"+I("week")).ToolTip);
                Assert.Contains("저장한 차례 가상C",detail);
                Assert.Contains(reason,detail);
                return;
            }

            var config=Path.Combine(window.Session.Root,"configuration.json");
            var draft=Path.Combine(window.Session.Root,"drafts/2026-12.json");
            var saved=await File.ReadAllBytesAsync(config);
            var before=await File.ReadAllBytesAsync(draft);
            UiThread.Click(window,button);
            await MonthlyQueueUiTests.WaitForDialog(window,page);
            var choice=UiThread.Find<ComboBox>(window,prefix+"Next_"+I("week"));
            Assert.Equal(I("A"),choice.SelectedValue);
            Assert.Equal(new[]{"A","B","D","E"}.Select(I),choice.Items.Cast<object>().Select(option=>
                (string)option.GetType().GetProperty("Id")!.GetValue(option)!));
            Assert.Equal(reason,UiThread.Find<TextBlock>(window,prefix+"Skip_"+I("week")).Text);
            Assert.Equal("저장한 차례 가상C · 이번 권장 시작 가상A",UiThread.Find<TextBlock>(window,prefix+"BasisDetail_"+I("week")).Text);
            UiThread.Click(window,"ModalCancel");
            await page.LastOperation;
            Assert.Equal(saved,await File.ReadAllBytesAsync(config));
            Assert.Equal(before,await File.ReadAllBytesAsync(draft));
        }
        finally { if(AppModal.IsOpen(window))UiThread.Click(window,"ModalCancel");window.Close(); }
    });
}
