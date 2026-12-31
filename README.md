# simittin.com – arka uç

[Portfolyo sitesinin](https://github.com/Simittin/simittin.com-front) API'si. .NET 10, SQLite.

## Çalıştırma

Admin şifresini bir kez ayarla (en az 12 karakter; repoya girmez):

```bash
dotnet user-secrets set "Admin:Sifre" "senin-sifren"
dotnet run   # http://localhost:5234
```

Sunucudaki ayarlar ortam değişkeniyle verilir:

| Değişken | İş |
| --- | --- |
| `Admin__Sifre` | Admin şifresi |
| `Veri` | Veri klasörü, varsayılan `veri` |
| `Site` | Ön yüzün derlenmiş klasörü. Doluysa site de buradan sunulur, içerik ve paylaşım etiketleri sayfaya gömülür |
| `SiteAdresi` | Paylaşım etiketlerindeki adres, varsayılan `https://simittin.com` |

Veritabanı ve yüklenen dosyalar `veri/` klasöründedir; yedeklenecek tek yer orasıdır.

Windows hosting'de (IIS) bu ayarlar `web.config` içindedir: derlenmiş ön yüz `site/`, veriler `App_Data/` klasöründe durur. Şifre yalnızca sunucudaki `web.config`'e yazılır; güncellerken o dosyanın ve `App_Data`'nın üzerine yazma.

`main` dalına her push'ta GitHub Actions derler ve sonucu `yayin` dalına koyar (`.github/workflows/yayinla.yml`); Plesk o dalı sunucuya çeker. `web.config` bu dala girmez, değişirse sunucudakini elle güncelle.

## Uçlar

| Uç | Giriş ister | İş |
| --- | --- | --- |
| `GET /api/icerik` | hayır | Sitenin bütün içeriği |
| `PUT /api/icerik` | evet | İçeriğin tamamını kaydeder |
| `POST /api/foto` | evet | `dosya` alanıyla JPG, PNG veya WebP yükler (en fazla 5 MB), `{ adres }` döner |
| `POST /api/cv` | evet | `dosya` alanıyla PDF yükler (en fazla 5 MB), `{ adres }` döner |
| `GET /api/dosya/{ad}` | hayır | Yüklenen fotoğraf veya CV |
| `POST /api/giris` | hayır | `{ sifre }`; dakikada 5 deneme |
| `POST /api/cikis` | hayır | Oturumu kapatır |
| `GET /api/ziyaret` | evet | Ziyaret olan son 30 günün sayıları. Çerez kullanılmaz, IP saklanmaz |
| `GET /api/oturum` | evet | Oturum açıksa 204, değilse 401 |
