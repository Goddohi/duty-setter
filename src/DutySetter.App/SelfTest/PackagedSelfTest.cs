using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using System.Windows.Threading;
using DutySetter.Engine;
using DutySetter.Output;
using DutySetter.Output.Pdf;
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
        var page = SamplePage.Create(); var doc = FixedDocumentRenderer.Create(page); window.Preview.Document = doc; window.Preview.Visibility = System.Windows.Visibility.Visible;
        await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        var xpsPath = Path.Combine(output, "한글-미리보기.xps");
        // The XPS writer cannot append to an existing package; preserve the previous self-test artifact.
        if (File.Exists(xpsPath)) File.Move(xpsPath, xpsPath + ".previous", true);
        FixedDocumentRenderer.Save(doc, xpsPath);
        FixedDocumentRenderer.SavePreview(doc, Path.Combine(output, "wpf-preview.png"));
        await Task.Run(() => { PdfRenderer.Save(page, Path.Combine(output, "한글-근무표.pdf")); XlsxRenderer.Save(Path.Combine(output, "한글-근무표.xlsx")); });
        var uiThread = Environment.CurrentManagedThreadId; int workerThread = 0; var intervals = new List<double>();
        var clock = Stopwatch.StartNew(); double last = clock.Elapsed.TotalMilliseconds;
        var timer = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(20) };
        timer.Tick += (_, _) => { var now = clock.Elapsed.TotalMilliseconds; intervals.Add(now - last); last = now; };
        timer.Start();
        long value = await Task.Run(() => { workerThread = Environment.CurrentManagedThreadId; return BackgroundProbe.Run(20000, CancellationToken.None); });
        using var cts = new CancellationTokenSource(); bool canceled = false;
        var work = Task.Run(() => BackgroundProbe.Run(int.MaxValue, cts.Token));
        await Task.Delay(500); var cancelClock = Stopwatch.StartNew(); cts.Cancel();
        try { await work; } catch (OperationCanceledException) { canceled = true; }
        var cancelMs = cancelClock.Elapsed.TotalMilliseconds;
        await Task.Delay(80); timer.Stop();
        var modules = Process.GetCurrentProcess().Modules.Cast<ProcessModule>().Select(m => m.FileName).ToArray();
        var assemblies = AppDomain.CurrentDomain.GetAssemblies().Where(a => !a.IsDynamic).Select(a => a.Location).Where(p => p.Length > 0).ToArray();
        var report = new { executable = Environment.ProcessPath, baseDirectory = AppContext.BaseDirectory, runtime = Environment.Version.ToString(), uiThread, workerThread,
            returnThread = Environment.CurrentManagedThreadId, value, canceled, cancelMs, intervals, modules, assemblies,
            previewLoaded = window.IsLoaded && window.Preview.Document != null };
        await File.WriteAllTextAsync(Path.Combine(output, "observations.json"), JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        await File.WriteAllTextAsync(Path.Combine(output, "page.json"), JsonSerializer.Serialize(page, new JsonSerializerOptions { WriteIndented = true }));
    }
}
