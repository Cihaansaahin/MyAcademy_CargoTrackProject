namespace CargoTrack.WebUI.Middlewares;

// FAZ 14.2b — TARAYICIYA GÜVENLİK TALİMATLARI (her cevaba, statik dosyalar ve hata sayfaları dahil).
//
// Neden OnStarting? GlobalExceptionMiddleware hata anında Response.Clear() çağırır → o ana kadar yazılmış
// başlıklar silinir. OnStarting geri çağrısı Clear'dan etkilenmez ve cevabın İLK baytı gönderilmeden hemen önce
// çalışır: hata sayfası da başlıkları alır. Varsa dokunmaz (bir action kendi değerini bilerek koyduysa o kalır).
public class SecurityHeadersMiddleware
{
    // CONTENT-SECURITY-POLICY: "bu sayfa hangi kaynaklardan ne yükleyebilir?" beyaz listesi.
    //
    // SIKI olanlar (asıl kazanç):
    //   frame-ancestors 'none' → başka site bizi <iframe>'e koyamaz (clickjacking). X-Frame-Options'ın modern hali.
    //   object-src 'none'      → Flash/eklenti yok.
    //   base-uri 'self'        → enjekte edilen <base href> ile göreli linkler başka siteye çevrilemez.
    //   form-action 'self'     → formlar (giriş formu dahil) sadece bize gönderilebilir.
    //   default/connect 'self' → fetch/XHR sadece kendi sunucumuza (veri dışarı sızdırılamaz).
    //   Dış kaynaklar ADI ADINA: Tailwind Play CDN, Chart.js'in SABİT sürümlü dosyası, Google Fonts.
    //
    // BİLEREK GEVŞEK bırakılanlar (bugün kapatmak sayfaları kırar):
    //   script-src 'unsafe-inline' → view'larda inline <script> blokları (Admin dashboard grafikleri, kargo kabul formu,
    //     takip geçmişi) ve onclick/onsubmit="return confirm(...)" öznitelikleri var. Nonce ile blokları korumak mümkün
    //     ama inline olay öznitelikleri nonce alamaz; önce hepsinin site.js'e taşınması gerekir (ayrı iş).
    //   style-src 'unsafe-inline'  → Tailwind Play CDN stili çalışma anında <style> olarak enjekte eder; ayrıca
    //     view'larda style="..." öznitelikleri var. Tailwind derlenmiş CSS'e geçince kaldırılabilir.
    //   img-src data:              → kabul fişindeki QR kodu data:image/png URI'si; Bootstrap CSS'i de data: SVG kullanır.
    public const string ContentSecurityPolicy =
        "default-src 'self'; " +
        "script-src 'self' 'unsafe-inline' https://cdn.tailwindcss.com https://cdn.jsdelivr.net/npm/chart.js@4.4.7/dist/chart.umd.js; " +
        "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; " +
        "font-src 'self' https://fonts.gstatic.com; " +
        "img-src 'self' data:; " +
        "connect-src 'self'; " +
        "object-src 'none'; " +
        "base-uri 'self'; " +
        "form-action 'self'; " +
        "frame-ancestors 'none'";

    // Sadece Development: Visual Studio / dotnet watch'ın "tarayıcıyı yenile" ve Browser Link özelliği
    // localhost'un BAŞKA bir portuna WebSocket açar. 'self' sadece aynı portu kapsadığı için ekleniyor.
    public const string DevelopmentConnectSources = " ws://localhost:* wss://localhost:* http://localhost:* https://localhost:*";

    public static readonly IReadOnlyDictionary<string, string> StaticHeaders = new Dictionary<string, string>
    {
        // Tarayıcı Content-Type'ı tahmin etmesin (yüklenen .txt'yi script sanmasın)
        ["X-Content-Type-Options"] = "nosniff",
        // Eski tarayıcılar için çerçeve yasağı (yenileri CSP frame-ancestors'a bakar)
        ["X-Frame-Options"] = "DENY",
        // Başka siteye giderken tam adres (ör. /takip/MYC-2026-... ya da ?search=) Referer'da sızmasın, sadece alan adı gitsin
        ["Referrer-Policy"] = "strict-origin-when-cross-origin",
        // Kamera, mikrofon, konum hiçbir sayfada kullanılmıyor → kimseye (gömülü içerik dahil) verilmez
        ["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()"
    };

    private readonly RequestDelegate _next;
    private readonly string _contentSecurityPolicy;

    public SecurityHeadersMiddleware(RequestDelegate next, IWebHostEnvironment environment)
    {
        _next = next;
        _contentSecurityPolicy = BuildContentSecurityPolicy(environment.IsDevelopment());
    }

    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            Apply(context.Response.Headers, _contentSecurityPolicy);
            return Task.CompletedTask;
        });

        return _next(context);
    }

    public static string BuildContentSecurityPolicy(bool isDevelopment)
        => isDevelopment
            ? ContentSecurityPolicy.Replace("connect-src 'self'", "connect-src 'self'" + DevelopmentConnectSources)
            : ContentSecurityPolicy;

    // Saf: sadece başlık sözlüğüne yazar → birim testli
    public static void Apply(IHeaderDictionary headers, string contentSecurityPolicy)
    {
        foreach (var (name, value) in StaticHeaders)
            headers.TryAdd(name, value);

        headers.TryAdd("Content-Security-Policy", contentSecurityPolicy);
    }
}

public static class SecurityHeadersExtensions
{
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app)
        => app.UseMiddleware<SecurityHeadersMiddleware>();
}
