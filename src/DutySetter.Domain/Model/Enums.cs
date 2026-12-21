namespace DutySetter.Domain.Model;

public enum CellState { Shift, PatternOff, LeaveBlank, Unfilled }

public enum CellOrigin { Generated, Adjusted, Manual }

public enum DayClass { Weekday, Saturday, Sunday, Holiday }

public enum TrackForm { Queue, Pattern }

public enum LeaveTurnPolicy { LoseTurn, ReturnFirst }

public enum TurnEventKind { Deferred, Fulfilled, Removed }

public enum DateExceptionKind { Work, Off }

public enum RelationKind { Together, Separate }
public enum ScheduleGrouping { Separate, WeekendTogether, WeekdaySaturdayTogether, AllTogether }

public enum Severity { Required, Recommended }

public enum ScheduleMode { Sequential, Fairness }

public enum CarryMode { Continue, Equalize }

public enum StaffingMode { Exact, Minimum }

public enum HolidaySource { Statutory, User }

public enum RuleKind { DailyStaffing, Fairness, Unavailable, MaxConsecutiveWork, PatternOrder,
                PatternRunLength, ShiftSpecific, MinRestHours, DayBalance, WorkRelation, Structural, FixedWeekday }

public enum OutputLayout { Calendar, PersonDay }

public enum PaperKind { A4, A3 }

public enum PageOrientation { Landscape, Portrait }
