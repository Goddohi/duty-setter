using System.Text.Json;
using DutySetter.Domain.Defaults;
using DutySetter.Domain.Model;
using DutySetter.Output;
using DutySetter.Output.Layout;
using DutySetter.Output.Pdf;
using DutySetter.App.Views;

namespace DutySetter.App.SelfTest;
public static class OutputSelfTest
{
    public static string Id(int n) => new Guid(n, 0, 0, new byte[8]).ToString();
    public static async Task<OutputDocument> RunAsync(MainWindow window, string directory, bool extended = false)
    {
        // F-OWN is a historical generic-engine oracle; keep its stored same-day semantics.
        var previousTransform=window.Session.SaveTransform;var previousGenerator=window.Roster.GenerateOperation;window.Session.SaveTransform=static value=>value;window.Roster.GenerateOperation=DutySetter.Engine.Generator.Generate;
        try {
        string[] names = ["김하늘", "박지훈", "이서연", "최유진", "정하늘"];
        var s = DefaultSettings.Create() with {
            Workers = names.Select((name, i) => new Worker(Id(i + 1), name, i, false, [], null, null)).ToArray(),
            ShiftTypes = [new(Id(1001), "평일당직", "평", 8, new(9, 0), new(17, 0), "#CDE8FA", false),
                new(Id(1002), "토요일당직", "토", 8, new(9, 0), new(17, 0), "#DCEBDE", false)],
            Tracks = [new(Id(2001), "평일 순번", [DayClass.Weekday], TrackForm.Queue, [], [], Enumerable.Range(1,5).Select(Id).ToArray(), Id(1001), 1, LeaveTurnPolicy.LoseTurn),
                new(Id(2002), "토요일 순번", [DayClass.Saturday], TrackForm.Queue, [], [], Enumerable.Range(1,5).Select(Id).ToArray(), Id(1002), 1, LeaveTurnPolicy.LoseTurn)]
        };
        var opening = new StartPositions(new Dictionary<string,IReadOnlyDictionary<string,TrackPosition>>(),
            new Dictionary<string,string> { [Id(2001)] = Id(1), [Id(2002)] = Id(4) }, new Dictionary<string,IReadOnlyList<DeferredTurn>>());
        if(extended)
        {
            s=s with {Workers=s.Workers.Select(w=>w.Id==Id(3)?w with {EmploymentStart=new DateOnly(2026,12,3)}:w).ToArray(),
                Tracks=s.Tracks.Select(t=>t.Id==Id(2001)?t with {LeaveTurnPolicy=LeaveTurnPolicy.ReturnFirst}:t).ToArray(),
                Rules=s.Rules.Select(r=>r.Kind==RuleKind.Unavailable?r with {Enabled=true,Severity=Severity.Required}:r).Append(new RuleConfig(Id(3001),RuleKind.WorkRelation,true,Severity.Required,new WorkRelationParams(RelationKind.Together,Id(1),Id(2),new(2026,12,1),new(2026,12,1)))).ToArray(),
                DateExceptions=[new(new(2026,12,24),DateExceptionKind.Off,[],[])]};
            opening=opening with {QueueDeferred=new Dictionary<string,IReadOnlyList<DeferredTurn>>{[Id(2001)]=[new(Id(2),new(2026,11,30),1)]}};
        }
        if (!window.Session.Change(s, opening) || !await window.Session.SaveAsync()) throw new InvalidOperationException(window.Session.Message);
        window.ConfirmUnsavedChanges = _ => true;
        if (!await window.Roster.OpenMonthAsync("2026-12") || !window.Roster.AcceptPositions(opening) || !await window.Roster.GenerateAsync()) throw new InvalidOperationException(window.Roster.Message);
        if (window.Roster.Draft!.Cells.Count != (extended?25:26) || window.Roster.Draft.Cells.Any(c => c.Date == new DateOnly(2026,12,25))) throw new InvalidOperationException("F-OWN 실제 생성 계약 실패");
        var changed = window.Roster.Draft.Cells.Single(c => c.Date == new DateOnly(2026,12,2));
        if (!await window.Roster.EditAsync(changed, changed with { WorkerId = Id(3) })) throw new InvalidOperationException(window.Roster.Message);
        if(extended){var missing=window.Roster.Draft!.Cells.Single(c=>c.Date==new DateOnly(2026,12,3));if(!await window.Roster.EditAsync(missing,missing with {WorkerId=null,State=CellState.Unfilled}))throw new InvalidOperationException(window.Roster.Message);}
        if(!await window.Roster.ConfirmAsync())throw new InvalidOperationException(window.Roster.Message);
        // Live settings intentionally diverge: historical export must use the confirmed snapshot.
        window.Session.Change(window.Session.Current with { Workers = window.Session.Current.Workers.Select(w => w with { Name = "변경된" + w.Name }).ToArray(),
            ShiftTypes = window.Session.Current.ShiftTypes.Select(t => t with { Color = "#FF0000" }).ToArray() });
        await window.Session.SaveAsync();
        if(extended)
        {
            var restarted=new DutySetter.App.ViewModels.SettingsViewModel(window.Session.Root);await restarted.LoadAsync();
            if(restarted.ReadOnly||restarted.Current.Workers[0].Name!="변경된김하늘"||!await window.Roster.OpenMonthAsync("2026-12"))throw new InvalidOperationException("복합 출력 재로드 실패");
            await File.WriteAllTextAsync(Path.Combine(directory,"golden-extended.flag"),"T52 fixed exception/period/relation/deferred case");
        }
        OutputDocument? calendar = null;
        foreach (var layout in Enum.GetValues<OutputLayout>())
        {
            var options = window.Roster.Draft.Output with { Layout = layout };
            if (!await window.Roster.SaveOutputAsync(options)) throw new InvalidOperationException(window.Roster.Message);
            // The simple shell has four menus. Keep renderer/self-test contracts without restoring the removed menu.
            var page = new OutputPage(window.Roster, _ => { }); await page.Ready;
            string prefix = layout == OutputLayout.Calendar ? "한글" : "사람별";
            await page.ExportAsync("pdf", Path.Combine(directory, prefix + "-근무표.pdf"));
            await page.ExportAsync("xlsx", Path.Combine(directory, prefix + "-근무표.xlsx"));
            await page.ExportAsync("xps", Path.Combine(directory, prefix + "-미리보기.xps"));
            await File.WriteAllTextAsync(Path.Combine(directory, layout == OutputLayout.Calendar ? "page.json" : "사람별-page.json"), JsonSerializer.Serialize(page.Pages));
            if (layout == OutputLayout.Calendar) { calendar = page.Pages; await File.WriteAllTextAsync(Path.Combine(directory, "output-model.json"), JsonSerializer.Serialize(page.Model)); }
        }
        await File.WriteAllTextAsync(Path.Combine(directory, "confirmed.json"), JsonSerializer.Serialize(window.Roster.Confirmed, DutySetter.Storage.JsonStore.Options));
        return calendar!;
        }finally{window.Session.SaveTransform=previousTransform;window.Roster.GenerateOperation=previousGenerator;}
    }
}

