using System.Text.Json;

namespace DutySetter.Storage.Migrations;

public static class SchemaMigrator
{
    public const int CurrentVersion = 1;
    public static int Version(JsonElement root)
    {
        int? found = null;
        if (root.ValueKind != JsonValueKind.Object) throw new JsonException();
        foreach (var property in root.EnumerateObject())
        {
            int candidate;
            if (property.Name.Equals("schemaVersion", StringComparison.OrdinalIgnoreCase))
            {
                if (property.Value.ValueKind != JsonValueKind.Number || !property.Value.TryGetInt32(out candidate))
                    throw new JsonException("저장 형식 버전은 정수여야 합니다.");
            }
            else if (property.Name.Equals("settings", StringComparison.OrdinalIgnoreCase) ||
                     property.Name.Equals("snapshot", StringComparison.OrdinalIgnoreCase))
                candidate = Version(property.Value);
            else continue;
            if (found is not null && found != candidate) throw new JsonException("저장 형식 버전이 서로 다릅니다.");
            found = candidate;
        }
        return found ?? throw new JsonException("저장 형식 버전이 없습니다.");
    }
    public static JsonElement Migrate(JsonElement root)
    {
        var version = Version(root);
        // Future migration steps belong here; version 1 is the first released format.
        if (version > CurrentVersion) throw new InvalidOperationException("더 높은 버전의 파일입니다. 읽기 전용으로 보존합니다.");
        if (version != CurrentVersion) throw new JsonException($"지원하지 않는 저장 형식입니다: {version}");
        return root;
    }
}
