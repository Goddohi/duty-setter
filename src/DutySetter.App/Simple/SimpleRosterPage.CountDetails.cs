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
        var types=ShiftEligibility.ActiveTypes(settings);
        var first = DayResolver.MonthStart(draft.YearMonth);
        var last = first.AddMonths(1).AddDays(-1);
        var assignments = draft.Cells.Where(c => c.State == CellState.Shift && c.Date >= first && c.Date <= last).ToArray();
        var shifts = assignments.ToLookup(c => c.WorkerId);
        bool showTypes=settings.Workers.Any(person=>person.AvailableShiftTypeIds is not null);
        var tableTypes=showTypes&&types.Count<=4?types:Array.Empty<ShiftType>();
        var people = countPeople.Where(entry => countRows.ContainsKey(entry.Person.Id)).Select(entry => entry.Person).ToArray();
        int max = Math.Max(1, people.Select(p => shifts[p.Id].Count()).DefaultIfEmpty().Max());
        if (!people.Any(p => p.Id == countDetailsWorker))
            countDetailsWorker = people.FirstOrDefault()?.Id;

        var close = SimpleUi.Button("CloseCountDetails", "닫기", CloseCountDetails);
        close.SetResourceReference(StyleProperty, "GhostButton");
        var header = new DockPanel { Margin = new(0, 0, 0, 10) };
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);
        var titlesRow=new StackPanel{Orientation=Orientation.Horizontal};
        titlesRow.Children.Add(SimpleUi.Copy("이번 달 근무 횟수",20,true));
        var size=FlowUi.Id(SimpleUi.Copy($"{people.Length}명",13),"CountDetailsPeople");
        size.Margin=new(12,0,0,0);size.VerticalAlignment=VerticalAlignment.Center;size.Foreground=SimpleUi.Tone("TextSecondary");
        titlesRow.Children.Add(size);header.Children.Add(titlesRow);
        var body = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        body.Children.Add(header);

        var columns = new Grid();
        columns.ColumnDefinitions.Add(new() { Width = new(2, GridUnitType.Star) });
        columns.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        var list = new StackPanel();
        var detail = new StackPanel();
        var table = new DockPanel { Margin = new(0, 0, 16, 0) };
        var titles = SimpleUi.TableHeading(tableTypes.Count>0
            ?TypeColumns(SimpleUi.Copy("이름",13,true),tableTypes.Select(type=>ShiftAvailabilityUi.Label(types,type)), "합계",SimpleUi.Copy("근무별 횟수",13,true))
            :CountDetailColumns("이름", "고정", "순번", "합계", SimpleUi.Copy("횟수 비교", 13, true)));
        DockPanel.SetDock(titles, Dock.Top);
        table.Children.Add(titles);
        if(showTypes)
        {
            var totals=tableTypes.Count>0?TypeColumns(SimpleUi.Copy("전체",13,true),
                tableTypes.Select(type=>assignments.Count(cell=>cell.ShiftTypeId==type.Id).ToString(CultureInfo.InvariantCulture)),
                $"{assignments.Length}회",new Border(),[..tableTypes.Select(type=>"CountGrandType_"+type.Id),"CountGrandTotal"]):CountDetailColumns("전체",
                $"{assignments.Count(cell=>cell.CountsAsFixed)}회",$"{assignments.Count(cell=>!cell.CountsAsFixed)}회",
                $"{assignments.Length}회",new Border(),totalId:"CountGrandTotal");
            var summary=new Border{Child=totals,Background=SimpleUi.Tone("SummarySurface"),CornerRadius=new(0,0,12,12)};
            DockPanel.SetDock(summary,Dock.Bottom);table.Children.Add(summary);
        }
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
            var badge=ShiftAvailabilityUi.Badge(types,person,"CountDetailsShiftBadge_"+person.Id);
            if(tableTypes.Count>0)
            {
                var counts=tableTypes.Select(type=>shifts[person.Id].Count(c=>c.ShiftTypeId==type.Id)).ToArray();
                var stacked=new Grid{Height=6,VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,8,0)};
                ShiftAvailabilityUi.DrawCounts(stacked,counts,max);
                row.Content=TypeColumns(ShiftAvailabilityUi.WithName(SimpleUi.Copy(names[person.Id],13,true),badge),
                    tableTypes.Select((type,index)=>counts[index]==0&&!ShiftEligibility.Allows(settings,person,type.Id)?"–":counts[index].ToString(CultureInfo.InvariantCulture)),
                    $"{total}회",stacked);
            }
            else
                row.Content = CountDetailColumns(names[person.Id], $"{fixedCount}회", $"{total-fixedCount}회", $"{total}회", meter,badge);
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
            var worker=settings.Workers.First(person=>person.Id==id);
            detail.Children.Add(ShiftAvailabilityUi.WithName(SimpleUi.Copy(names[id],19,true),
                ShiftAvailabilityUi.Badge(types,worker,"CountSelectedShiftBadge_"+id)));
            if(showTypes)
            {
                string days=worker.AvailableDays is null?"모든 요일":string.Concat(WeekdayText.Days.Where(worker.AvailableDays.Contains).Select(WeekdayText.Short));
                var condition=FlowUi.Id(SimpleUi.Copy((worker.BiweeklyStart is { } start?$"격주 ({start:M/d} 시작) · ":"")+
                    days+" · "+ShiftAvailabilityUi.Caption(types,worker.AvailableShiftTypeIds),13),"CountWorkCondition");
                condition.Foreground=SimpleUi.Tone("TextSecondary");condition.Margin=new(0,4,0,6);detail.Children.Add(condition);
            }
            detail.Children.Add(SimpleUi.Copy($"고정 {assigned.Count(c => c.CountsAsFixed)}회 · 순번 {assigned.Count(c => !c.CountsAsFixed)}회"));
            if(types.Count>0&&showTypes)
            {
                detail.Children.Add(CountDetailTitle("근무 유형별"));
                foreach(var type in types)
                {
                    int quantity=assigned.Count(c=>c.ShiftTypeId==type.Id);
                    string value=quantity==0&&!ShiftEligibility.Allows(settings,worker,type.Id)?"–":$"{quantity}회";
                    var item=new DockPanel();
                    var amount=FlowUi.Id(SimpleUi.Copy(value,13,true),"CountType_"+type.Id);
                    DockPanel.SetDock(amount,Dock.Right);item.Children.Add(amount);
                    item.Children.Add(SimpleUi.Copy(ShiftAvailabilityUi.Label(types,type),13));detail.Children.Add(item);
                }
                detail.Children.Add(CountDetailTitle("실제 근무일"));
                var worked=string.Join(" · ",assigned.Select(c=>c.Date).Distinct().Select(d=>d.ToString("M'/'d (ddd)",culture)));
                detail.Children.Add(FlowUi.Id(SimpleUi.Copy(worked.Length>0?worked:"배정된 근무가 없습니다."),"CountActualDates"));
            }
            detail.Children.Add(CountDetailTitle("고정 배정일"));
            var dates = string.Join(" · ", fixedDays.Select(d => d.ToString("M'/'d (ddd)", culture)));
            detail.Children.Add(FlowUi.Id(SimpleUi.Copy(dates.Length > 0 ? dates : "고정 배정이 없습니다."), "CountFixedDates"));
            detail.Children.Add(CountDetailTitle("고정 담당 대체"));
            var covered = assignments.Where(c => c.FixedReplacementFor == id).GroupBy(c => c.Date).OrderBy(g => g.Key)
                .Select(g => $"{DisplayNames.Date(g.Key)} · {string.Join(" · ", g.Select(c => names[c.WorkerId!]).Distinct())} 님이 순번으로 맡았습니다.");
            var substitutions = string.Join("\n", covered);
            detail.Children.Add(FlowUi.Id(SimpleUi.Copy(substitutions.Length > 0 ? substitutions : "대체 배정이 없습니다."), "CountReplacementDates"));
            if(showTypes&&Window.GetWindow(this) is MainWindow window&&session.Current.Workers.Any(person=>person.Id==id&&!person.Archived&&
                (!session.HideRetiredWorkers||!(person.EmploymentEnd<DateOnly.FromDateTime(DateTime.Today)))))
            {
                var open=SimpleUi.Button("CountOpenAvailability","근무 조건 보기",()=>window.OpenWorkerAvailability(id));
                open.HorizontalAlignment=HorizontalAlignment.Left;open.Margin=new(0,12,0,0);detail.Children.Add(open);
            }
        }

        if (countDetailsWorker is { } selected) ShowPerson(selected);
        var tip = SimpleUi.Copy("같이 근무한 두 사람은 각자 1회로 셉니다.", 12);
        tip.Foreground = SimpleUi.Tone("TextSecondary");
        tip.Margin = new(0, 12, 0, 0);
        DockPanel.SetDock(tip, Dock.Bottom);
        body.Children.Insert(1, tip);
        if(showTypes)
        {
            var note=SimpleUi.Copy("가능한 자리 안에서 횟수를 고르게 맞춥니다.  ·  – 근무 대상 아님",12);
            note.Foreground=SimpleUi.Tone("TextSecondary");note.Margin=new(0,4,0,0);
            DockPanel.SetDock(note,Dock.Bottom);body.Children.Insert(2,note);
        }
        countDetailsCard.SetResourceReference(StyleProperty, "RaisedCard");
        countDetailsCard.Margin = new(0);
        countDetailsCard.Child = body;
    }

    private static Grid TypeColumns(FrameworkElement name,IEnumerable<string> values,string total,FrameworkElement meter,
        IReadOnlyList<string>? valueIds=null)
    {
        var items=values.Append(total).ToArray();
        var row=new Grid{MinHeight=34,Margin=new(12,0,12,0)};
        row.ColumnDefinitions.Add(new(){Width=new(3,GridUnitType.Star)});
        row.Children.Add(name);name.VerticalAlignment=VerticalAlignment.Center;name.Margin=new(0,0,8,0);
        for(int index=0;index<items.Length;index++)
        {
            row.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});
            var value=SimpleUi.Copy(items[index],13,index==items.Length-1);
            if(valueIds is not null)FlowUi.Id(value,valueIds[index]);
            value.VerticalAlignment=VerticalAlignment.Center;
            Grid.SetColumn(value,index+1);row.Children.Add(value);
        }
        row.ColumnDefinitions.Add(new(){Width=new(3,GridUnitType.Star)});
        Grid.SetColumn(meter,items.Length+1);row.Children.Add(meter);
        return row;
    }

    private static Grid CountDetailColumns(string name, string fixedCount, string turnCount, string total, UIElement comparison,
        Border? availability=null,string? totalId=null)
    {
        var row = new Grid { MinHeight = 34, Margin = new(12, 0, 12, 0) };
        foreach (double width in new[] { 2d, 1, 1, 1, 1.4 }) row.ColumnDefinitions.Add(new() { Width = new(width, GridUnitType.Star) });
        string[] values = [name, fixedCount, turnCount, total];
        for (int i = 0; i < values.Length; i++)
        {
            var label = SimpleUi.Copy(values[i], 13, i == 3);
            if(i==3&&totalId is not null)FlowUi.Id(label,totalId);
            label.VerticalAlignment = VerticalAlignment.Center;
            label.TextWrapping = TextWrapping.NoWrap;
            label.TextTrimming = TextTrimming.CharacterEllipsis;
            if(i==0&&availability is not null)row.Children.Add(ShiftAvailabilityUi.WithName(label,availability));
            else {Grid.SetColumn(label, i);row.Children.Add(label);}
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
