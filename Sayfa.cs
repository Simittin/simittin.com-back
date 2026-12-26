using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using static System.Net.WebUtility;

namespace Simittin.Api;

/// <summary>
/// Ön yüzün index.html dosyasını içerikle doldurur. Arama motorları ve paylaşım önizlemeleri JavaScript
/// çalıştırmadan metni görür; tarayıcı da içerik için ikinci bir istek yapmaz.
/// </summary>
public static partial class Sayfa
{
    const string Kok = "<app-root></app-root>";

    public static string Doldur(string html, Icerik i, string adres)
    {
        if (!Meta().IsMatch(html) || !html.Contains(Kok))
            throw new InvalidOperationException("index.html içinde <!--meta--> bölümü veya app-root bulunamadı.");

        var ad = HtmlEncode($"{i.Ad} {i.Soyad}");
        var tanitim = HtmlEncode(i.Tanitim);
        // Varsayılan JSON kodlaması < > & karakterlerini kaçırır, etiket kapanamaz
        var meta = $"""
            <title>simittin</title>
              <meta name="description" content="{tanitim}">
              <link rel="canonical" href="{adres}/">
              <meta property="og:type" content="website">
              <meta property="og:locale" content="tr_TR">
              <meta property="og:url" content="{adres}/">
              <meta property="og:title" content="{ad}">
              <meta property="og:description" content="{tanitim}">
              <meta property="og:image" content="{adres}/onizleme.png">
              <meta property="og:image:width" content="1200">
              <meta property="og:image:height" content="630">
              <meta name="twitter:card" content="summary_large_image">
              <script type="application/json" id="icerik">{JsonSerializer.Serialize(i, JsonSerializerOptions.Web)}</script>
            """;

        return Meta().Replace(html, _ => meta).Replace(Kok, $"<app-root>{Metin(i, ad, tanitim)}</app-root>");
    }

    /// <summary>Yalnızca kendi dosyalarımız ve index.html içindeki betik çalışır; dışarıdan sızan kod çalışmaz.</summary>
    public static string GuvenlikIlkesi(string html)
    {
        var ozetler = SatirIciBetik().Matches(html)
            .Select(m => $"'sha256-{Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(m.Groups[1].Value)))}'");
        return $"default-src 'self'; script-src 'self' {string.Join(' ', ozetler)}; style-src 'self' 'unsafe-inline'; " +
            "img-src 'self' data:; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
    }

    static string Metin(Icerik i, string ad, string tanitim)
    {
        var s = new StringBuilder($"<div class=\"on-metin\"><h1>{ad}</h1><p>{tanitim}</p><h2>Ben kimim</h2>");
        s.Append($"<p>{HtmlEncode(string.Concat(i.Ifade.Select(p => p.Metin)))}</p><p>{HtmlEncode(i.Hakkimda)}</p><ul>");
        foreach (var b in i.Bilgiler) s.Append($"<li>{HtmlEncode(b.Baslik)}: {HtmlEncode(b.Deger)}</li>");
        s.Append("</ul><h2>İşler</h2><ul>");
        foreach (var x in i.Isler) s.Append($"<li>{Baglanti(x.Ad, x.Adres)}, {HtmlEncode(x.Tur)}, {HtmlEncode(x.Yil)}</li>");
        s.Append($"</ul><h2>İletişim</h2><p><a href=\"mailto:{HtmlEncode(i.Eposta)}\">{HtmlEncode(i.Eposta)}</a></p><ul>");
        foreach (var h in i.Sosyal) s.Append($"<li>{(h.Nick is null ? Baglanti(h.Ad, h.Adres) : HtmlEncode($"{h.Ad}: {h.Nick}"))}</li>");
        return s.Append("</ul></div>").ToString();
    }

    static string Baglanti(string ad, string adres) =>
        adres == "#" ? HtmlEncode(ad) : $"<a href=\"{HtmlEncode(adres)}\">{HtmlEncode(ad)}</a>";

    [GeneratedRegex("<!--meta-->.*?<!--/meta-->", RegexOptions.Singleline)]
    private static partial Regex Meta();

    [GeneratedRegex("<script>(.*?)</script>", RegexOptions.Singleline)]
    private static partial Regex SatirIciBetik();
}
