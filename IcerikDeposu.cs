using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Simittin.Api;

/// <summary>Bütün içeriği tek satırda JSON olarak saklar: hep birlikte okunur, hep birlikte kaydedilir.</summary>
public class IcerikDeposu
{
    readonly string _baglanti;

    public IcerikDeposu(string dosya)
    {
        _baglanti = new SqliteConnectionStringBuilder { DataSource = dosya }.ToString();
        using var b = Ac();
        using var k = b.CreateCommand();
        k.CommandText = "CREATE TABLE IF NOT EXISTS icerik (id INTEGER PRIMARY KEY CHECK (id = 1), json TEXT NOT NULL)";
        k.ExecuteNonQuery();
    }

    public Icerik Oku()
    {
        using var b = Ac();
        using var k = b.CreateCommand();
        k.CommandText = "SELECT json FROM icerik WHERE id = 1";
        return k.ExecuteScalar() is string json ? JsonSerializer.Deserialize<Icerik>(json)! : Icerik.Varsayilan;
    }

    public void Yaz(Icerik icerik)
    {
        using var b = Ac();
        using var k = b.CreateCommand();
        k.CommandText = "INSERT INTO icerik (id, json) VALUES (1, $json) ON CONFLICT (id) DO UPDATE SET json = $json";
        k.Parameters.AddWithValue("$json", JsonSerializer.Serialize(icerik));
        k.ExecuteNonQuery();
    }

    SqliteConnection Ac()
    {
        var b = new SqliteConnection(_baglanti);
        b.Open();
        return b;
    }
}
