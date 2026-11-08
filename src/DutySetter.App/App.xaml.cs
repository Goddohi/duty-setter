using System.Windows;
namespace DutySetter.App;
public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var window = new MainWindow(); MainWindow = window; window.Show();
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
