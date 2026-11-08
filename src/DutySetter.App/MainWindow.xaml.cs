using System.Windows;
using System.Windows.Input;
using DutySetter.Engine;
using DutySetter.Output;
namespace DutySetter.App;
public partial class MainWindow : Window
{
    private CancellationTokenSource? cancellation;
    public MainWindow()
    {
        InitializeComponent(); Preview.Document = FixedDocumentRenderer.Create(SamplePage.Create());
        // Step 1 preview only. Physical printing is a later manual gate.
        Preview.CommandBindings.Add(new CommandBinding(ApplicationCommands.Print, (_, e) => { e.Handled = true; Status.Text = "Step 1: XPS 인쇄 경로를 self-test에서 검증합니다."; }));
    }
    private async void Probe_Click(object sender, RoutedEventArgs e)
    {
        if (cancellation is not null) return;
        cancellation = new(); Status.Text = "작업 중 · 취소 가능";
        try { var value = await Task.Run(() => BackgroundProbe.Run(100000, cancellation.Token)); Status.Text = $"UI 복귀: {value}"; }
        catch (OperationCanceledException) { Status.Text = "취소 후 UI 복귀"; }
        finally { cancellation.Dispose(); cancellation = null; }
    }
    private void Cancel_Click(object sender, RoutedEventArgs e) => cancellation?.Cancel();
}
