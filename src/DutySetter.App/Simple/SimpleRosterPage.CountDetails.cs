using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using DutySetter.App.Views;
using DutySetter.Domain.Calendar;
using DutySetter.Domain.Model;
using DutySetter.Domain.Rules;

namespace DutySetter.App.Simple;

public sealed partial class SimpleRosterPage
{
    private readonly Border countDetailsCard = FlowUi.Id(new Border { Visibility = Visibility.Collapsed }, "CountDetailsCard");
    private readonly Button countDetailsLink;
    private string? countDetailsMonth, countDetailsWorker;

    private void OpenCountDetails()
    {
        if (vm.Draft is not { } draft) return;
        ClearEditor();
        countDetailsMonth = draft.YearMonth;
        countDetailsCard.Visibility = Visibility.Visible;
        ApplyRosterFrame();
        RenderCountDetails(draft);
    }

    private void CloseCountDetails()
    {
        countDetailsCard.Visibility = Visibility.Collapsed;
        ApplyRosterFrame();
        countDetailsLink.Focus();
    }

    private void RenderCountDetails(DraftRoster draft)
    {
        var settings = draft.Snapshot.Settings;
        var names = WorkerLabels.For(settings.Workers);
        var first = DayResolver.MonthStart(draft.YearMonth);
        var last = first.AddMonths(1).AddDays(-1);
        var assignments = draft.Cells.Where(c => c.State == CellState.Shift && c.Date >= first && c.Date <= last).ToArray();
        var shifts = assignments.ToLookup(c => c.WorkerId);
        var people = countPeople.Where(entry => countRows.ContainsKey(entry.Person.Id)).Select(entry => entry.Person).ToArray();
        int max = Math.Max(1, people.Select(p => shifts[p.Id].Count()).DefaultIfEmpty().Max());
        if (!people.Any(p => p.Id == countDetailsWorker))
            countDetailsWorker = people.FirstOrDefault()?.Id;

        var close = SimpleUi.Button("CloseCountDetails", "닫기", CloseCountDetails);
        close.SetResourceReference(StyleProperty, "GhostButton");
        var header = new DockPanel { Margin = new(0, 0, 0, 10) };
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);
        header.Children.Add(SimpleUi.Copy("이번 달 근무 횟수", 20, true));
        var body = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        body.Children.Add(header);

        var columns = new Grid();
        columns.ColumnDefinitions.Add(new() { Width = new(2, GridUnitType.Star) });
        columns.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        var list = new StackPanel();
        var detail = new StackPanel();
        var table = new DockPanel { Margin = new(0, 0, 16, 0) };
        var titles = SimpleUi.TableHeading(CountDetailColumns("이름", "고정", "순번", "합계", SimpleUi.Copy("횟수 비교", 13, true)));
        DockPanel.SetDock(titles, Dock.Top);
        table.Children.Add(titles);
        table.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        columns.Children.Add(table);
        var detailSurface = new Border { Background = SimpleUi.Tone("SummarySurface"), CornerRadius = new(12), Padding = new(16),
            Child = new ScrollViewer { Content = detail, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } };
        Grid.SetColumn(detailSurface, 1);
        columns.Children.Add(detailSurface);
        body.Children.Add(columns);

