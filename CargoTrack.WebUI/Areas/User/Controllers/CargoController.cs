using CargoTrack.Business.Services.Abstract;
using CargoTrack.DTO.MyCargos;
using Microsoft.AspNetCore.Mvc;

namespace CargoTrack.WebUI.Areas.User.Controllers;

// Faz 12.2: "Kargolarım". İnce controller: KİMİN kargosu olduğu burada değil, serviste (sorgudaki müşteri filtresi).
// Dikkat: hiçbir action customerId parametresi almaz; kimlik cookie'deki claim'den gelir.
public class CargoController : UserBaseController
{
    private readonly ICustomerCargoService _customerCargoService;

    public CargoController(ICustomerCargoService customerCargoService)
    {
        _customerCargoService = customerCargoService;
    }

    // /User/Cargo            → yoldaki kargolar
    // /User/Cargo?completed=true → tamamlananlar
    [HttpGet]
    public async Task<IActionResult> Index(MyCargoFilterDto filter)
    {
        ViewBag.Filter = filter;
        return View(await _customerCargoService.GetMyCargosAsync(filter));
    }

    // Başkasının kargosu (ya da olmayan Id) → NotFoundException → middleware 404
    [HttpGet]
    public async Task<IActionResult> Detail(int id)
        => View(await _customerCargoService.GetMyCargoDetailAsync(id));
}
