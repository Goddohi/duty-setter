namespace DutySetter.Domain.Calendar;

public static class EmploymentPeriod
{
    public static bool Contains(Worker worker, DateOnly shiftStartDate) =>
        (worker.EmploymentStart is null || worker.EmploymentStart <= shiftStartDate)
        && (worker.EmploymentEnd is null || worker.EmploymentEnd >= shiftStartDate);
}
