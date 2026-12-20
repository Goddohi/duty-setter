using System.Text.Json;

namespace DutySetter.Storage.Migrations;

public static class SchemaMigrator
{
    public const int CurrentVersion = 1;
    public static int Version(JsonElement root)
    {
        // Settings and the existing RosterSnapshot/Draft/Confirmed models share the same version.
        if (Property(root, "schemaVersion") is { } version)
            return version.ValueKind == JsonValueKind.Number && version.TryGetInt32(out var number) ? number : throw new JsonException("저장 형식 버전은 정수여야 합니다.");
        if (Property(root, "settings") is { } settings) return Version(settings);
        if (Property(root, "snapshot") is { } snapshot) return Version(snapshot);
        throw new JsonException("저장 형식 버전이 없습니다.");
    }
    public static JsonElement Migrate(JsonElement root)
    {
        var version = Version(root);
        // Future migration steps belong here; version 1 is the first released format.
        if (version != CurrentVersion) throw new JsonException($"지원하지 않는 저장 형식입니다: {version}");
        return root;
    }
    private static JsonElement? Property(JsonElement root, string name) => root.ValueKind == JsonValueKind.Object
        ? root.EnumerateObject().Where(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)).Select(p => (JsonElement?)p.Value).FirstOrDefault() : null;
}
