namespace DutySetter.Domain.Model;

public record Settings(
  int SchemaVersion, int SettingsVersion, int PatternVersion,
  IReadOnlyList<Worker> Workers, IReadOnlyList<ShiftType> ShiftTypes,
  IReadOnlyList<PatternTrack> Tracks, IReadOnlyList<RuleConfig> Rules,
  ScheduleMode Mode,                   
  CarryMode Carry,                     
  FairnessCriteria Fairness,           
  bool FairnessCriteriaInitialized,    
  bool AdjustmentEnabled,              
  bool CorrectLeaveDaysNextMonth,      
  IReadOnlyList<DayClassConfig> DayClasses,
  IReadOnlyList<HolidayEntry> Holidays, 
  IReadOnlyList<DateException> DateExceptions, 
  bool AllowMultipleShiftsPerDay, int MaxShiftsPerDay, 
  StaffingMode Staffing,               
  DayOfWeek WeekStart,                 
  OutputDefaults Output)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public ScheduleGrouping ScheduleGrouping {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool IgnoreStatutoryHolidays { get; init; }

    // Absent on older snapshots. Deleting a row differs from unchecking its workday toggle.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<DateOnly>? RemovedHolidayDates { get; init; }
}
