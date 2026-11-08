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
        var page = SamplePage.Create(); var doc = FixedDocumentRenderer.Create(page); window.Preview.Document = doc;
        await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        FixedDocumentRenderer.Save(doc, Path.Combine(output, "한글-미리보기.xps"));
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
