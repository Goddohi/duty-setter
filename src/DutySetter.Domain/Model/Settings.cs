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
  OutputDefaults Output);
