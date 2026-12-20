namespace DutySetter.Domain.Model;

public record HistoryInfo(IReadOnlyList<string> ConsultedMonths, IReadOnlyList<HistoryGap> Gaps);

public record HistoryGap(string RuleId, DateOnly From, DateOnly To, string MessageKo);
