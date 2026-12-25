namespace DutySetter.Domain.Model;

public record OutputDefaults(OutputLayout Layout, PaperKind Paper, PageOrientation Orientation);

public record OutputOptions(OutputLayout Layout, PaperKind Paper, PageOrientation Orientation,
                     string? Title /* null=기본 제목, 1–100자 */,
                     IReadOnlyDictionary<string /*shiftTypeId*/, string /*#RRGGBB*/> ColorOverrides);
