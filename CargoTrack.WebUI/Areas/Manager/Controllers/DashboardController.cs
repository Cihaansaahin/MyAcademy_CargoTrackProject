using CargoTrack.Business.Services.Abstract;
using Microsoft.AspNetCore.Mvc;

namespace CargoTrack.WebUI.Areas.Manager.Controllers;

// Faz 12.3: Şube Genel Bakış. İnce controller: hangi şubenin sayıları olduğu serviste
// (cookie'deki BranchId claim'i + ScopedCargos). Şubesiz hesap → servis fail closed.
public class DashboardController : ManagerBaseController
{
    private readonly ICargoService _cargoService;

    public DashboardController(ICargoService cargoService)
    {
        _cargoService = cargoService;
    }

    public async Task<IActionResult> Index()
        => View(await _cargoService.GetBranchDashboardAsync());
}
