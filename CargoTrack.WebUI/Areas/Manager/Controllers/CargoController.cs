using CargoTrack.Business.Exceptions;
using CargoTrack.Business.Services.Abstract;
using CargoTrack.Business.Tracking;
using CargoTrack.DTO.Cargos;
using CargoTrack.Entity.Enums;
using CargoTrack.WebUI.Controllers;
using CargoTrack.WebUI.Extensions;
using CargoTrack.WebUI.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.Globalization;

namespace CargoTrack.WebUI.Areas.Manager.Controllers;

// Kargo kabul (gişe) + şube kargoları (liste, detay, hareket, düzeltme).
// İnce controller: fiyat, SLA, takip no, şube filtresi, geçiş kuralları hep CargoService'te.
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
    {
        var summary = await _cargoService.GetSummaryAsync(id);   // başka şubenin kargosu → NotFound → 404

        // Faz 11.3: QR'a girecek MUTLAK takip linki (https://alan-adi/takip/MYC-...).
        // Rota adıyla üretilir (adres değişirse QR da değişir); area = "" → Manager area'sının dışındaki herkese açık sayfa.
        var trackingUrl = Url.RouteUrl(
            TrackingController.DetailRoute,
            new { area = "", no = summary.TrackingNumber },
            Request.Scheme)!;

        ViewBag.TrackingUrl = trackingUrl;
        ViewBag.TrackingQr = TrackingQrCode.ToPngDataUri(trackingUrl);
        return View(summary);
    }

    // ================= FAZ 8.3: ŞUBE KARGOLARI =================

    // GET: filtre query string'den bağlanır (?search=...&status=3&page=2) → link paylaşılabilir, geri tuşu çalışır
    [HttpGet]
    public async Task<IActionResult> Index(CargoListFilterDto filter)
    {
        ViewBag.Filter = filter;
        return View(await _cargoService.GetListAsync(filter));   // şube filtresi serviste (sorguda)
    }

    [HttpGet]
    public async Task<IActionResult> Detail(int id)
        => View(await _cargoService.GetDetailAsync(id));         // başka şubenin kargosu → 404

    // Yeni hareket. Hata da başarı da TempData ile detay sayfasına döner (PRG): F5 aynı hareketi ikinci kez yazmaz.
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

    // Düzeltme hareketi: geçmiş silinmez, açıklamalı yeni satır eklenir (kural serviste).
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddCorrection(int id, CargoCorrectionDto dto)
    {
        dto.CargoId = id;

        if (!ModelState.IsValid)
        {
            TempData[TempDataKeys.Error] = ModelState.ToErrorSummary();
            return RedirectToAction(nameof(Detail), new { id });
        }

        try
        {
            await _cargoService.AddCorrectionAsync(dto);
            TempData[TempDataKeys.Success] = "Düzeltme hareketi eklendi.";
        }
        catch (BusinessException ex) when (ex is not NotFoundException)
        {
            TempData[TempDataKeys.Error] = ex.Message;
        }

        return RedirectToAction(nameof(Detail), new { id });
    }

    // ================= FAZ 9: DAĞITIM LİSTESİ + TESLİMAT =================

    [HttpGet]
    public async Task<IActionResult> Distribution()
        => View(await _cargoService.GetDistributionListAsync());   // sadece şubenin dağıtımdaki kargoları

    [HttpGet]
    public async Task<IActionResult> Deliver(int id)
    {
        var detail = await _cargoService.GetDetailAsync(id);       // başka şubenin kargosu → 404
        if (!detail.CanDeliver)
        {
            TempData[TempDataKeys.Error] = "Bu kargo şu an sizin şubenizden teslim edilemez.";
            return RedirectToAction(nameof(Detail), new { id });
        }

        ViewBag.Detail = detail;
        return View(new CargoDeliverDto { CargoId = id, ExpectedStatus = detail.Summary.Status });
    }

    // Teslim POST: hata olursa PRG DEĞİL, form geri gösterilir (teslim alan adı/not kaybolmasın).
    // Kod alanı ise view'da her zaman BOŞ gelir: yanlış girilen kod sayfada geri yazılmaz.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Deliver(int id, CargoDeliverDto dto)
    {
        dto.CargoId = id;   // URL'den (overposting)

        if (ModelState.IsValid)
        {
            try
            {
                await _cargoService.DeliverAsync(dto);
                TempData[TempDataKeys.Success] = "Kargo teslim edildi.";
                return RedirectToAction(nameof(Detail), new { id });
            }
            catch (BusinessException ex) when (ex is not NotFoundException)
            {
                ModelState.AddBusinessError(ex);
            }
        }

        // Kalan deneme hakkı / kilit bilgisi güncel olsun diye detay yeniden okunur
        var detail = await _cargoService.GetDetailAsync(id);
        if (!detail.CanDeliver)
        {
            // Bu arada başkası teslim etti / durum değişti: formu göstermenin anlamı yok
            TempData[TempDataKeys.Error] = ModelState.ToErrorSummary();
            return RedirectToAction(nameof(Detail), new { id });
        }

        ViewBag.Detail = detail;
        return View(dto);
    }

    // Yeni teslim kodu (kilit, ulaşmayan SMS, kod sistemi öncesi dağıtıma çıkmış kargo)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResendDeliveryCode(int id, CargoStatus expectedStatus, bool returnToDeliver = false)
    {
        try
        {
            await _cargoService.ResendDeliveryCodeAsync(id, expectedStatus);
            TempData[TempDataKeys.Success] = "Alıcıya yeni teslim kodu gönderildi. Önceki kod artık geçersiz.";
        }
        catch (BusinessException ex) when (ex is not NotFoundException)
        {
            TempData[TempDataKeys.Error] = ex.Message;
        }

        return returnToDeliver
            ? RedirectToAction(nameof(Deliver), new { id })
            : RedirectToAction(nameof(Detail), new { id });
    }

    // ================= FAZ 10: TESLİM EDİLEMEDİ =================

    [HttpGet]
    public async Task<IActionResult> ReportFailure(int id)
    {
        var detail = await _cargoService.GetDetailAsync(id);       // başka şubenin kargosu → 404
        if (!detail.CanReportFailure)
        {
            TempData[TempDataKeys.Error] = "Bu kargo için şu an teslim edilemedi bildirimi yapılamaz.";
            return RedirectToAction(nameof(Detail), new { id });
        }

        ViewBag.Detail = detail;
        return View(new CargoDeliveryFailDto { CargoId = id, ExpectedStatus = detail.Summary.Status });
    }

    // Hata olursa form geri gösterilir (yazılan açıklama kaybolmasın); başarıda PRG ile detaya.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReportFailure(int id, CargoDeliveryFailDto dto)
    {
        dto.CargoId = id;   // URL'den (overposting)

        if (ModelState.IsValid)
        {
            try
            {
                var returnStarted = await _cargoService.ReportDeliveryFailureAsync(dto);
                TempData[TempDataKeys.Success] = returnStarted
                    ? "Teslim edilemedi olarak kaydedildi. Deneme hakkı doldu: iade süreci otomatik başladı, göndericiye SMS gönderildi."
                    : "Teslim edilemedi olarak kaydedildi. Kargo şubede, yeniden dağıtım bekliyor.";
                return RedirectToAction(nameof(Detail), new { id });
            }
            catch (BusinessException ex) when (ex is not NotFoundException)
            {
                ModelState.AddBusinessError(ex);
            }
        }

        var detail = await _cargoService.GetDetailAsync(id);
        if (!detail.CanReportFailure)
        {
            TempData[TempDataKeys.Error] = ModelState.ToErrorSummary();
            return RedirectToAction(nameof(Detail), new { id });
        }

        ViewBag.Detail = detail;
        return View(dto);
    }

    // Faz 10.3: sorunlu kargolar (teslim edilemedi + iade sürecinde)
    [HttpGet]
    public async Task<IActionResult> Problems()
        => View(await _cargoService.GetProblemCargosAsync());

    // Faz 10.2: iade edilen kargo göndericiye teslim edildi (PRG, detaya döner)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CompleteReturn(int id, CargoStatus expectedStatus)
    {
        try
        {
            await _cargoService.CompleteReturnAsync(id, expectedStatus);
            TempData[TempDataKeys.Success] = "Kargo göndericiye iade edildi.";
        }
        catch (BusinessException ex) when (ex is not NotFoundException)
        {
            TempData[TempDataKeys.Error] = ex.Message;
        }

        return RedirectToAction(nameof(Detail), new { id });
    }

    private static string Money(decimal value) => value.ToString("N2", Tr) + " TL";

    private async Task FillLookupsAsync()
    {
        ViewBag.Branches = new SelectList(await _lookupService.GetBranchesAsync(), "Id", "Text");
        ViewBag.Cities = new SelectList(await _lookupService.GetCitiesAsync(), "Id", "Text");
        ViewBag.ExtraServices = Enum.GetValues<ExtraService>().Where(s => s != ExtraService.None).ToList();
    }
}
