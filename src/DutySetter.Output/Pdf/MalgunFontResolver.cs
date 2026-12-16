using PdfSharp.Fonts;
namespace DutySetter.Output.Pdf;
public sealed class MalgunFontResolver : IFontResolver
{
    public static string FontPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "malgun.ttf");
    private readonly string path;
    public MalgunFontResolver(string? path = null) => this.path = path ?? FontPath;
    public void EnsureAvailable() { if (!File.Exists(path)) throw new FileNotFoundException("맑은 고딕 글꼴이 없어 PDF를 만들 수 없습니다. Windows 글꼴을 확인해 주세요.", path); }
    private string BoldPath=>Path.Combine(Path.GetDirectoryName(path)!,"malgunbd.ttf");
    public byte[] GetFont(string faceName) { EnsureAvailable(); return File.ReadAllBytes(faceName=="malgun-bold"&&File.Exists(BoldPath)?BoldPath:path); }
    public FontResolverInfo ResolveTypeface(string familyName, bool bold, bool italic)
    {
        EnsureAvailable();
        return new FontResolverInfo(bold&&File.Exists(BoldPath)?"malgun-bold":"malgun");
    }
}
