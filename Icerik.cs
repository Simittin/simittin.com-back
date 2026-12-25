namespace Simittin.Api;

// Ön yüzdeki src/app/icerik.ts ile aynı yapı
public record Icerik(
    string Ad,
    string Soyad,
    string Tanitim,
    string[] Serit,
    IfadeParcasi[] Ifade,
    string Hakkimda,
    Bilgi[] Bilgiler,
    string Foto,
    Is[] Isler,
    string Eposta,
    Hesap[] Sosyal,
    string Cv = "")
{
    /// <summary>İlk sorunun açıklaması; içerik geçerliyse null.</summary>
    public string? Hata()
    {
        // JSON ayarları dizi öğelerinin null olmasını engellemez
        if (new object?[][] { Serit, Ifade, Bilgiler, Isler, Sosyal }.Any(d => d.Contains(null))) return "Listelerde boş öğe olamaz.";
        if (string.IsNullOrWhiteSpace(Ad) || string.IsNullOrWhiteSpace(Soyad)) return "Ad ve soyad boş olamaz.";
        if (!System.Net.Mail.MailAddress.TryCreate(Eposta, out var posta) || posta.Address != Eposta) return "E-posta adresi geçersiz.";
        if (Serit.Length == 0) return "Şeritte en az bir kelime olmalı.";
        if (Isler.Select(i => i.Adres).Concat(Sosyal.Select(s => s.Adres)).FirstOrDefault(a => !AdresGecerli(a)) is { } adres)
            return $"Bağlantı http:// veya https:// ile başlamalı: {adres}";
        return null;
    }

    // "#", bağlantısı henüz olmayan satırlar için
    static bool AdresGecerli(string adres) =>
        adres == "#" || Uri.TryCreate(adres, UriKind.Absolute, out var u) && u.Scheme is "http" or "https";

    public static readonly Icerik Varsayilan = new(
        "Adın",
        "Soyadın",
        "Mesleğini ve kime ne yaptığını burada tek cümleyle söyle.",
        ["Tasarım", "Yazılım", "Animasyon", "Fotoğraf"],
        [
            new("Buraya kendini anlatan iki cümle yaz. "),
            new("En iyi yaptığın işi", true),
            new(" ve "),
            new("nasıl çalıştığını", true),
            new(" söyle, önemli kelimeleri boya."),
        ],
        "Kısa bir paragraf: nereden geldin, şu an neyle uğraşıyorsun, bundan sonra ne yapmak istiyorsun.",
        [new("Şehir", "Yaşadığın şehir"), new("Şu an", "Çalıştığın yer veya okul"), new("Diller", "Konuştuğun diller")],
        "",
        [
            new("Birinci proje", "Web sitesi", "Yıl", "#"),
            new("İkinci proje", "Mobil uygulama", "Yıl", "#"),
            new("Üçüncü proje", "Marka tasarımı", "Yıl", "#"),
            new("Dördüncü proje", "Kısa film", "Yıl", "#"),
        ],
        "sen@ornek.com",
        [
            new("LinkedIn", "#"),
            new("GitHub", "#"),
            new("Instagram", "#"),
            new("Steam", "#"),
            new("Twitter", "#"),
            new("YouTube", "#"),
            new("League of Legends", "#", "Nick#TR1"),
        ]);
}

public record IfadeParcasi(string Metin, bool Boyali = false);
public record Bilgi(string Baslik, string Deger);
public record Is(string Ad, string Tur, string Yil, string Adres);
// Nick doluysa bağlantı yerine kopyalanabilen nick gösterilir
public record Hesap(string Ad, string Adres, string? Nick = null);
