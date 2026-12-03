using CargoTrack.Business.Exceptions;
using CargoTrack.Business.Services.Abstract;
using CargoTrack.DTO.Pricing;
using CargoTrack.WebUI.Extensions;
using CargoTrack.WebUI.Models;
using Microsoft.AspNetCore.Mvc;

namespace CargoTrack.WebUI.Areas.Admin.Controllers;

// FAZ 14.5a — Fiyat Kuralları. Kalıp TransferCenterController ile aynı (POST + anti-forgery + PRG).
// Sadece mevcut satırların fiyatı/ücreti değişir: ekleme ve silme yok (bkz. IPriceRuleService).
public class PriceRuleController : AdminBaseController
{
    private readonly IPriceRuleService _priceRuleService;

    public PriceRuleController(IPriceRuleService priceRuleService) => _priceRuleService = priceRuleService;

    [HttpGet]
    public async Task<IActionResult> Index()
        => View(await _priceRuleService.GetOverviewAsync());

    [HttpGet]
    public async Task<IActionResult> EditPrice(int id)
        => View(await _priceRuleService.GetPriceForEditAsync(id));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditPrice(int id, CargoPriceEditDto dto)
    {
        if (ModelState.IsValid)
        {
            try
            {
                var changed = await _priceRuleService.UpdatePriceAsync(new CargoPriceEditDto { Id = id, Price = dto.Price });
                TempData[TempDataKeys.Success] = changed ? "Tarife fiyatı güncellendi." : "Fiyat aynı, değişiklik yapılmadı.";
                return RedirectToAction(nameof(Index));
            }
            catch (BusinessException ex) when (ex is not NotFoundException)
            {
                ModelState.AddBusinessError(ex);
            }
        }

        // Ekrandaki bilgi alanları (bölge, bant, mevcut fiyat) formdan değil veritabanından; girilen değer korunur
        var model = await _priceRuleService.GetPriceForEditAsync(id);
        model.Price = dto.Price;
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> EditFee(int id)
        => View(await _priceRuleService.GetFeeForEditAsync(id));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditFee(int id, ExtraServiceFeeEditDto dto)
    {
        if (ModelState.IsValid)
        {
            try
            {
                var changed = await _priceRuleService.UpdateFeeAsync(new ExtraServiceFeeEditDto { Id = id, Fee = dto.Fee });
                TempData[TempDataKeys.Success] = changed ? "Ek hizmet ücreti güncellendi." : "Ücret aynı, değişiklik yapılmadı.";
                return RedirectToAction(nameof(Index));
            }
            catch (BusinessException ex) when (ex is not NotFoundException)
            {
                ModelState.AddBusinessError(ex);
            }
        }

        var model = await _priceRuleService.GetFeeForEditAsync(id);
        model.Fee = dto.Fee;
        return View(model);
    }
}
