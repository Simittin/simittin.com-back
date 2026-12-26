using System.Net;
using System.Net.Sockets;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.FileProviders;
using Simittin.Api;

const long DosyaSiniri = 5 * 1024 * 1024;

var builder = WebApplication.CreateBuilder(args);
var gelistirme = builder.Environment.IsDevelopment();

builder.WebHost.ConfigureKestrel(o =>
{
    o.AddServerHeader = false;
    o.Limits.MaxRequestBodySize = DosyaSiniri + 1024 * 1024;
});
// Windows hosting'de uygulama Kestrel yerine IIS içinde çalışır
builder.Services.Configure<IISServerOptions>(o => o.MaxRequestBodySize = DosyaSiniri + 1024 * 1024);

var sifre = builder.Configuration["Admin:Sifre"];
if (sifre is not { Length: >= 12 })
    throw new InvalidOperationException("Admin:Sifre ayarlanmalı ve en az 12 karakter olmalı. Nasıl yapılacağı README.md içinde.");

var veri = Path.GetFullPath(builder.Configuration["Veri"] ?? "veri", builder.Environment.ContentRootPath);
var dosyalar = Directory.CreateDirectory(Path.Combine(veri, "dosya")).FullName;

var vt = Path.Combine(veri, "site.db");
// Şifre değişince eski oturumların hepsi geçersiz olur
var sifreSurumu = Convert.ToHexString(Ozet(sifre))[..16];

builder.Services.AddSingleton(new IcerikDeposu(vt));
builder.Services.AddSingleton(new ZiyaretSayaci(vt));
// Oturum anahtarları veriyle birlikte durur; yeniden başlatınca oturum kapanmaz
builder.Services.AddDataProtection()
    .SetApplicationName("simittin")
    .PersistKeysToFileSystem(Directory.CreateDirectory(Path.Combine(veri, "anahtar")));
// Eksik veya null alan 400 döner
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.RespectNullableAnnotations = true;
    o.SerializerOptions.RespectRequiredConstructorParameters = true;
});
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.Cookie.Name = gelistirme ? "admin" : "__Host-admin";
    o.Cookie.SecurePolicy = gelistirme ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    // Başka siteden gelen istekte çerez gitmez; CSRF koruması budur
    o.Cookie.SameSite = SameSiteMode.Strict;
    o.ExpireTimeSpan = TimeSpan.FromDays(7);
    // Giriş sayfasına yönlendirmek yerine 401
    o.Events.OnRedirectToLogin = c => { c.Response.StatusCode = 401; return Task.CompletedTask; };
    o.Events.OnValidatePrincipal = c =>
    {
        if (c.Principal?.FindFirstValue("surum") != sifreSurumu) c.RejectPrincipal();
        return Task.CompletedTask;
    };
});
builder.Services.AddAuthorization();
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    // Bir sayfa açılışı yaklaşık 10 istek
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(c => RateLimitPartition.GetFixedWindowLimiter(
        Ziyaretci(c), _ => new() { PermitLimit = 300, Window = TimeSpan.FromMinutes(1) }));
    o.AddPolicy("giris", c => RateLimitPartition.GetFixedWindowLimiter(
        Ziyaretci(c),
        _ => new() { PermitLimit = 5, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();

// Cloudflare'in veya aynı makinedeki ters vekilin bildirdiği ziyaretçi adresi; başka yerden gelirse yok sayılır
var vekil = new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto };
foreach (var ag in Cloudflare.Aglar) vekil.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(ag));
app.UseForwardedHeaders(vekil);
if (!gelistirme) app.UseHsts();
app.Use((http, sonraki) =>
{
    var b = http.Response.Headers;
    b.XContentTypeOptions = "nosniff";
    b.XFrameOptions = "DENY";
    b["Referrer-Policy"] = "strict-origin-when-cross-origin";
    b["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    return sonraki(http);
});
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(dosyalar),
    RequestPath = "/api/dosya",
});

app.MapGet("/api/icerik", (IcerikDeposu depo) => depo.Oku());

app.MapPost("/api/giris", async (GirisIstegi istek, HttpContext http) =>
{
    if (!CryptographicOperations.FixedTimeEquals(Ozet(istek.Sifre), Ozet(sifre)))
    {
        app.Logger.LogWarning("Başarısız admin girişi: {Ip}", http.Connection.RemoteIpAddress);
        return Results.Unauthorized();
    }
    var kimlik = new ClaimsIdentity([new Claim(ClaimTypes.Name, "admin"), new Claim("surum", sifreSurumu)], CookieAuthenticationDefaults.AuthenticationScheme);
    await http.SignInAsync(new ClaimsPrincipal(kimlik), new AuthenticationProperties { IsPersistent = true });
    return Results.NoContent();
}).RequireRateLimiting("giris");

app.MapPost("/api/cikis", async (HttpContext http) =>
{
    await http.SignOutAsync();
    return Results.NoContent();
});

var admin = app.MapGroup("/api").RequireAuthorization();

