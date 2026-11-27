using CargoTrack.Business.Exceptions;
using CargoTrack.Business.Services.Abstract;
using CargoTrack.DTO.Branches;
using CargoTrack.WebUI.Extensions;
using CargoTrack.WebUI.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CargoTrack.WebUI.Areas.Admin.Controllers;

// İnce controller: HTTP'yi (form, redirect, mesaj) bilir, iş kuralını bilmez. Kurallar BranchService'te.
public class BranchController : AdminBaseController
{
    private readonly IBranchService _branchService;
    private readonly ILookupService _lookupService;

    public BranchController(IBranchService branchService, ILookupService lookupService)
    {
        _branchService = branchService;
        _lookupService = lookupService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? search, int page = 1)
    {
        ViewBag.Search = search;
        return View(await _branchService.GetPagedAsync(search, page));
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await FillLookupsAsync(currentTransferCenterId: null);
        return View(new BranchFormDto());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(BranchFormDto dto)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await _branchService.CreateAsync(dto);
                TempData[TempDataKeys.Success] = $"{dto.Name} eklendi.";
                return RedirectToAction(nameof(Index)); // PRG
            }
            // NotFound'u yakalamıyoruz: "kayıt yok" forma yazılacak bir hata değil, 404 sayfası (middleware)
            catch (BusinessException ex) when (ex is not NotFoundException)
            {
                ModelState.AddBusinessError(ex);
            }
        }

        await FillLookupsAsync(currentTransferCenterId: null);
        return View(dto);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var dto = await _branchService.GetForEditAsync(id); // yoksa NotFoundException → 404
        await FillLookupsAsync(dto.TransferCenterId);
        return View(dto);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, BranchFormDto dto)
    {
        dto.Id = id; // Id'yi URL'den al: hidden alan elle değiştirilse bile başka kaydı ezemez

        if (ModelState.IsValid)
        {
            try
            {
                await _branchService.UpdateAsync(dto);
                TempData[TempDataKeys.Success] = $"{dto.Name} güncellendi.";
                return RedirectToAction(nameof(Index));
            }
            catch (BusinessException ex) when (ex is not NotFoundException)
            {
                ModelState.AddBusinessError(ex);
            }
        }

        await FillLookupsAsync(dto.TransferCenterId);
        return View(dto);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetActive(int id, bool isActive)
    {
        await _branchService.SetActiveAsync(id, isActive);
        TempData[TempDataKeys.Success] = isActive ? "Şube aktif yapıldı." : "Şube pasif yapıldı.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            await _branchService.DeleteAsync(id);
            TempData[TempDataKeys.Success] = "Şube silindi.";
        }
        catch (BusinessException ex) when (ex is not NotFoundException)
        {
            // Listede kal, kırmızı uyarı göster ("bağlı kayıt var, pasif yapın")
            TempData[TempDataKeys.Error] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task FillLookupsAsync(int? currentTransferCenterId)
    {
        ViewBag.Cities = new SelectList(await _lookupService.GetCitiesAsync(), "Id", "Text");
        ViewBag.TransferCenters = new SelectList(
            await _lookupService.GetTransferCentersAsync(currentTransferCenterId), "Id", "Text");
    }
}
