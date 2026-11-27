using CargoTrack.Business.Exceptions;
using CargoTrack.Business.Services.Abstract;
using CargoTrack.DTO.Cargos;
using CargoTrack.Entity.Enums;
using CargoTrack.WebUI.Extensions;
using CargoTrack.WebUI.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.Globalization;

namespace CargoTrack.WebUI.Areas.Manager.Controllers;

// Kargo kabul (gişe). İnce controller: fiyat, SLA, takip no, şube, sahiplik kontrolleri hep CargoService'te.
public class CargoController : ManagerBaseController
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    private readonly ICargoService _cargoService;
    private readonly ICustomerService _customerService;
    private readonly ILookupService _lookupService;

    public CargoController(ICargoService cargoService, ICustomerService customerService, ILookupService lookupService)
    {
        _cargoService = cargoService;
        _customerService = customerService;
        _lookupService = lookupService;
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await FillLookupsAsync();
        return View(new CargoCreateDto());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CargoCreateDto dto)
    {
        if (ModelState.IsValid)
        {
            try
            {
                var id = await _cargoService.CreateAsync(dto);
                TempData[TempDataKeys.Success] = "Kargo kabul edildi.";
                return RedirectToAction(nameof(Summary), new { id });   // PRG: F5 ikinci kargo oluşturmaz
            }
            catch (BusinessException ex) when (ex is not NotFoundException)
            {
                ModelState.AddBusinessError(ex);
            }
        }

        await FillLookupsAsync();
        return View(dto);
    }

    // Fiyat önizleme (AJAX). Kayıt yapmaz ama yine POST + anti-forgery: formun tamamı gönderiliyor
    // ve sadece bizim sayfamızdan çağrılabilsin.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Quote(CargoCreateDto dto)
    {
        try
        {
            var quote = await _cargoService.QuoteAsync(dto);
            var p = quote.Price;
            return Json(new
            {
                ok = true,
                desi = p.Desi.ToString("0.##", Tr),
                chargeableWeight = p.ChargeableWeight.ToString("0.##", Tr),
                zone = p.Zone.GetDisplayName(),
                deliveryType = p.DeliveryType.GetDisplayName(),
                basePrice = Money(p.BasePrice),
                extras = p.ExtraServiceLines.Select(l => new { name = l.Service.GetDisplayName(), fee = Money(l.Fee) }),
                total = Money(p.TotalPrice),
                estimatedDeliveryDate = quote.EstimatedDeliveryDate.ToString("dd MMMM yyyy dddd", Tr)
            });
        }
        catch (BusinessException ex)
        {
            var errors = ex is ValidationFailedException v ? v.Errors : [ex.Message];
            return Json(new { ok = false, errors });
        }
    }

    // Telefonla müşteri arama (AJAX). Tam numara gerekir; kısmi aramada boş liste döner.
    [HttpGet]
    public async Task<IActionResult> SearchCustomers(string? phone)
        => Json(await _customerService.FindByPhoneAsync(phone));

    [HttpGet]
    public async Task<IActionResult> Summary(int id)
        => View(await _cargoService.GetSummaryAsync(id));   // başka şubenin kargosu → NotFound → 404

    private static string Money(decimal value) => value.ToString("N2", Tr) + " TL";

    private async Task FillLookupsAsync()
    {
        ViewBag.Branches = new SelectList(await _lookupService.GetBranchesAsync(), "Id", "Text");
        ViewBag.Cities = new SelectList(await _lookupService.GetCitiesAsync(), "Id", "Text");
        ViewBag.ExtraServices = Enum.GetValues<ExtraService>().Where(s => s != ExtraService.None).ToList();
    }
}
