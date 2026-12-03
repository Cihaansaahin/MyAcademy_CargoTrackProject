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

    private readonly ICargoTrackingService _trackingService;

    public TrackingController(ICargoTrackingService trackingService)
        => _trackingService = trackingService;

    // GET /takip                     → boş form
    // GET /takip?no=MYC-2026-849251  → formdan arama
    // GET /takip/MYC-2026-849251     → paylaşılan link / QR kod (Faz 11.3)
    // POST değil GET: arama hiçbir şeyi değiştirmez, link paylaşılabilir ve QR'a konabilir.
    [HttpGet("")]
    [HttpGet("{no}")]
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

        return View(model);
    }
}