        var rows = new Dictionary<string, Button>(StringComparer.Ordinal);
        foreach (var person in people)
        {
            int total = shifts[person.Id].Count();
            int fixedCount = shifts[person.Id].Count(c => c.CountsAsFixed);
            var meter = new Grid { Height = 6, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 8, 0) };
            meter.ColumnDefinitions.Add(new() { Width = new(total, GridUnitType.Star) });
            meter.ColumnDefinitions.Add(new() { Width = new(max - total, GridUnitType.Star) });
            var track = new Border { Background = SimpleUi.Tone("Track"), CornerRadius = new(3) };
            Grid.SetColumnSpan(track, 2);
            meter.Children.Add(track);
            if (total > 0) meter.Children.Add(new Border { Background = SimpleUi.Tone("Bar"), CornerRadius = new(3) });
            var row = SimpleUi.Button("CountDetails_" + person.Id, names[person.Id], () => ShowPerson(person.Id));
            row.SetResourceReference(StyleProperty, "GhostButton");
            row.Padding = new(0);
            row.Margin = new(0, 2, 0, 0);
            row.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            row.Content = CountDetailColumns(names[person.Id], $"{fixedCount}회", $"{total-fixedCount}회", $"{total}회", meter);
            rows.Add(person.Id, row);
            list.Children.Add(row);
        }

        void ShowPerson(string id)
        {
            countDetailsWorker = id;
            foreach (var (workerId, row) in rows) UiChrome.SetSelected(row, workerId == id);
            detail.Children.Clear();
            var assigned = shifts[id].OrderBy(c => c.Date).ToArray();
            var fixedDays = assigned.Where(c => c.CountsAsFixed).Select(c => c.Date).Distinct();
            var culture = CultureInfo.GetCultureInfo("ko-KR");
            detail.Children.Add(SimpleUi.Copy(names[id], 19, true));
            detail.Children.Add(SimpleUi.Copy($"고정 {assigned.Count(c => c.CountsAsFixed)}회 · 순번 {assigned.Count(c => !c.CountsAsFixed)}회"));
            detail.Children.Add(CountDetailTitle("고정 배정일"));
            var dates = string.Join(" · ", fixedDays.Select(d => d.ToString("M'/'d (ddd)", culture)));
            detail.Children.Add(FlowUi.Id(SimpleUi.Copy(dates.Length > 0 ? dates : "고정 배정이 없습니다."), "CountFixedDates"));
            detail.Children.Add(CountDetailTitle("고정 담당 대체"));
            var covered = assignments.Where(c => c.FixedReplacementFor == id).GroupBy(c => c.Date).OrderBy(g => g.Key)
                .Select(g => $"{DisplayNames.Date(g.Key)} · {string.Join(" · ", g.Select(c => names[c.WorkerId!]).Distinct())} 님이 순번으로 맡았습니다.");
            var substitutions = string.Join("\n", covered);
            detail.Children.Add(FlowUi.Id(SimpleUi.Copy(substitutions.Length > 0 ? substitutions : "대체 배정이 없습니다."), "CountReplacementDates"));
        }

        if (countDetailsWorker is { } selected) ShowPerson(selected);
        var tip = SimpleUi.Copy("같이 근무한 두 사람은 각자 1회로 셉니다.", 12);
        tip.Foreground = SimpleUi.Tone("TextSecondary");
        tip.Margin = new(0, 12, 0, 0);
        DockPanel.SetDock(tip, Dock.Bottom);
        body.Children.Insert(1, tip);
        countDetailsCard.SetResourceReference(StyleProperty, "RaisedCard");
        countDetailsCard.Margin = new(0);
        countDetailsCard.Child = body;
    }

    private static Grid CountDetailColumns(string name, string fixedCount, string turnCount, string total, UIElement comparison)
    {
        var row = new Grid { MinHeight = 34, Margin = new(12, 0, 12, 0) };
        foreach (double width in new[] { 2d, 1, 1, 1, 1.4 }) row.ColumnDefinitions.Add(new() { Width = new(width, GridUnitType.Star) });
        string[] values = [name, fixedCount, turnCount, total];
        for (int i = 0; i < values.Length; i++)
        {
            var label = SimpleUi.Copy(values[i], 13, i == 3);
            label.VerticalAlignment = VerticalAlignment.Center;
            label.TextWrapping = TextWrapping.NoWrap;
            label.TextTrimming = TextTrimming.CharacterEllipsis;
            Grid.SetColumn(label, i);
            row.Children.Add(label);
        }
        Grid.SetColumn(comparison, 4);
        row.Children.Add(comparison);
        return row;
    }

    private static TextBlock CountDetailTitle(string value)
    {
        var title = SimpleUi.Copy(value, 14, true);
        title.Margin = new(0, 16, 0, 6);
        return title;
    }
}
