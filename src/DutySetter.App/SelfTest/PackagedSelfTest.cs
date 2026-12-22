using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using DutySetter.App.Simple;
using DutySetter.App.Views;
using DutySetter.Engine;
using DutySetter.Engine.Fairness;
using DutySetter.Output;
using DutySetter.Output.Pdf;
using DutySetter.Domain.Model;
using DutySetter.Engine.Ports;
namespace DutySetter.App.SelfTest;
public static class PackagedSelfTest
{
    public static async Task RunAsync(MainWindow window, string output)
    {
        Directory.CreateDirectory(output);
        var settingsStore = new DutySetter.Storage.JsonStore(Path.Combine(output,"설정-저장시험"));
        var priorSession = await settingsStore.LoadAsync<DutySetter.Domain.Model.RosterSnapshot>("configuration.json");
        var settings = DutySetter.Domain.Defaults.DefaultSettings.Create() with { Workers = [new(Guid.NewGuid().ToString(),"한글 설정 재시작",0,false,[],null,null)] };
        var positions = new DutySetter.Domain.Model.StartPositions(new Dictionary<string,IReadOnlyDictionary<string,DutySetter.Domain.Model.TrackPosition>>(),new Dictionary<string,string>(),new Dictionary<string,IReadOnlyList<DutySetter.Domain.Model.DeferredTurn>>());
        var snapshot = new DutySetter.Domain.Model.RosterSnapshot(settings,positions,[],1,new([],[]));
        await settingsStore.SaveAsync("configuration.json",snapshot);
        await settingsStore.SaveAsync("configuration.json",snapshot with {Seed=2});
        var restored = await new DutySetter.Storage.JsonStore(settingsStore.Root).LoadAsync<DutySetter.Domain.Model.RosterSnapshot>("configuration.json");
        if(restored.Value?.Seed!=2 || restored.Value.Settings.Workers[0].Name!="한글 설정 재시작") throw new InvalidOperationException("설정 저장·재시작 self-test 실패");
        await File.WriteAllTextAsync(Path.Combine(output,"storage-observations.json"),JsonSerializer.Serialize(new {schemaVersion=restored.Value.Settings.SchemaVersion,koreanName=restored.Value.Settings.Workers[0].Name,backup=File.Exists(Path.Combine(settingsStore.Root,"configuration.json.bak")),previousSessionLoaded=priorSession.Value?.Settings.Workers.FirstOrDefault()?.Name=="한글 설정 재시작"}));
        var page = await OutputSelfTest.RunAsync(window, output);
        await VerifyPrintPreviewAsync(window,output);
        var doc = FixedDocumentRenderer.Create(page); window.Preview.Document = doc; window.Preview.Visibility = Visibility.Visible;
        await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        var xpsPath = Path.Combine(output, "한글-미리보기.xps");
        // The XPS writer cannot append to an existing package; preserve the previous self-test artifact.
        if (File.Exists(xpsPath)) File.Move(xpsPath, xpsPath + ".previous", true);
        FixedDocumentRenderer.Save(doc, xpsPath);
        FixedDocumentRenderer.SavePreview(doc, Path.Combine(output, "wpf-preview.png"));
        var uiThread = Environment.CurrentManagedThreadId; int workerThread = 0; var intervals = new List<double>();
        var clock = Stopwatch.StartNew(); double last = clock.Elapsed.TotalMilliseconds;
        var heartbeat=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var timer = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(20) };
        timer.Tick += (_, _) =>
        {
            var now=clock.Elapsed.TotalMilliseconds;intervals.Add(now-last);last=now;
            if(intervals.Count>=10)heartbeat.TrySetResult();
        };
        timer.Start();
        int value;
        CancellationObservation cancellation;
        try
        {
            var generationInput=GenerationInput();
            var generated=await Task.Run(()=>
            {
                workerThread=Environment.CurrentManagedThreadId;
                return Generator.Generate(generationInput);
            });
            if(generated.Draft is null)throw new InvalidOperationException("실제 생성 엔진 self-test 실패");
            value=generated.Draft.Cells.Count;
            cancellation=await VerifyCancellationAsync(window.Dispatcher,generationInput,clock);
            await heartbeat.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally{timer.Stop();}
        ThreadPool.GetMaxThreads(out int maxWorkerThreads,out _);
        var modules = Process.GetCurrentProcess().Modules.Cast<ProcessModule>().Select(m => m.FileName).ToArray();
        var assemblies = AppDomain.CurrentDomain.GetAssemblies().Where(a => !a.IsDynamic).Select(a => a.Location).Where(p => p.Length > 0).ToArray();
        var report = new { executable = Environment.ProcessPath, baseDirectory = AppContext.BaseDirectory, runtime = Environment.Version.ToString(), uiThread, workerThread,
            returnThread = Environment.CurrentManagedThreadId, value, canceled=cancellation.Status==GenerationStatus.CANCELLED,
            cancelMs=cancellation.ResponseMs, intervals, modules, assemblies,
            cancelRequestedAtMs=cancellation.RequestedAtMs, cancelCompletedAtMs=cancellation.CompletedAtMs,
            cancelStatus=cancellation.Status.ToString(), cancelDraftProduced=cancellation.DraftProduced,
            cancelSearchNodes=cancellation.SearchNodes, completedBeforeCancel=cancellation.CompletedBeforeCancel, maxWorkerThreads,
            previewLoaded = window.IsLoaded && window.Preview.Document != null };
        await File.WriteAllTextAsync(Path.Combine(output, "observations.json"), JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        await File.WriteAllTextAsync(Path.Combine(output, "page.json"), JsonSerializer.Serialize(page, new JsonSerializerOptions { WriteIndented = true }));
    }

    private sealed record CancellationObservation(double RequestedAtMs,double CompletedAtMs,double ResponseMs,
        GenerationStatus Status,bool DraftProduced,long SearchNodes,bool CompletedBeforeCancel);

    private sealed class SearchCheckpoint(Action firstNode) : IFairnessSolver
    {
        public SolveOutcome Solve(SolveRequest request,CancellationToken token)=>new BacktrackingSolver().Solve(request,token,firstNode);
    }

    private static async Task<CancellationObservation> VerifyCancellationAsync(Dispatcher dispatcher,GenerateInput input,Stopwatch clock)
    {
        using var cts=new CancellationTokenSource();
        double? requestedAt=null;
        bool completedBeforeCancel=false;
        Task<(GenerateResult Result,double CompletedAt)>? work=null;
        // The UI requests cancellation while the real solver is at its first node.
        // Dispatcher work is independent of the only worker when the pool is capped at one.
        var solver=new SearchCheckpoint(()=>dispatcher.Invoke(()=>
        {
            completedBeforeCancel=work?.IsCompleted??false;
            requestedAt=clock.Elapsed.TotalMilliseconds;
            cts.Cancel();
        },DispatcherPriority.Send));
        work=Task.Run(()=>
        {
            var result=Generator.Generate(input with {Budget=new(Nodes:2000000,LocalMoves:2000000)},solver,cts.Token);
            return (result,clock.Elapsed.TotalMilliseconds);
        });
        var (result,completedAt)=await work;
        long nodes=result.Trace?.Nodes??0;
        bool draftProduced=result.Draft is not null;
        if(requestedAt is not { } requested||completedBeforeCancel||completedAt<requested||
            result.Status!=GenerationStatus.CANCELLED||draftProduced||nodes==0)
            throw new InvalidOperationException($"실제 생성 엔진 취소 self-test 실패 ({result.Status}, 취소 요청 {requestedAt}, 완료 {completedAt}, " +
                $"요청 전 완료 {completedBeforeCancel}, 탐색 노드 {nodes}, 초안 생성 {draftProduced})");
        return new(requested,completedAt,clock.Elapsed.TotalMilliseconds-requested,result.Status,draftProduced,nodes,completedBeforeCancel);
    }

    private static async Task VerifyPrintPreviewAsync(MainWindow window,string output)
    {
        window.Navigate("Roster");
        await window.LastNavigation;
        var roster=(SimpleRosterPage)((ContentControl)window.FindName("PageHost")).Content;
        await roster.Ready;
        var path=Path.Combine(output,"버튼-벽걸이형.pdf");
        roster.Printing.SelectPdfPath=_=>path;
        Find<Button>(roster,"PrintRoster").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var preview=Find<PrintPreviewPanel>(window,"PrintPreviewPanel");
        try
        {
            await preview.LastUpdate;
            var prepared=preview.Prepared??throw new InvalidOperationException("인쇄 미리보기 self-test 실패");
            if(prepared.Settings is not {Form:PdfForm.Wall,Paper:PaperKind.A4,Orientation:PageOrientation.Landscape}||prepared.Pages.Count!=1)
                throw new InvalidOperationException("벽걸이형 기본 용지 self-test 실패");
            Find<ComboBox>(preview,"PdfOutputMethod").SelectedValue="Pdf";
            Find<Button>(preview,"SavePreviewPdf").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await preview.LastOperation;
            var exported=await File.ReadAllBytesAsync(path);
            if(!prepared.Bytes.AsSpan().SequenceEqual(exported))
                throw new InvalidOperationException("미리보기와 버튼 PDF 저장 결과가 다릅니다.");
            await File.WriteAllBytesAsync(Path.Combine(output,"버튼-벽걸이형.png"),prepared.Pages[0].Png);
        }
        finally
        {
            Find<Button>(preview,"ClosePrintPreview").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await roster.LastOperation;
        }
    }

    private static T Find<T>(DependencyObject parent,string id) where T:DependencyObject
    {
        return FindInTree<T>(parent,id)??throw new InvalidOperationException($"self-test에 필요한 화면 요소를 찾을 수 없습니다. {id}");
    }
    private static T? FindInTree<T>(DependencyObject parent,string id) where T:DependencyObject
    {
        if(parent is T value&&AutomationProperties.GetAutomationId(value)==id)return value;
        foreach(var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())
            if(FindInTree<T>(child,id) is { } match)return match;
        return null;
    }

    private static GenerateInput GenerationInput()
    {
        var workers = Enumerable.Range(0, 30).Select(i => new Worker(new Guid(i + 1, 0, 0, new byte[8]).ToString(), "근무자" + i, i, false, [], null, null)).ToArray();
        ShiftType[] shifts = [new(new Guid(1001, 0, 0, new byte[8]).ToString(), "모닝", "모", 8, new(6, 0), new(14, 0), "#55AAFF", false), new(new Guid(1002, 0, 0, new byte[8]).ToString(), "나이트", "나", 10, new(22, 0), new(6, 0), "#6688FF", false)];
        var s = DutySetter.Domain.Defaults.DefaultSettings.Create() with { Workers = workers, ShiftTypes = shifts, Mode = ScheduleMode.Fairness,
            Fairness = new(new(true, 1), new(true, 1), new(true, 1), new(true, 600)),
            DayClasses = Enum.GetValues<DayClass>().Select(c => new DayClassConfig(c, true)).ToArray(),
            Rules = [new("FAIRNESS", RuleKind.Fairness, true, Severity.Recommended, new NoParams()),
                new("DAILY_STAFFING", RuleKind.DailyStaffing, true, Severity.Required, new DailyStaffingParams(Enum.GetValues<DayClass>().SelectMany(c => shifts.Select(t => new StaffingDemand(c, null, t.Id, 8))).ToArray()))] };
        return new("2026-12", s, Seed: 42);
    }
}
