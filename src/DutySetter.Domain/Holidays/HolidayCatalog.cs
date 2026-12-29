using System.Reflection;
using System.Text.Json;

namespace DutySetter.Domain.Holidays;

public static class HolidayCatalog
{
    public static bool Covers(int year) => year is >= 2026 and <= 2028;
    public static bool IsProvisional(int year) => year == 2028;
    public static IReadOnlyList<HolidayEntry> BuiltIn()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("DutySetter.Domain.Holidays.holidays-kr.json")
            ?? throw new InvalidOperationException("내장 공휴일 리소스가 없습니다.");
        return JsonSerializer.Deserialize<HolidayEntry[]>(stream) ?? [];
    }
    public static IReadOnlyList<HolidayEntry> Merge(IReadOnlyList<HolidayEntry> builtIn, IReadOnlyList<HolidayEntry> existing) =>
        builtIn.Concat(existing).GroupBy(h => h.Date).OrderBy(g => g.Key).Select(g =>
        {
            var entries = g.ToArray();
            // A manual entry owns the date. Duplicate statutory rows may keep the edited
            // name and the disabled checkbox in separate records, in either order.
            var chosen = entries.LastOrDefault(h => h.Source == HolidaySource.User)
                ?? entries.LastOrDefault(h => h.NameModified == true)
                ?? entries.LastOrDefault(h => h.NameModified is null && h.UserModified && !h.UserDeleted)
                ?? entries.LastOrDefault(h => h.UserDeleted || h.UserModified)
                ?? entries.Last();
            if (chosen.Source == HolidaySource.Statutory && !chosen.UserDeleted && entries.Any(h => h.UserDeleted))
                chosen = chosen.WithUsage(false);
            return chosen with { Aliases = entries.SelectMany(h => h.Aliases.Append(h.Name)).Where(n => n != chosen.Name).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray() };
        }).ToArray();
}
