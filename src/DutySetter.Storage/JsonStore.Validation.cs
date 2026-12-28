using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using DutySetter.Domain.Model;
using DutySetter.Domain.Validation;
using DutySetter.Storage.Migrations;

namespace DutySetter.Storage;

public sealed record UiPreferences(int SchemaVersion, bool HideRetiredWorkers);
public sealed record RecalculationRequest(int SchemaVersion, string FromMonth);

public sealed partial class JsonStore
{
    private sealed record DeletedMonth(int SchemaVersion, DateTimeOffset DeletedAt, string YearMonth,
        IReadOnlyDictionary<string, JsonElement> Files);

    // Constructor defaults and optional init properties remain compatible with earlier v1 files.
    private static class Reader
    {
        internal static readonly JsonSerializerOptions Options = new(JsonStore.Options)
        {
            RespectNullableAnnotations = true,
            RespectRequiredConstructorParameters = true,
            AllowDuplicateProperties = false
        };
    }

    private static bool Month(string value) => DateOnly.TryParseExact(value + "-01", "yyyy-MM-dd",
        CultureInfo.InvariantCulture, DateTimeStyles.None, out var first) && first.Year is >= 2000 and <= 2099;

    private static Type? DocumentType(string name, Type? requested)
    {
        if (name.EndsWith(".bak", StringComparison.Ordinal)) name = name[..^4];
        if (name == "configuration.json") return requested == typeof(Settings) ? requested : typeof(RosterSnapshot);
        if (name == "ui-preferences.json") return typeof(UiPreferences);
        if (name == "maintenance/recalculate.json") return typeof(RecalculationRequest);
        if (name == BatchName) return typeof(BatchJournal);
        if (Regex.IsMatch(name, @"\Amaintenance/deleted/roster-\d{8}-\d{6}-\d{7}Z-\d{4}-\d{2}-[a-f0-9]{32}\.json\z"))
            return typeof(DeletedMonth);
        if (name.StartsWith("drafts/", StringComparison.Ordinal) || name.StartsWith("confirmed/", StringComparison.Ordinal))
        {
            if (!name.EndsWith(".json", StringComparison.Ordinal) || !Month(name[(name.IndexOf('/') + 1)..^5]))
                throw new JsonException("근무표 파일의 연월이 올바르지 않습니다.");
            return name.StartsWith("drafts/", StringComparison.Ordinal) ? typeof(DraftRoster) : typeof(ConfirmedRoster);
        }
        return null;
    }

    private static object Decode(string name, byte[] bytes, Type? requested = null)
    {
        JsonDocument document;
        try { document = JsonDocument.Parse(bytes); }
        catch (JsonException ex) { throw new JsonException(InvalidFile, ex); }
        using (document) return Decode(name, document.RootElement, requested);
    }

    private const string InvalidFile = "저장본의 연월, 형식, 버전 또는 필수 항목이 올바르지 않습니다. 읽기 전용으로 원본을 보존합니다.";

