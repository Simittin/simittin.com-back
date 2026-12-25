# simittin.com – arka uç

Portfolyo sitesinin API'si. .NET 10, SQLite.

## Çalıştırma

Admin şifresini bir kez ayarla (en az 12 karakter; repoya girmez):

```bash
dotnet user-secrets set "Admin:Sifre" "senin-sifren"
dotnet run   # http://localhost:5234
```

Sunucuda şifre `Admin__Sifre`, veri klasörü `Veri` ortam değişkeniyle verilir. Veritabanı ve fotoğraflar `veri/` klasöründedir; yedeklenecek tek yer orasıdır.

## Uçlar

| Uç | Giriş ister | İş |
| --- | --- | --- |
| `GET /api/icerik` | hayır | Sitenin bütün içeriği |
| `PUT /api/icerik` | evet | İçeriğin tamamını kaydeder |
| `POST /api/foto` | evet | `dosya` alanıyla JPG, PNG veya WebP yükler (en fazla 5 MB), `{ adres }` döner |
| `GET /api/foto/{ad}` | hayır | Yüklenen fotoğraf |
| `POST /api/giris` | hayır | `{ sifre }`; dakikada 5 deneme |
| `POST /api/cikis` | hayır | Oturumu kapatır |
| `GET /api/oturum` | evet | Oturum açıksa 204, değilse 401 |
