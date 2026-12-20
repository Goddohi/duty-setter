namespace DutySetter.Domain.Model;

public record FairnessCriterion(bool Enabled, int Tolerance);

public record FairnessHoursCriterion(bool Enabled, long ToleranceMinutes);

public record FairnessCriteria(FairnessCriterion Total, FairnessCriterion WeekendHoliday,
                        FairnessCriterion PerShiftType, FairnessHoursCriterion Hours);
