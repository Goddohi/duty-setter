namespace DutySetter.Output;
public sealed record TextPrim(string Text, double X, double Baseline, double Size);
public sealed record SamplePage(double Width, double Height, IReadOnlyList<TextPrim> Texts)
{
    public static SamplePage Create() => new(841.89, 595.28, [
        new("2026년 12월 근무표", 36, 55, 20), new("초안 · 미확정 / Step 1 출력 증명", 36, 82, 11),
        new("날짜", 48, 120, 12), new("근무자", 230, 120, 12), new("근무 유형", 450, 120, 12),
        new("2026-12-01", 48, 158, 12), new("김하늘", 230, 158, 12), new("평일당직", 450, 158, 12),
        new("2026-12-05", 48, 196, 12), new("최경태", 230, 196, 12), new("토요일당직", 450, 196, 12),
        new("한글 인쇄 · PDF · 엑셀", 36, 250, 11)]);
}
