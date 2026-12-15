using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using Microsoft.Win32;
using DutySetter.App.ViewModels;
using DutySetter.Domain.Model;
using DutySetter.Output;
using DutySetter.Output.Layout;
using DutySetter.Output.Pdf;
using PageOrientation = DutySetter.Domain.Model.PageOrientation;

namespace DutySetter.App.Views;
public partial class OutputPage : UserControl
{
    private readonly RosterViewModel vm;
    private readonly TextBox title;
    private readonly ComboBox layout, paper, orientation;
    private readonly Dictionary<string, TextBox> colors = [];
    private readonly TextBlock status;
    private readonly DocumentViewer preview;
    private bool loading;
    public bool HasPendingInputs { get; private set; }
    public bool IsBusy { get; private set; }
    public Task Ready { get; }
    public Task LastOperation { get; private set; } = Task.CompletedTask;
    public OutputModel? Model { get; private set; }
    public OutputDocument? Pages { get; private set; }
    public FixedDocument? PreviewDocument => preview.Document as FixedDocument;
    public Func<string, string?> SelectSavePath { get; set; }
    public Func<OutputModel, Task> PrintAction { get; set; }
    public Func<OutputModel, OutputDocument> LayoutOperation { get; set; } = model => PageLayouter.Layout(model);
    public OutputPage(RosterViewModel vm, Action<string> navigate)
    {
        InitializeComponent(); this.vm = vm;
        SelectSavePath = extension => {
            var dialog = new SaveFileDialog { FileName = vm.YearMonth + "-근무표." + extension, DefaultExt = "." + extension,
                Filter = extension.ToUpperInvariant() + " 파일|*." + extension, OverwritePrompt = true };
            return dialog.ShowDialog() == true ? dialog.FileName : null;
        };
        PrintAction = PrintWithDialogAsync;
        Body.Children.Add(FlowUi.Text("확정·출력", 24)); Body.Children.Add(FlowUi.Text("제목과 출력 모양을 확인한 뒤 저장하거나 인쇄하세요. Excel 파일에는 달력형과 사람별 시트가 함께 들어갑니다."));
        var actions = new WrapPanel(); actions.Children.Add(FlowUi.Button("OutputReview", "수정 화면", () => navigate("Roster")));
        actions.Children.Add(FlowUi.Button("OutputUnconfirm", "확정 해제", () => Run(async () => { if (await vm.UnconfirmAsync()) await RefreshAsync(); }))); Body.Children.Add(actions);
        status = FlowUi.Id(FlowUi.Text(""), "OutputStatus"); Body.Children.Add(status);
        title = FlowUi.Id(new TextBox { Text = vm.Draft?.Output.Title ?? "", Width = 320, Margin = new(0, 0, 8, 8) }, "OutputTitle");
        var o = vm.Draft?.Output;
        layout = FlowUi.Choice("OutputLayout", [("Calendar", "달력형"), ("PersonDay", "사람×날짜")], (o?.Layout ?? OutputLayout.Calendar).ToString());
        paper = FlowUi.Choice("OutputPaper", [("A4", "A4"), ("A3", "A3")], (o?.Paper ?? PaperKind.A4).ToString());
        orientation = FlowUi.Choice("OutputOrientation", [("Landscape", "가로"), ("Portrait", "세로")], (o?.Orientation ?? PageOrientation.Landscape).ToString());
        var row = new WrapPanel(); foreach (var element in new FrameworkElement[] { title, layout, paper, orientation }) row.Children.Add(element); Body.Children.Add(row);
        var colorPanel = new WrapPanel();
        if (vm.Draft is { } draft) foreach (var shift in draft.Snapshot.Settings.ShiftTypes)
        {
            var box = FlowUi.Id(new TextBox { Text = draft.Output.ColorOverrides.GetValueOrDefault(shift.Id) ?? shift.Color, Width = 95, Margin = new(0, 0, 16, 8) }, "OutputColor_" + shift.Id);
            colors[shift.Id] = box; var column = new StackPanel { Width = 200 }; column.Children.Add(FlowUi.Text(shift.Name, 12)); column.Children.Add(box); colorPanel.Children.Add(column);
            box.TextChanged += (_, _) => { if (!loading) HasPendingInputs = true; };
        }
        Body.Children.Add(new Expander { Header = "이 달의 근무 유형 색상", Content = colorPanel });
        Body.Children.Add(FlowUi.Button("ApplyOutput", "미리보기 반영·저장", () => Run(ApplyAsync)));
        preview = FlowUi.Id(new DocumentViewer { Height = 450, Background = System.Windows.Media.Brushes.WhiteSmoke }, "OutputPreview");
        preview.Loaded += (_, _) => preview.FitToWidth();
        preview.CommandBindings.Add(new CommandBinding(ApplicationCommands.Print, (_, e) => { e.Handled = true; Run(PrintAsync); }, (_, e) => { e.CanExecute = vm.Draft is not null && !IsBusy; e.Handled = true; }));
        Body.Children.Add(preview);
        var exports = new WrapPanel();
        foreach (var ext in new[] { "xlsx", "pdf", "xps" }) exports.Children.Add(FlowUi.Button("Export_" + ext, ext.ToUpperInvariant() + " 저장", () => Run(async () => {
            var path = SelectSavePath(ext); if (path is not null) await ExportAsync(ext, path);
        })));
        exports.Children.Add(FlowUi.Button("PrintOutput", "인쇄", () => Run(PrintAsync), true)); Body.Children.Add(exports);
        title.TextChanged += (_, _) => { if (!loading) HasPendingInputs = true; };
        foreach (var box in new[] { layout, paper, orientation }) box.SelectionChanged += (_, _) => { if (!loading) HasPendingInputs = true; };
        Ready = ExecuteAsync(RefreshAsync);
    }
    private void Run(Func<Task> work)
    {
        if (IsBusy) return;
        LastOperation = ExecuteAsync(work);
    }
    private async Task ExecuteAsync(Func<Task> work)
    {
        IsBusy = true; Body.IsEnabled = false;
        try { await work(); }
        catch (Exception ex) { status.Text = "출력하지 못했습니다. " + ex.Message; }
        finally { IsBusy = false; Body.IsEnabled = true; }
    }
    private OutputOptions Options() => new(Enum.Parse<OutputLayout>(FlowUi.Value(layout)!), Enum.Parse<PaperKind>(FlowUi.Value(paper)!),
        Enum.Parse<PageOrientation>(FlowUi.Value(orientation)!), title.Text, colors.ToDictionary(p => p.Key, p => p.Value.Text.Trim()));
    public async Task ApplyAsync()
    {
        if (vm.Draft is null) { status.Text = "먼저 근무표를 만들거나 저장한 달을 불러와 주세요."; return; }
        var model=OutputModel.Create(vm.Draft,vm.Confirmed is not null,Options());
        var pages=await Task.Run(()=>LayoutOperation(model));
        var document=FixedDocumentRenderer.Create(pages);
        if (!await vm.SaveOutputAsync(model.Options)) { status.Text = vm.Message; return; }
        CommitPreview(model,pages,document);HasPendingInputs=false;
    }
    private async Task RefreshAsync()
    {
        if (vm.Draft is null) { status.Text = "이 달의 근무표가 없습니다. 만들기에서 달을 골라 주세요."; return; }
        var model = OutputModel.Create(vm.Draft, vm.Confirmed is not null);
        var pages = await Task.Run(() => LayoutOperation(model));
        var document = FixedDocumentRenderer.Create(pages);
        CommitPreview(model,pages,document);
    }
    private void CommitPreview(OutputModel model,OutputDocument pages,FixedDocument document)
    {
        Model=model;Pages=pages;preview.Document=document;
        if (preview.IsLoaded) preview.FitToWidth();
        status.Text = Model.Status + " · " + Pages.Pages.Count + "쪽 · " + vm.Message;
        // Reflect normalization (including empty-title default) without flagging programmatic updates.
        loading = true; title.Text = model.Options.Title ?? ""; loading = false;
    }
    public async Task ExportAsync(string extension, string path)
    {
        if (HasPendingInputs) await ApplyAsync();
        if (HasPendingInputs || Model is null || Pages is null) return;
        switch (extension)
        {
            case "pdf": await Task.Run(() => PdfRenderer.Save(Pages, path)); break;
            case "xlsx": await Task.Run(() => XlsxRenderer.Save(Model, path)); break;
            case "xps": FixedDocumentRenderer.Save(FixedDocumentRenderer.Create(Pages), path); break;
            default: throw new ArgumentException("지원하지 않는 출력 파일입니다.");
        }
        status.Text = Model.Status + " · 저장했습니다: " + path;
    }
    private async Task PrintAsync()
    {
        if (HasPendingInputs) await ApplyAsync();
        if (!HasPendingInputs && Model is not null) await PrintAction(Model);
    }
    public static Task PrintWithDialogAsync(OutputModel model)
    {
        var dialog = new PrintDialog { PrintTicket = new PrintTicket {
            PageMediaSize = new(model.Options.Paper == PaperKind.A4 ? PageMediaSizeName.ISOA4 : PageMediaSizeName.ISOA3),
            PageOrientation = model.Options.Orientation == DutySetter.Domain.Model.PageOrientation.Landscape ? System.Printing.PageOrientation.Landscape : System.Printing.PageOrientation.Portrait } };
        if (dialog.ShowDialog() != true) return Task.CompletedTask;
        var ticket = dialog.PrintTicket; var name = ticket.PageMediaSize?.PageMediaSizeName;
        if (name is not (PageMediaSizeName.ISOA4 or PageMediaSizeName.ISOA3)) throw new InvalidOperationException("A4 또는 A3 용지를 선택해 주세요.");
        var options = model.Options with { Paper = name == PageMediaSizeName.ISOA3 ? PaperKind.A3 : PaperKind.A4,
            Orientation = ticket.PageOrientation == System.Printing.PageOrientation.Portrait ? DutySetter.Domain.Model.PageOrientation.Portrait : DutySetter.Domain.Model.PageOrientation.Landscape };
        var actual = model with { Options = options }; var area = dialog.PrintQueue.GetPrintCapabilities(ticket).PageImageableArea;
        var basePage = PageLayouter.Layout(actual).Pages[0];
        var margins = area is null ? PageMargins.Default : PageMargins.ForPrinter(area.OriginWidth * .75, area.OriginHeight * .75,
            basePage.Width - (area.OriginWidth + area.ExtentWidth) * .75, basePage.Height - (area.OriginHeight + area.ExtentHeight) * .75);
        dialog.PrintDocument(FixedDocumentRenderer.Create(PageLayouter.Layout(actual, margins)).DocumentPaginator, model.Title);
        return Task.CompletedTask;
    }
}
