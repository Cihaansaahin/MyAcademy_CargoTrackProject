using CargoTrack.Business.Exceptions;
using CargoTrack.Business.Services.Abstract;
using CargoTrack.DTO.Cargos;
using CargoTrack.WebUI.Extensions;
using CargoTrack.WebUI.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CargoTrack.WebUI.Areas.Admin.Controllers;

// Merkez operasyon: TÜM kargolar (şube filtresi yok — servis rolden anlar).
// Admin'e özel iş: transfer merkezleri arası aktarma (sistemde TM personeli yok).
// Admin düzeltme hareketi GİREMEZ (personel kaydı yok) → AddCorrection action'ı burada bilerek yok.
public class CargoController : AdminBaseController
{
    private readonly ICargoService _cargoService;
    private readonly ILookupService _lookupService;

    public CargoController(ICargoService cargoService, ILookupService lookupService)
    {
        _cargoService = cargoService;
        _lookupService = lookupService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CargoListFilterDto filter)
    {
        ViewBag.Filter = filter;
        return View(await _cargoService.GetListAsync(filter));
    }

    [HttpGet]
    public async Task<IActionResult> Detail(int id)
    {
        var detail = await _cargoService.GetDetailAsync(id);   // yoksa NotFoundException → 404

        if (detail.CanTransferBetweenCenters)
        {
            // Hedef TM seçenekleri: aktif TM'ler, kargonun ŞU AN bulunduğu TM hariç (kendine aktarma anlamsız).
            // Bu form olmasaydı farklı TM'lere bağlı şubeler arasındaki kargo TM'de takılı kalırdı.
            var centers = (await _lookupService.GetTransferCentersAsync())
                .Where(t => t.Id != detail.CurrentTransferCenterId);
            ViewBag.TransferCenters = new SelectList(centers, "Id", "Text");
        }

        return View(detail);
    }

    // Genel hareket + TM → TM aktarma aynı uçtan (ChangeStatusAsync kimin ne yapabileceğine karar verir)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeStatus(int id, CargoStatusChangeDto dto)
    {
        dto.CargoId = id;   // Id'yi URL'den al (overposting)

        if (!ModelState.IsValid)
        {
            TempData[TempDataKeys.Error] = ModelState.ToErrorSummary();
            return RedirectToAction(nameof(Detail), new { id });
        }

        try
        {
            await _cargoService.ChangeStatusAsync(dto);
            TempData[TempDataKeys.Success] = $"Hareket kaydedildi: {dto.NewStatus.GetDisplayName()}.";
        }
        catch (BusinessException ex) when (ex is not NotFoundException)
        {
            TempData[TempDataKeys.Error] = ex.Message;
        }

        return RedirectToAction(nameof(Detail), new { id });
    }
}
