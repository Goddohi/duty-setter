namespace DutySetter.Domain.Model;

public record FairnessBaseline(string WorkerId, int TotalShifts, int WorkDays,
                        int WeekendHoliday, IReadOnlyDictionary<string,int> PerShift,
                        decimal Hours, int LeaveCredit /* 누적, 슬롯 단위 */);

public record FairnessGroupLedger(string GroupId, 
                           IReadOnlyList<string> MemberWorkerIds,
                           string? LedgerStartMonth, 
                           IReadOnlyList<FairnessBaseline> Baselines);
