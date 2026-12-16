using System.Globalization;
using System.Text.RegularExpressions;
using DutySetter.Domain.Calendar;
using DutySetter.Domain.Model;
using DutySetter.Domain.Rules;

namespace DutySetter.Output;

public sealed record OutputEntry(DateOnly Date, string? WorkerId, string? ShiftTypeId, string WorkerName,
    string ShiftName, string Label, string Color, CellState State)
{
    public IReadOnlyList<string> MemberIds {get;init;}=[];
}
public sealed record OutputDay(DateOnly Date, bool Working, string HolidayName, IReadOnlyList<OutputEntry> Entries);
public sealed record OutputPerson(string Id, string Name);
public sealed record OutputLegend(string Id, string Name, string Label, string Color,TimeOnly? Start=null,TimeOnly? End=null);
public sealed record OutputModel(string YearMonth, string Title, bool Confirmed, OutputOptions Options,
    DayOfWeek WeekStart, IReadOnlyList<OutputDay> Days, IReadOnlyList<OutputPerson> People, IReadOnlyList<OutputLegend> Legend)
{
    public const string OffColor = "#F5F6F8";
    public const string NeutralColor = "#EDF1F5";
    public string Status => Confirmed ? "확정됨" : "초안 — 미확정";
    public static OutputModel Create(DraftRoster roster, bool confirmed, OutputOptions? options = null)
    {
        var s = roster.Snapshot.Settings; var o = Normalize(options ?? roster.Output);
        var first = DayResolver.MonthStart(roster.YearMonth);
        var people = s.Workers.Where(w => !w.Archived || roster.Cells.Any(c => c.WorkerId == w.Id))
            .OrderBy(w => w.DisplayOrder).ThenBy(w => w.Id, StringComparer.Ordinal)
            .Select(w => new OutputPerson(w.Id, w.Name + (s.Workers.Count(x => x.Name == w.Name) > 1 ? $" ({w.DisplayOrder + 1})" : ""))).ToList();
        foreach (var id in roster.Cells.Select(c => c.WorkerId).OfType<string>().Distinct().Where(id => people.All(w => w.Id != id)))
            people.Add(new(id, s.Workers.FirstOrDefault(w => w.Id == id)?.Name ?? id));
        var legend = s.ShiftTypes.Where(t => !t.Archived || roster.Cells.Any(c => c.ShiftTypeId == t.Id))
            .Select(t => new OutputLegend(t.Id, t.Name, string.IsNullOrEmpty(t.ShortLabel) ? FirstElements(t.Name, 2) : t.ShortLabel, o.ColorOverrides.GetValueOrDefault(t.Id) ?? t.Color,t.Start,t.End)).ToArray();
        var days = DayResolver.ResolveMonth(roster.YearMonth, s).Select(day => new OutputDay(day.Date, day.Working,
            string.Join(" · ", s.Holidays.Where(h => h.Date == day.Date && !h.UserDeleted).Select(h => h.Name)),
            SharedSeats.Group(roster.Cells.Where(c => c.Date == day.Date && c.State != CellState.PatternOff)
                .OrderBy(c => people.FindIndex(w => w.Id == c.WorkerId))
                .ThenBy(c => Array.FindIndex(legend, t => t.Id == c.ShiftTypeId)),s)
                .Select(unit => {
                    var c=unit[0];
                    var type = legend.FirstOrDefault(t => t.Id == c.ShiftTypeId);
                    return new OutputEntry(c.Date, c.WorkerId, c.ShiftTypeId, c.WorkerId is null ? "미배정" : string.Join("·",unit.Select(member=>people.First(w=>w.Id==member.WorkerId).Name)),
                        type?.Name ?? "유형 없음", type?.Label ?? "?", type?.Color ?? NeutralColor, c.State){MemberIds=unit.Select(member=>member.WorkerId).OfType<string>().ToArray()};
                }).ToArray())).ToArray();
        if (days.Any(d => d.Entries.Any(e => e.WorkerId is null))) people.Add(new("__unfilled__", "미배정"));
        return new(roster.YearMonth, o.Title ?? $"{first.Year}년 {first.Month}월 근무표", confirmed, o, s.WeekStart, days, people, legend);
    }
    public static OutputOptions Normalize(OutputOptions options)
    {
        var title = options.Title?.Trim();
        if (string.IsNullOrWhiteSpace(title)) title = null;
        if (title is not null && (new StringInfo(title).LengthInTextElements > 100 || title.Contains('\n') || title.Contains('\r')))
            throw new ArgumentException("제목은 줄바꿈 없이 1–100자로 입력해 주세요.");
        if (!Enum.IsDefined(options.Layout) || !Enum.IsDefined(options.Paper) || !Enum.IsDefined(options.Orientation))
            throw new ArgumentException("출력 형태·용지·방향을 확인해 주세요.");
        foreach (var color in options.ColorOverrides.Values)
            if (!Regex.IsMatch(color, "^#[0-9a-fA-F]{6}$")) throw new ArgumentException("색상은 #RRGGBB 형식으로 입력해 주세요.");
        return options with { Title = title, ColorOverrides = options.ColorOverrides.ToDictionary(p => p.Key, p => p.Value.ToUpperInvariant(), StringComparer.Ordinal) };
    }
    public static string Foreground(string color)
    {
        int r = int.Parse(color.AsSpan(1, 2), NumberStyles.HexNumber), g = int.Parse(color.AsSpan(3, 2), NumberStyles.HexNumber), b = int.Parse(color.AsSpan(5, 2), NumberStyles.HexNumber);
        return 0.2126 * r + 0.7152 * g + 0.0722 * b > 145 ? "#000000" : "#FFFFFF";
    }
    private static string FirstElements(string text, int count) => string.Concat(StringInfo.ParseCombiningCharacters(text).Take(count).Select((start, i) => {
        var starts = StringInfo.ParseCombiningCharacters(text); return text[start..(i + 1 < starts.Length ? starts[i + 1] : text.Length)];
    }));
    public IReadOnlyList<OutputEntry> ForPerson(OutputDay day, string id) =>
        day.Entries.Where(e => id == "__unfilled__" ? e.WorkerId is null : e.WorkerId == id||e.MemberIds.Contains(id)).ToArray();
}

public sealed record TextPrim(string Text, double X, double Baseline, double Size, string Color = "#20262E",bool Bold=false,string? RegionKey=null);
public sealed record RectPrim(double X, double Y, double Width, double Height, string Fill, string Stroke = "#D7DDE3", double LineWidth = .35,double Radius=0);
public sealed record OutputPageData(double Width, double Height, IReadOnlyList<TextPrim> Texts, IReadOnlyList<RectPrim> Rects);
public sealed record OutputDocument(IReadOnlyList<OutputPageData> Pages);

