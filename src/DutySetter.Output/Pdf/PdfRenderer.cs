using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;
namespace DutySetter.Output.Pdf;
public static class PdfRenderer
{
    private static XColor Color(string value) => XColor.FromArgb(
        Convert.ToInt32(value.Substring(1, 2), 16), Convert.ToInt32(value.Substring(3, 2), 16), Convert.ToInt32(value.Substring(5, 2), 16));
    public static byte[] Render(OutputDocument model,MalgunFontResolver? fontResolver=null)
    {
        var resolver=fontResolver??new MalgunFontResolver();resolver.EnsureAvailable();GlobalFontSettings.FontResolver??=resolver;
        if(model.Pages.Count==0||model.Pages.Any(p=>!p.Texts.Any(t=>!string.IsNullOrWhiteSpace(t.Text))))throw new InvalidOperationException("글자가 없는 빈 PDF는 저장할 수 없습니다. 출력 내용을 확인해 주세요.");
        using var document=new PdfDocument();
        foreach(var data in model.Pages)
        {
            var page=document.AddPage();page.Width=XUnit.FromPoint(data.Width);page.Height=XUnit.FromPoint(data.Height);using var g=XGraphics.FromPdfPage(page);
            foreach(var r in data.Rects)
            {
                var pen=new XPen(Color(r.Stroke)){Width=r.LineWidth};var brush=new XSolidBrush(Color(r.Fill));
                if(r.Radius>0){if(r.LineWidth>0)g.DrawRoundedRectangle(pen,brush,r.X,r.Y,r.Width,r.Height,r.Radius*2,r.Radius*2);else g.DrawRoundedRectangle(brush,r.X,r.Y,r.Width,r.Height,r.Radius*2,r.Radius*2);}else if(r.LineWidth>0)g.DrawRectangle(pen,brush,r.X,r.Y,r.Width,r.Height);else g.DrawRectangle(brush,r.X,r.Y,r.Width,r.Height);
            }
            foreach(var t in data.Texts)g.DrawString(t.Text,new XFont("Malgun Gothic",t.Size,t.Bold?XFontStyleEx.Bold:XFontStyleEx.Regular),new XSolidBrush(Color(t.Color)),new XPoint(t.X,t.Baseline));
        }
        using var stream=new MemoryStream();document.Save(stream,false);return stream.ToArray();
    }
    public static void Save(OutputDocument model,string path,MalgunFontResolver? fontResolver=null)=>SaveBytes(Render(model,fontResolver),path);
    public static void SaveBytes(byte[] bytes,string path)
    {
        if(bytes.Length<5||!bytes.AsSpan(0,5).SequenceEqual("%PDF-"u8))throw new ArgumentException("저장할 PDF가 준비되지 않았습니다.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);var temporary=path+"."+Guid.NewGuid().ToString("N")+".pdf";
        try{File.WriteAllBytes(temporary,bytes);File.Move(temporary,path,true);}finally{if(File.Exists(temporary))File.Delete(temporary);}
    }
}
