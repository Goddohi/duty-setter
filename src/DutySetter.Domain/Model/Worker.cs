namespace DutySetter.Domain.Model;

public record Worker(string Id, string Name, int DisplayOrder, bool Archived,
              IReadOnlyList<DateOnly> UnavailableDates,
              DateOnly? EmploymentStart, DateOnly? EmploymentEnd);
