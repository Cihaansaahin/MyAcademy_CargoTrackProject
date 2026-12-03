using CargoTrack.Business.Services.Abstract;
using Microsoft.AspNetCore.Mvc;

namespace CargoTrack.WebUI.Areas.User.Controllers;

public class DashboardController : UserBaseController
{
    private readonly ICustomerCargoService _customerCargoService;

    public DashboardController(ICustomerCargoService customerCargoService)
    {
        _customerCargoService = customerCargoService;
    }

    public async Task<IActionResult> Index()
        => View(await _customerCargoService.GetDashboardAsync());
}
