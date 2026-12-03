using CargoTrack.Business.Services.Abstract;
using Microsoft.AspNetCore.Mvc;

namespace CargoTrack.WebUI.Areas.Admin.Controllers;

// Faz 13.1: Admin Genel Bakış. Veri TEK çağrıda gelir; grafikler (ViewComponent) bu modeli parametre olarak
// alır → DB'ye ikinci kez gidilmez. Rol kilidi iki katlı: AdminBaseController + servis (fail closed).
public class DashboardController : AdminBaseController
{
    private readonly ICargoService _cargoService;

    public DashboardController(ICargoService cargoService)
    {
        _cargoService = cargoService;
    }

    public async Task<IActionResult> Index()
        => View(await _cargoService.GetAdminDashboardAsync());
}
