using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Xps.Packaging;
using DutySetter.Output.Pdf;
using DutySetter.Output.Layout;
namespace DutySetter.Output;
public static class FixedDocumentRenderer
{
    public static FixedDocument Create(OutputDocument model,PageMargins? fitMargins=null)
    {
        var document = new FixedDocument();
        foreach (var data in model.Pages)
        {
            var page = new FixedPage { Width = data.Width * 4 / 3, Height = data.Height * 4 / 3, Background = Brushes.White };
            var placement=Fit(data,fitMargins);
            // Explicit FixedPage glyphs survive printer/XPS serialization without relying on
            // a detached FrameworkElement's OnRender text drawing being converted by a driver.
            foreach(var r in data.Rects)
            {
                var rectangle=new System.Windows.Shapes.Rectangle{Width=r.Width*placement.Scale,Height=r.Height*placement.Scale,Fill=ColorBrush(r.Fill),Stroke=ColorBrush(r.Stroke),StrokeThickness=r.LineWidth*placement.Scale,RadiusX=r.Radius*placement.Scale,RadiusY=r.Radius*placement.Scale};
                FixedPage.SetLeft(rectangle,placement.X+r.X*placement.Scale);FixedPage.SetTop(rectangle,placement.Y+r.Y*placement.Scale);page.Children.Add(rectangle);
            }
            foreach(var t in data.Texts)
            {
                if(t.Text.Length==0)continue;
                var face=Font(t.Text,t.Bold);
                page.Children.Add(new Glyphs{FontUri=face.FontUri,FontRenderingEmSize=t.Size*placement.Scale,OriginX=placement.X+t.X*placement.Scale,OriginY=placement.Y+t.Baseline*placement.Scale,UnicodeString=t.Text,Fill=ColorBrush(t.Color)});
            }
            AddPage(document,page);
        }
        return document;
    }
    public static FixedDocument CreateFromPdfPages(OutputDocument layout,IReadOnlyList<PdfRasterPage> pages,PageMargins margins)
    {
        if(layout.Pages.Count!=pages.Count)throw new ArgumentException("인쇄할 쪽 수가 미리보기와 다릅니다.",nameof(pages));
        var document=new FixedDocument();
        for(int i=0;i<pages.Count;i++)
        {
            var data=layout.Pages[i];
            var page=new FixedPage{Width=data.Width*4/3,Height=data.Height*4/3,Background=Brushes.White};
            var placement=Fit(data,margins);
            var image=new Image{Source=DecodePdfPage(pages[i]),Width=data.Width*placement.Scale,Height=data.Height*placement.Scale,Stretch=Stretch.Fill};
            FixedPage.SetLeft(image,placement.X);
            FixedPage.SetTop(image,placement.Y);
            page.Children.Add(image);
            AddPage(document,page);
        }
        return document;
    }
    private static (double X,double Y,double Scale) Fit(OutputPageData page,PageMargins? margins)
    {
        const double dip=4d/3;
        if(margins is null)return (0,0,dip);
        double width=page.Width-margins.Left-margins.Right,height=page.Height-margins.Top-margins.Bottom;
        double scale=Math.Min(width/page.Width,height/page.Height);
        if(!double.IsFinite(scale)||scale<=0)throw new ArgumentException("프린터의 인쇄 가능 영역을 확인해 주세요.");
        return ((margins.Left+(width-page.Width*scale)/2)*dip,
            (margins.Top+(height-page.Height*scale)/2)*dip,scale*dip);
    }
    public static BitmapSource DecodePdfPage(PdfRasterPage page)
    {
        using var stream=new MemoryStream(page.Png);
        var bitmap=BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
        bitmap.Freeze();
        return bitmap;
    }
    private static void AddPage(FixedDocument document,FixedPage page)
    {
        page.Measure(new Size(page.Width,page.Height));
        page.Arrange(new Rect(0,0,page.Width,page.Height));
        page.UpdateLayout();
        var content=new PageContent();
        ((System.Windows.Markup.IAddChild)content).AddChild(page);
        document.Pages.Add(content);
    }
    public static void Save(FixedDocument document, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".xps";
        try
        {
            using (var xps = new XpsDocument(temporary, FileAccess.ReadWrite)) XpsDocument.CreateXpsDocumentWriter(xps).Write(document.DocumentPaginator);
            File.Move(temporary, path, true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
    public static void SavePreview(FixedDocument document, string path, int pageIndex = 0)
    {
        var page = (FixedPage)document.Pages[pageIndex].Child;
        page.Measure(new Size(page.Width, page.Height)); page.Arrange(new Rect(0, 0, page.Width, page.Height)); page.UpdateLayout();
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(page.Width), (int)Math.Ceiling(page.Height), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(page); var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path); encoder.Save(stream);
    }
    private static Brush ColorBrush(string color)=>new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
    private static GlyphTypeface Font(string text,bool bold)
    {
        GlyphTypeface? fallback=null;
        foreach(var name in new[]{"Malgun Gothic","Gulim","Segoe UI","Arial"})
        {
            if(!new Typeface(new FontFamily(name),FontStyles.Normal,bold?FontWeights.Bold:FontWeights.Normal,FontStretches.Normal).TryGetGlyphTypeface(out var face))continue;fallback??=face;
            if(text.EnumerateRunes().All(r=>char.IsWhiteSpace((char)r.Value)||face.CharacterToGlyphMap.ContainsKey(r.Value)))return face;
        }
        return fallback??throw new InvalidOperationException("인쇄에 사용할 글꼴을 찾지 못했습니다.");
    }
}
