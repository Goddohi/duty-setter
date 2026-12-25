using System.Globalization;
using System.Text;

namespace DutySetter.Domain.Validation;

public static class SettingsNormalizer
{
    public static string Text(string value) => value.Normalize(NormalizationForm.FormC).Trim();
    public static int TextLength(string value) => new StringInfo(Text(value)).LengthInTextElements;
    public static string ShortLabel(ShiftType shift) => Text(shift.ShortLabel).Length > 0 ? Text(shift.ShortLabel)
        : string.Concat(StringInfo.GetTextElementEnumerator(Text(shift.Name)).AsElements().Take(2));
    private static IEnumerable<string> AsElements(this TextElementEnumerator elements)
    { while (elements.MoveNext()) yield return elements.GetTextElement(); }

    public static Settings Normalize(Settings settings) => settings with
    {
        Workers = settings.Workers.Select(w => w with { Name = Text(w.Name), UnavailableDates = w.UnavailableDates.Distinct().Order().ToArray(),
            AvailableDays = w.AvailableDays?.Order().ToArray(),
            AvailableShiftTypeIds = w.AvailableShiftTypeIds?.Order(StringComparer.Ordinal).ToArray() }).ToArray(),
        ShiftTypes = settings.ShiftTypes.Select(s => s with { Name = Text(s.Name), ShortLabel = Text(s.ShortLabel), Color = s.Color.ToUpperInvariant() }).ToArray(),
        Tracks = settings.Tracks.Select(t => t with { Name = Text(t.Name), DayClasses = t.DayClasses.Distinct().Order().ToArray(), PatternWorkerIds = t.PatternWorkerIds.Order(StringComparer.Ordinal).ToArray() }).ToArray(),
        Rules = settings.Rules.Select(r => r.Params switch
        {
            AllowedWorkersParams p => r with { Params = p with { WorkerIds = p.WorkerIds.Order(StringComparer.Ordinal).ToArray() } },
            FixedWeekdayParams p => r with { Params = p with { Days = p.Days.Order().ToArray(),DayClasses=p.DayClasses?.Order().ToArray() } },
            _ => r
        }).OrderBy(r => r.RuleId, StringComparer.Ordinal).ToArray(),
        Holidays = Holidays.HolidayCatalog.Merge([], settings.Holidays),
        DayClasses = settings.DayClasses.OrderBy(d => d.Class).ToArray(),
        DateExceptions = settings.DateExceptions.Select(e => e.Kind == DateExceptionKind.Off ? e with { TrackIds = [], Demand = [] }
            : e with { TrackIds = e.TrackIds.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray(), Demand = e.Demand.OrderBy(d => d.TrackId, StringComparer.Ordinal).ThenBy(d => d.ShiftTypeId, StringComparer.Ordinal).ToArray() }).OrderBy(e => e.Date).ToArray()
    };
}
