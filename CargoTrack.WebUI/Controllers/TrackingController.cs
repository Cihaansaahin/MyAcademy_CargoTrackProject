using CargoTrack.Business.Services.Abstract;
using CargoTrack.WebUI.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace CargoTrack.WebUI.Controllers;

// HERKESE AÇIK kargo takibi (Faz 11). Giriş yok → tek "anahtar" takip numarası.
// [AllowAnonymous]: bugün global bir [Authorize] yok ama ileride eklenirse bu sayfa kapanmasın (niyet açık yazılı).
// [EnableRateLimiting]: aynı IP'den dakikada en fazla 20 istek (Program.cs) → numara tahmin script'ini yavaşlatır.
[AllowAnonymous]
[EnableRateLimiting(RateLimitPolicy)]
[Route("takip")]
public class TrackingController : Controller
{
    public const string RateLimitPolicy = "public-tracking";

    // Rota adları: link/form üretirken "hangi adres" sorusu tek yerde.
    // Neden isim? /takip/MYC-... sayfasındayken asp-action="Index" ile üretilen link, mevcut sayfanın
    // {no} değerini (ambient value) tekrar kullanıp yine AYNI kargoya gidebilirdi.
    public const string SearchRoute = "TrackingSearch";   // /takip
    public const string DetailRoute = "TrackingDetail";   // /takip/MYC-2026-849251 (QR bu linki taşır, 11.3)

    private readonly ICargoTrackingService _trackingService;

    public TrackingController(ICargoTrackingService trackingService)
        => _trackingService = trackingService;

    // GET /takip                     → boş form
    // GET /takip?no=MYC-2026-849251  → formdan arama
    // GET /takip/MYC-2026-849251     → paylaşılan link / QR kod (Faz 11.3)
    // POST değil GET: arama hiçbir şeyi değiştirmez, link paylaşılabilir ve QR'a konabilir.
    [HttpGet("", Name = SearchRoute)]
    [HttpGet("{no}", Name = DetailRoute)]
    public async Task<IActionResult> Index(string? no)
    {
        // Arama motorları takip sayfalarını dizine eklemesin (link bir yerde paylaşılırsa bile)
        Response.Headers["X-Robots-Tag"] = "noindex, nofollow";

        var model = new PublicTrackingViewModel { Query = no?.Trim() };

        if (!string.IsNullOrWhiteSpace(no))
        {
            model.Result = await _trackingService.TrackAsync(no);
            model.NotFound = model.Result is null;
        }

        // Bulunduysa şablonun detay sayfası (cargo details.html), yoksa arama sayfası (index.html)
        return model.Result is not null ? View("Detail", model) : View(model);
    }
}
