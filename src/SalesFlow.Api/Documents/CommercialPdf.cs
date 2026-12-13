using System.Globalization;
using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;

namespace SalesFlow.Api.Documents;

internal sealed class CommercialFontResolver : IFontResolver
{
    private readonly string? _regular;
    private readonly string? _bold;
    public CommercialFontResolver(IConfiguration config)
    {
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        _regular = First(config["Pdf:RegularFontPath"], Path.Combine(windows, "arial.ttf"), "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", "/usr/share/fonts/truetype/liberation2/LiberationSans-Regular.ttf");
        _bold = First(config["Pdf:BoldFontPath"], Path.Combine(windows, "arialbd.ttf"), "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", "/usr/share/fonts/truetype/liberation2/LiberationSans-Bold.ttf") ?? _regular;
    }
    private static string? First(params string?[] paths) => paths.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x) && File.Exists(x));
    public FontResolverInfo? ResolveTypeface(string familyName, bool bold, bool italic) => _regular is null ? null : new FontResolverInfo(bold ? "sf-bold" : "sf-regular", false, false);
    public byte[]? GetFont(string faceName) => (faceName == "sf-bold" ? _bold : _regular) is string path ? File.ReadAllBytes(path) : null;
}

internal sealed record DocumentLine(string Description, string Sku, decimal Quantity, decimal UnitPrice, decimal Tax, decimal Total);
internal sealed record DocumentTotal(string Label, decimal Amount);
internal static class CommercialPdf
{
    private static string Format(decimal x) => x.ToString("N2", CultureInfo.InvariantCulture);
    private static string Clean(string? x) => string.IsNullOrWhiteSpace(x) ? "—" : string.Join(" ", x.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    public static byte[] Render(string title, string number, string issuer, string customer, string currency, string date, string status, IReadOnlyList<DocumentLine> lines, IReadOnlyList<DocumentTotal> totals)
    {
        using var doc = new PdfDocument();
        doc.Info.Title = $"{title} {number}";
        var normal = new XFont("SalesFlow", 10, XFontStyleEx.Regular);
        var bold = new XFont("SalesFlow", 10, XFontStyleEx.Bold);
        var heading = new XFont("SalesFlow", 23, XFontStyleEx.Bold);
        var blue = new XSolidBrush(XColor.FromArgb(31, 59, 111));
        var muted = new XSolidBrush(XColor.FromArgb(84, 99, 123));
        XGraphics? gfx = null;
        double y = 0;
        const double left = 40, right = 555;
        string Fit(string s, double width, XFont font)
        {
            var text = Clean(s);
            if (gfx!.MeasureString(text,font).Width <= width) return text;
            while (text.Length > 1 && gfx.MeasureString(text + "…",font).Width > width) text = text[..^1];
            return text + "…";
        }
        void Text(string s, XFont font, XBrush brush, double x, double top, double width) => gfx!.DrawString(Fit(s,width,font), font, brush, new XRect(x, top, width, 20), XStringFormats.TopLeft);
        void TableHead()
        {
            gfx!.DrawRectangle(blue, left,y,right-left,24);
            Text("Məhsul / SKU",bold,XBrushes.White,left+6,y+5,205);
            Text("Miqdar",bold,XBrushes.White,250,y+5,62);
            Text("Qiymət",bold,XBrushes.White,315,y+5,75);
            Text("ƏDV",bold,XBrushes.White,398,y+5,66);
            Text("Cəmi",bold,XBrushes.White,470,y+5,80);
            y+=24;
        }
        void Page(bool first)
        {
            gfx?.Dispose();
            var page=doc.AddPage(); page.Size=PageSize.A4;
            gfx=XGraphics.FromPdfPage(page); y=38;
            Text("SalesFlow",bold,blue,left,y,515); y+=25;
            Text(title,heading,blue,left,y,515); y+=36;
            Text($"№ {number}   |   {status}",bold,XBrushes.Black,left,y,515); y+=21;
            if(first)
            {
                Text($"Şirkət: {issuer}",normal,muted,left,y,515); y+=20;
                Text($"Müştəri: {customer}",normal,muted,left,y,515); y+=20;
                Text($"Son tarix: {date}   |   Valyuta: {currency}",normal,muted,left,y,515); y+=28;
            }
            Text($"Səhifə {doc.PageCount}",normal,muted,left,800,515);
            if(lines.Count>0) TableHead();
        }
        Page(true);
        foreach(var line in lines)
        {
            if(y>740) Page(false);
            Text(line.Description,bold,XBrushes.Black,left+6,y+4,199);
            Text(line.Sku,normal,muted,left+6,y+19,199);
            Text(line.Quantity.ToString("0.###",CultureInfo.InvariantCulture),normal,XBrushes.Black,250,y+8,60);
            Text(Format(line.UnitPrice),normal,XBrushes.Black,315,y+8,75);
            Text(Format(line.Tax),normal,XBrushes.Black,398,y+8,66);
            Text(Format(line.Total),bold,blue,470,y+8,80);
            gfx!.DrawLine(XPens.LightGray,left,y+35,right,y+35); y+=36;
        }
        if(y+totals.Count*24+35>780) Page(false);
        y+=18;
        foreach(var total in totals)
        {
            Text(total.Label,bold,blue,265,y,150);
            Text($"{Format(total.Amount)} {currency}",bold,XBrushes.Black,420,y,135); y+=24;
        }
        gfx?.Dispose();
        using var stream = new MemoryStream();
        doc.Save(stream,false);
        return stream.ToArray();
    }
}
