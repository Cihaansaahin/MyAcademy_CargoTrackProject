using CargoTrack.Business.Extensions;
using CargoTrack.Business.Services.Abstract;
using CargoTrack.WebUI.Security;
using Microsoft.AspNetCore.RateLimiting;
using CargoTrack.WebUI.Middlewares;
using CargoTrack.WebUI.ModelBinding;
using CargoTrack.WebUI.Services;
using Microsoft.AspNetCore.Identity;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// Faz 14.2b: "Server: Kestrel" başlığı gönderilmez (saldırgana sunucu yazılımını söylemenin faydası yok).
builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

// Add services to the container.
builder.Services.AddControllersWithViews(options =>
{
    // Model binding'in kendi (İngilizce) mesajları: ör. sayı alanına "abc" ya da boş seçim gelirse
    var messages = options.ModelBindingMessageProvider;
    messages.SetValueMustNotBeNullAccessor(_ => "Bu alan zorunludur.");
    messages.SetAttemptedValueIsInvalidAccessor((value, field) => $"'{value}' değeri {field} için geçersiz.");
    messages.SetValueMustBeANumberAccessor(field => $"{field} sayı olmalıdır.");
    messages.SetMissingBindRequiredValueAccessor(field => $"{field} zorunludur.");

    // Ondalık sayılar kültürden bağımsız okunur ("2.5" tr-TR'de 25 olmasın). Başa eklenir: önce bu denenir.
    options.ModelBinderProviders.Insert(0, new InvariantDecimalModelBinderProvider());
});

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("DefaultConnection bulunamadı.");

// Faz 9: teslim kodu HMAC anahtarı. Repoda DEĞİL, User Secrets'ta (DeliveryCode:HmacKey).
// Yoksa uygulama hiç açılmaz: anahtarsız "çalışıyor gibi" görünmesi sessiz felaket olurdu.
var deliveryCodeKey = builder.Configuration["DeliveryCode:HmacKey"]
    ?? throw new InvalidOperationException("DeliveryCode:HmacKey bulunamadı. WebUI → Manage User Secrets'a ekleyin.");

builder.Services.AddBusinessLayer(connectionString, deliveryCodeKey);

//  Business sözleşmeyi yazdı, uygulama WebUI'da
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();

// Login cookie ayarları: yollar WebUI'ın bilgisi olduğu için burada
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";              // 401 → buraya
    options.AccessDeniedPath = "/Account/AccessDenied"; // 403 → buraya
    options.LogoutPath = "/Account/Logout";

    options.Cookie.Name = "CargoTrack.Auth";
    options.Cookie.HttpOnly = true;                          // JavaScript okuyamaz
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always; // sadece HTTPS
    options.Cookie.SameSite = SameSiteMode.Lax;

    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
});

// Cookie'deki security stamp DB'dekiyle ne sıklıkla karşılaştırılsın? Varsayılan 30 dk:
// pasif yapılan personel 30 dk daha içeride kalabilirdi. 1 dk = kullanıcı başına dakikada en fazla 1 küçük sorgu.
// Kontrol geçerse claim'ler de yeniden üretilir (şube bilgisi tazelenir).
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
    options.ValidationInterval = TimeSpan.FromMinutes(1));

// Faz 11: herkese açık takip için İSTEK SINIRI (rate limiting).
// Takip no'da yıl başına 900.000 ihtimal var; sınırsız olsaydı bir script hepsini birkaç saatte dener,
// bulduğu her numaranın durumunu ve il/ilçesini toplardı. Sınır: aynı IP'den dakikada 20 istek.
// Gerçek kullanıcı (birkaç sorgu) etkilenmez; deneme script'i günde ~29 bin istekle sınırlanır.
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy(RateLimitPolicies.PublicTracking, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            // Her IP ayrı kova. (Uygulama ileride proxy/load balancer arkasına geçerse
            // gerçek IP için ForwardedHeaders ayarı gerekir; yoksa herkes tek kovaya düşer.)
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0   // sıraya alma yok: sınır aşılınca hemen 429
            }));

    // Faz 14.2b: giriş formu için IP başına sınır. Hesap kilidi (5 yanlış / 5 dk) TEK hesabı korur;
    // ama bir IP aynı şifreyi yüzlerce hesaba deneyebilir (password spraying) ya da herkesi kasten kilitleyebilir.
    // Dakikada 10 deneme: şifresini unutan gerçek kullanıcı etkilenmez, toplu deneme yavaşlar.
    options.AddPolicy(RateLimitPolicies.Login, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        var response = context.HttpContext.Response;
        response.Headers.RetryAfter = "60";
        response.ContentType = "text/plain; charset=utf-8";
        // Mesaj, isteği reddeden politikaya göre (endpoint'teki [EnableRateLimiting] adı)
        var policy = context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName;
        var message = policy switch
        {
            RateLimitPolicies.PublicTracking => "Çok fazla takip sorgusu yaptınız. Lütfen bir dakika sonra tekrar deneyin.",
            RateLimitPolicies.Login => "Çok fazla giriş denemesi yaptınız. Lütfen bir dakika sonra tekrar deneyin.",
            _ => "Çok fazla istek gönderdiniz. Lütfen bir dakika sonra tekrar deneyin."
        };
        await response.WriteAsync(message, cancellationToken);
    };
});

var app = builder.Build();

await app.Services.InitializeBusinessLayerAsync(
    includeDemoData: app.Environment.IsDevelopment());

// Configure the HTTP request pipeline.
// En dışta: sonraki her middleware'in ve controller'ın hatasını yakalar.
// UseRouting'den ÖNCE olmalı ki hata sayfasına yeniden yönlendirince routing tekrar çalışsın.
app.UseMiddleware<GlobalExceptionMiddleware>();

// Faz 14.2b: güvenlik başlıkları (CSP, nosniff, frame yasağı...). Statik dosyalardan ve routing'den ÖNCE:
// her cevap (CSS/JS, hata sayfası, 429 dahil) başlıkları alır.
app.UseSecurityHeaders();

if (!app.Environment.IsDevelopment())
{
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

// Önce kimsin (cookie'yi oku), sonra ne yapabilirsin (rol kontrolü) — sıra önemli
app.UseAuthentication();
app.UseAuthorization();

// Endpoint'e özel politika ([EnableRateLimiting]) okunabilsin diye UseRouting'den SONRA
app.UseRateLimiter();

app.MapStaticAssets();

// Area rotası default'tan ÖNCE: /Admin/Dashboard gibi adresler önce burada eşleşsin
app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
