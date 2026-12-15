using System.Windows;
namespace DutySetter.App;
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var dataIndex = Array.IndexOf(e.Args, "--data-dir");
        var root = dataIndex >= 0 && dataIndex + 1 < e.Args.Length ? e.Args[dataIndex + 1] : null;
        var outputIndex = Array.IndexOf(e.Args, "--output");
        var selfTestOutput = outputIndex >= 0 && outputIndex + 1 < e.Args.Length ? e.Args[outputIndex + 1] : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DutySetter", "self-test");
        if (e.Args.Contains("--self-test") && root is null) root = Path.Combine(selfTestOutput, "실제-흐름");
        if (SystemParameters.HighContrast)
            foreach (var key in new[] { "AppBackground", "Surface", "NavigationBackground", "NavigationSelected", "WarningBackground" }) Resources[key] = SystemColors.WindowBrush;
        var window = new MainWindow(root, !e.Args.Contains("--self-test")); MainWindow = window; window.Show();
        if (e.Args.Contains("--self-test"))
        {
            var index = Array.IndexOf(e.Args, "--output");
            var output = index >= 0 && index + 1 < e.Args.Length ? e.Args[index + 1] : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DutySetter", "self-test");
            window.Loaded += async (_, _) =>
            {
                try { await SelfTest.PackagedSelfTest.RunAsync(window, output); Shutdown(0); }
                catch (Exception ex) { Directory.CreateDirectory(output); File.WriteAllText(Path.Combine(output, "error.txt"), ex.ToString()); Shutdown(1); }
            };
        }
    }
}
