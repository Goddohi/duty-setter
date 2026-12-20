namespace DutySetter.Domain.Calendar;

public static class EmploymentPeriod
{
    public static bool Contains(Worker worker, DateOnly shiftStartDate) =>
        (worker.EmploymentStart is null || worker.EmploymentStart <= shiftStartDate)
        && (worker.EmploymentEnd is null || worker.EmploymentEnd >= shiftStartDate);

    public static bool Overlaps(Worker worker,DateOnly first,DateOnly last) =>
        (worker.EmploymentStart is null||worker.EmploymentStart<=last)&&
        (worker.EmploymentEnd is null||worker.EmploymentEnd>=first);

    public static bool ShowInSummary(Worker worker,DateOnly first,DateOnly last,bool assigned) =>
        assigned||!worker.Archived&&Overlaps(worker,first,last);
}
