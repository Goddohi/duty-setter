namespace DutySetter.Domain.Model;

public record DayClassConfig(DayClass Class, bool Working);

public record HolidayEntry(DateOnly Date, string Name, HolidaySource Source, 
                    IReadOnlyList<string> Aliases,  
                    bool UserModified, bool UserDeleted)
{
    // Older files only have UserModified, also used to recognize legacy weekday overrides.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? NameModified { get; init; }

    public HolidayEntry WithUsage(bool enabled) => this with
    {
        UserDeleted = !enabled,
        NameModified = NameModified ?? UserModified,
        UserModified = true
    };

    public string DisplayName()
    {
        if (Source == HolidaySource.User || (NameModified ?? UserModified)) return Name;
        if (Aliases.Count == 0) return CommonName(Name);
        return string.Join(" · ", Aliases.Prepend(Name).Select(CommonName).Distinct(StringComparer.Ordinal));
    }

    private static string CommonName(string name) => name switch
    {
        "1월 1일" or "1월1일" => "신정",
        "석가탄신일" => "부처님오신날",
        _ => name.Replace("기독탄신일", "성탄절", StringComparison.Ordinal)
    };
}
