using PdfSharp.Fonts;
namespace DutySetter.Output.Pdf;
public sealed class MalgunFontResolver : IFontResolver
{
    public static string FontPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "malgun.ttf");
    public byte[] GetFont(string faceName) => File.ReadAllBytes(FontPath);
    public FontResolverInfo ResolveTypeface(string familyName, bool bold, bool italic)
    {
        if (!File.Exists(FontPath)) throw new FileNotFoundException("?? ?? ??? ?? PDF? ??? ? ????.", FontPath);
        return new FontResolverInfo("malgun");
    }
}
