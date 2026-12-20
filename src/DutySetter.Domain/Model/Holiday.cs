namespace DutySetter.Domain.Model;

public record DayClassConfig(DayClass Class, bool Working);

public record HolidayEntry(DateOnly Date, string Name, HolidaySource Source, 
                    IReadOnlyList<string> Aliases,  
                    bool UserModified, bool UserDeleted);
