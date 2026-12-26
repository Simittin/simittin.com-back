using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace Simittin.Api;

public record Ziyaret(string Gun, long Goruntulenme, long Tekil);

/// <summary>
/// Günlük sayaç. Çerez kullanmaz, IP saklamaz: aynı kişiyi ayırt eden özet yalnızca bellekte durur,
/// tuzu her gün değişir. Uygulama yeniden başlarsa o günün tekil sayısı biraz fazla çıkabilir.
/// </summary>
public partial class ZiyaretSayaci
{
    // Türkiye yıl boyu UTC+3; saat dilimi adı eski Windows sunucularda bulunmaz
    static readonly TimeSpan Turkiye = TimeSpan.FromHours(3);

    readonly string _baglanti;
    readonly Lock _kilit = new();
    readonly HashSet<string> _gorulenler = [];
    byte[] _tuz = [];
    string _gun = "";

    public ZiyaretSayaci(string dosya)
    {
        _baglanti = new SqliteConnectionStringBuilder { DataSource = dosya }.ToString();
        using var b = Ac();
        using var k = b.CreateCommand();
        k.CommandText = "CREATE TABLE IF NOT EXISTS ziyaret (gun TEXT PRIMARY KEY, goruntulenme INTEGER NOT NULL, tekil INTEGER NOT NULL)";
        k.ExecuteNonQuery();
    }

    public void Say(HttpRequest istek)
    {
        var tarayici = istek.Headers.UserAgent.ToString();
        if (tarayici == "" || Bot().IsMatch(tarayici) || istek.Headers["Sec-Purpose"].ToString().Contains("prefetch")) return;

        lock (_kilit)
        {
            var gun = DateTimeOffset.UtcNow.ToOffset(Turkiye).ToString("yyyy-MM-dd");
            if (gun != _gun)
            {
                _gun = gun;
                _tuz = RandomNumberGenerator.GetBytes(32);
                _gorulenler.Clear();
            }
            var kisi = $"{istek.HttpContext.Connection.RemoteIpAddress}|{tarayici}";
            // Sınır, sahte tarayıcı adlarıyla belleğin doldurulmasını önler
            var yeni = _gorulenler.Count < 100_000 && _gorulenler.Add(Convert.ToHexString(HMACSHA256.HashData(_tuz, Encoding.UTF8.GetBytes(kisi))));

            using var b = Ac();
            using var k = b.CreateCommand();
            k.CommandText = """
                INSERT INTO ziyaret (gun, goruntulenme, tekil) VALUES ($gun, 1, $tekil)
                ON CONFLICT (gun) DO UPDATE SET goruntulenme = goruntulenme + 1, tekil = tekil + $tekil
                """;
            k.Parameters.AddWithValue("$gun", gun);
            k.Parameters.AddWithValue("$tekil", yeni ? 1 : 0);
            k.ExecuteNonQuery();
        }
    }

    /// <summary>Ziyaret olan son 30 gün, yeniden eskiye.</summary>
    public List<Ziyaret> Son30()
    {
        using var b = Ac();
        using var k = b.CreateCommand();
        k.CommandText = "SELECT gun, goruntulenme, tekil FROM ziyaret ORDER BY gun DESC LIMIT 30";
        using var o = k.ExecuteReader();
        var liste = new List<Ziyaret>();
        while (o.Read()) liste.Add(new(o.GetString(0), o.GetInt64(1), o.GetInt64(2)));
        return liste;
    }

    SqliteConnection Ac()
    {
        var b = new SqliteConnection(_baglanti);
        b.Open();
        return b;
    }

    [GeneratedRegex("bot|crawl|spider|slurp|preview|facebookexternalhit|whatsapp|curl|wget|python|headless", RegexOptions.IgnoreCase)]
    private static partial Regex Bot();
}
