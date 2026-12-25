namespace DutySetter.Domain.Model;

public record ShiftType(string Id, string Name, string ShortLabel, decimal Hours,
                 TimeOnly? Start, TimeOnly? End, 
                 string Color, bool Archived);