    private static object Decode(string name, JsonElement root, Type? requested)
    {
        try { return ReadDocument(name, root, requested); }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or ArgumentException)
        { throw new JsonException(InvalidFile, ex); }
    }

    private static object ReadDocument(string name, JsonElement root, Type? requested)
    {
        name = name.Replace('\\', '/');
        var type = DocumentType(name, requested) ?? requested ?? typeof(JsonElement);
        SchemaMigrator.Migrate(root);
        var value = root.Deserialize(type, Reader.Options) ?? throw new JsonException();
        if (value is RosterSnapshot or DraftRoster or ConfirmedRoster) CheckElements(root);
        switch (value)
        {
            case DraftRoster draft:
                CheckRoster(name, draft.YearMonth, draft.Cells, draft.Snapshot, draft.EndPositions, draft.Output);
                break;
            case ConfirmedRoster confirmed:
                CheckRoster(name, confirmed.YearMonth, confirmed.Cells, confirmed.Snapshot, confirmed.EndPositions, confirmed.Output);
                break;
            case RosterSnapshot snapshot:
                // The settings editor merges same-day entries with the built-in catalog on load.
                // Keep the raw snapshot for concurrency checks. Roster snapshots still require unique dates.
                CheckSnapshot(snapshot, mergeHolidays: name is "configuration.json" or "configuration.json.bak");
                if (SettingsValidator.ValidateStored(snapshot.Settings).Count != 0)
                    throw new JsonException("설정 항목이 올바르지 않습니다.");
                break;
            case RecalculationRequest request when !Month(request.FromMonth):
                throw new JsonException("재계산 시작 월이 올바르지 않습니다.");
            case DeletedMonth archive:
                if (!Month(archive.YearMonth) || !name.Contains("Z-" + archive.YearMonth + "-", StringComparison.Ordinal))
                    throw new JsonException();
                foreach (var (file, data) in archive.Files)
                {
                    if (file != $"drafts/{archive.YearMonth}.json" && file != $"confirmed/{archive.YearMonth}.json")
                        throw new JsonException();
                    if (data.ValueKind != JsonValueKind.Null) Decode(file, data, null);
                }
                break;
        }
        return value;
    }

    // System.Text.Json does not enforce nullable annotations on collection elements.
    private static void CheckElements(JsonElement node)
    {
        if (node.ValueKind == JsonValueKind.Array)
            foreach (var item in node.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.Null) throw new JsonException();
                CheckElements(item);
            }
        else if (node.ValueKind == JsonValueKind.Object)
            foreach (var property in node.EnumerateObject()) CheckElements(property.Value);
    }

    private static void CheckPositions(StartPositions positions)
    {
        if (positions.QueueNext.Values.Any(string.IsNullOrWhiteSpace) || positions.QueueDeferred.Values.Any(v => v is null)
            || positions.Map.Values.Any(row => row is null || row.Values.Any(v => v is null)))
            throw new JsonException();
    }

    private static void CheckSnapshot(RosterSnapshot snapshot, bool mergeHolidays = false)
    {
        CheckPositions(snapshot.OpeningPositions);
        var settings = snapshot.Settings;
        static bool InvalidIds(IEnumerable<string> ids)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            return ids.Any(id => string.IsNullOrWhiteSpace(id) || !seen.Add(id));
        }
        if (InvalidIds(settings.Workers.Select(w => w.Id)) || InvalidIds(settings.ShiftTypes.Select(s => s.Id)) ||
            InvalidIds(settings.Tracks.Select(t => t.Id)) || InvalidIds(settings.Rules.Select(r => r.RuleId)) ||
            settings.DateExceptions.DistinctBy(e => e.Date).Count() != settings.DateExceptions.Count ||
            (!mergeHolidays && settings.Holidays.DistinctBy(h => h.Date).Count() != settings.Holidays.Count))
            throw new JsonException();
    }

    private static void CheckRoster(string name, string month, IReadOnlyList<RosterCell> cells,
        RosterSnapshot snapshot, StartPositions positions, OutputOptions output)
    {
        if (Path.GetFileNameWithoutExtension(name.EndsWith(".bak", StringComparison.Ordinal) ? name[..^4] : name) != month ||
            !DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var first) ||
            cells.Any(c => c.Date.Year != first.Year || c.Date.Month != first.Month))
            throw new JsonException("근무표 파일명과 근무 연월이 일치하지 않습니다.");
        CheckSnapshot(snapshot);
        CheckPositions(positions);
        if (output.ColorOverrides.Values.Any(v => v is null) ||
            cells.Any(c => !Enum.IsDefined(c.State) || c.State == CellState.Shift &&
                (string.IsNullOrWhiteSpace(c.WorkerId) || string.IsNullOrWhiteSpace(c.ShiftTypeId))))
            throw new JsonException();
    }
}
