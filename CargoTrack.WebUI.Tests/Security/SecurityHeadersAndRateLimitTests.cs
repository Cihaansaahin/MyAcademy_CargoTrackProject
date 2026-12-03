using CargoTrack.DTO.Auth;
using CargoTrack.WebUI.Controllers;
using CargoTrack.WebUI.Middlewares;
using CargoTrack.WebUI.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using System.Reflection;

namespace CargoTrack.WebUI.Tests.Security;

// FAZ 14.2b — güvenlik başlıkları ve istek sınırı politikalarının bekçi testleri.
public class SecurityHeadersAndRateLimitTests
{
    // ---------------- istek sınırı politikaları (yansıma) ----------------

    [Fact]
    public void LoginPostu_GirisPolitikasiniTasir()
    {
        var post = typeof(AccountController).GetMethod(nameof(AccountController.Login), [typeof(LoginDto)])!;
        Assert.True(post.IsDefined(typeof(HttpPostAttribute)));
        Assert.Equal(RateLimitPolicies.Login, post.GetCustomAttribute<EnableRateLimitingAttribute>()?.PolicyName);

        // Formu GÖRMEK sınırlanmaz: sadece gönderim (şifre denemesi) sayılır
        var get = typeof(AccountController).GetMethod(nameof(AccountController.Login), [typeof(string)])!;
        Assert.Null(get.GetCustomAttribute<EnableRateLimitingAttribute>());
    }

    [Fact]
    public void Takip_HerkeseAcikTakipPolitikasiniTasir()
        => Assert.Equal(RateLimitPolicies.PublicTracking,
            typeof(TrackingController).GetCustomAttribute<EnableRateLimitingAttribute>()?.PolicyName);

    // ---------------- güvenlik başlıkları ----------------

    [Fact]
    public void Apply_TumBasliklariYazar()
    {
        var headers = new HeaderDictionary();
        SecurityHeadersMiddleware.Apply(headers, SecurityHeadersMiddleware.ContentSecurityPolicy);

        Assert.Equal("nosniff", headers["X-Content-Type-Options"]);
        Assert.Equal("DENY", headers["X-Frame-Options"]);
        Assert.Equal("strict-origin-when-cross-origin", headers["Referrer-Policy"]);
        Assert.Equal("camera=(), microphone=(), geolocation=()", headers["Permissions-Policy"]);
        Assert.Equal(SecurityHeadersMiddleware.ContentSecurityPolicy, headers["Content-Security-Policy"]);
    }

    [Fact]
    public void Apply_VarOlanBasligiEzmez()
    {
        var headers = new HeaderDictionary { ["X-Frame-Options"] = "SAMEORIGIN" };
        SecurityHeadersMiddleware.Apply(headers, "default-src 'self'");
        Assert.Equal("SAMEORIGIN", headers["X-Frame-Options"]);
    }

    [Theory]
    [InlineData("frame-ancestors 'none'")]
    [InlineData("object-src 'none'")]
    [InlineData("base-uri 'self'")]
    [InlineData("form-action 'self'")]
    [InlineData("default-src 'self'")]
    [InlineData("https://cdn.jsdelivr.net/npm/chart.js@4.4.7/dist/chart.umd.js")]   // Admin dashboard grafikleri
    [InlineData("https://cdn.tailwindcss.com")]                                      // herkese açık sayfalar
    [InlineData("img-src 'self' data:")]                                             // kabul fişindeki QR (data URI)
    public void Csp_SikiVeGerekliKaynaklariIcerir(string directive)
        => Assert.Contains(directive, SecurityHeadersMiddleware.ContentSecurityPolicy);

    [Fact]
    public void Csp_ProductiondaLocalhostYok_DevelopmenttaYenilemeSoketineIzinVar()
    {
        Assert.DoesNotContain("localhost", SecurityHeadersMiddleware.BuildContentSecurityPolicy(isDevelopment: false));
        Assert.Contains("wss://localhost:*", SecurityHeadersMiddleware.BuildContentSecurityPolicy(isDevelopment: true));
    }

    [Fact]
    public async Task Middleware_HataSayfasindaResponseClearSonrasiDaBasliklarGelir()
    {
        var context = new DefaultHttpContext();
        var feature = new CapturingResponseFeature();
        context.Features.Set<IHttpResponseFeature>(feature);

        var middleware = new SecurityHeadersMiddleware(
            next: ctx =>
            {
                ctx.Response.Headers["X-Content-Type-Options"] = "yanlis";
                ctx.Response.Clear();   // GlobalExceptionMiddleware'in hata anındaki davranışı
                return Task.CompletedTask;
            },
            environment: new FakeEnvironment(Environments.Production));

        await middleware.InvokeAsync(context);
        await feature.FireOnStartingAsync();   // cevabın ilk baytından hemen önce

        Assert.Equal("nosniff", context.Response.Headers["X-Content-Type-Options"]);
        Assert.Equal("DENY", context.Response.Headers["X-Frame-Options"]);
        Assert.Equal(SecurityHeadersMiddleware.ContentSecurityPolicy, context.Response.Headers["Content-Security-Policy"]);
    }

    // DefaultHttpContext'in varsayılan cevap özelliği OnStarting'i hiç çağırmaz → yakalayıp elle tetikleyen sahte özellik
    private sealed class CapturingResponseFeature : HttpResponseFeature
    {
        private readonly List<(Func<object, Task> Callback, object State)> _onStarting = [];

        public override void OnStarting(Func<object, Task> callback, object state) => _onStarting.Add((callback, state));

        public async Task FireOnStartingAsync()
        {
            foreach (var (callback, state) in _onStarting)
                await callback(state);
        }
    }

    private sealed class FakeEnvironment(string environmentName) : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "CargoTrack.WebUI";
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