admin.MapGet("/ziyaret", (ZiyaretSayaci sayac) => sayac.Son30());

admin.MapGet("/oturum", () => Results.NoContent());

admin.MapPut("/icerik", (Icerik icerik, IcerikDeposu depo) =>
{
    if (icerik.Hata() is { } hata) return Results.Problem(hata, statusCode: 400);
    depo.Yaz(icerik);
    return Results.NoContent();
});

admin.MapPost("/foto", (IFormFile dosya) => Yukle(dosya, "Fotoğraf JPG, PNG veya WebP olmalı.", ".jpg", ".png", ".webp")).DisableAntiforgery();
admin.MapPost("/cv", (IFormFile dosya) => Yukle(dosya, "CV PDF olmalı.", ".pdf")).DisableAntiforgery();

// Yayında ön yüzü de bu uygulama sunar. Geliştirirken Site boştur, ön yüz kendi sunucusunda çalışır.
if (builder.Configuration["Site"] is { Length: > 0 } siteYolu)
{
    var site = Path.GetFullPath(siteYolu, builder.Environment.ContentRootPath);
    var index = Path.Combine(site, "index.html");
    var adres = (builder.Configuration["SiteAdresi"] ?? "https://simittin.com").TrimEnd('/');

    var yok = Path.Combine(site, "404.html");

    // Bilinmeyen adresler. API kendi boş yanıtını verir.
    app.UseStatusCodePages(async c =>
    {
        var http = c.HttpContext;
        if (http.Response.StatusCode == 404 && HttpMethods.IsGet(http.Request.Method) && !http.Request.Path.StartsWithSegments("/api"))
            await Html(http, await File.ReadAllTextAsync(yok)).ExecuteAsync(http);
    });
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(site),
        // Kod dosyalarının adı içeriğiyle, yazı tiplerininki sürümüyle değişir; tarayıcı bir yıl yeniden sormaz
        OnPrepareResponse = c =>
        {
            if (c.File.Name.EndsWith(".woff2") || c.File.Name.EndsWith(".js") || c.File.Name.EndsWith(".css"))
                c.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        },
    });

    app.MapGet("/", async (HttpContext http, IcerikDeposu depo, ZiyaretSayaci sayac) =>
    {
        // Admin'in kendi ziyaretleri sayılmaz
        if (http.User.Identity?.IsAuthenticated != true) sayac.Say(http.Request);
        return Html(http, Sayfa.Doldur(await File.ReadAllTextAsync(index), depo.Oku(), adres));
    });
    app.MapGet("/admin", async (HttpContext http) =>
    {
        http.Response.Headers["X-Robots-Tag"] = "noindex";
        return Html(http, await File.ReadAllTextAsync(index));
    });
}

app.Run();

async Task<IResult> Yukle(IFormFile dosya, string turHatasi, params string[] turler)
{
    if (dosya.Length > DosyaSiniri) return Results.Problem("Dosya en fazla 5 MB olabilir.", statusCode: 400);
    using var bellek = new MemoryStream();
    await dosya.CopyToAsync(bellek);
    var bayt = bellek.ToArray();
    if (Uzanti(bayt) is not { } uzanti || !turler.Contains(uzanti)) return Results.Problem(turHatasi, statusCode: 400);
    var ad = Guid.NewGuid().ToString("N") + uzanti;
    await File.WriteAllBytesAsync(Path.Combine(dosyalar, ad), bayt);
    return Results.Ok(new { adres = $"/api/dosya/{ad}" });
}

static IResult Html(HttpContext http, string html)
{
    // Tarayıcı satır sonlarını \n yaptıktan sonra özet alır
    html = html.ReplaceLineEndings("\n");
    http.Response.Headers.CacheControl = "no-cache";
    http.Response.Headers.ContentSecurityPolicy = Sayfa.GuvenlikIlkesi(html);
    return Results.Content(html, "text/html; charset=utf-8");
}

// IPv6'da tek kişi milyarlarca adres kullanabilir; sınır /64 bloğuna uygulanır
static string Ziyaretci(HttpContext http)
{
    var ip = http.Connection.RemoteIpAddress;
    if (ip is null) return "";
    if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
    return ip.AddressFamily == AddressFamily.InterNetworkV6 ? new IPAddress([.. ip.GetAddressBytes()[..8], .. new byte[8]]).ToString() : ip.ToString();
}

static byte[] Ozet(string s) => SHA256.HashData(Encoding.UTF8.GetBytes(s));

// Türü dosya adından değil içeriğin ilk baytlarından anla
static string? Uzanti(ReadOnlySpan<byte> b) =>
    b.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]) ? ".jpg"
    : b.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]) ? ".png"
    : b.Length > 12 && b.StartsWith("RIFF"u8) && b[8..12].SequenceEqual("WEBP"u8) ? ".webp"
    : b.StartsWith("%PDF-"u8) ? ".pdf"
    : null;

record GirisIstegi(string Sifre);
