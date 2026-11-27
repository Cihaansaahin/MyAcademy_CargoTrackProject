using CargoTrack.Business.Exceptions;
using CargoTrack.Business.Services.Abstract;
using CargoTrack.DTO.TransferCenters;
using CargoTrack.WebUI.Extensions;
using CargoTrack.WebUI.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CargoTrack.WebUI.Areas.Admin.Controllers;

// BranchController ile aynı kalıp
public class TransferCenterController : AdminBaseController
{
    private readonly ITransferCenterService _transferCenterService;
    private readonly ILookupService _lookupService;

    public TransferCenterController(ITransferCenterService transferCenterService, ILookupService lookupService)
    {
        _transferCenterService = transferCenterService;
        _lookupService = lookupService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? search, int page = 1)
    {
        ViewBag.Search = search;
        return View(await _transferCenterService.GetPagedAsync(search, page));
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await FillLookupsAsync();
        return View(new TransferCenterFormDto());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TransferCenterFormDto dto)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await _transferCenterService.CreateAsync(dto);
                TempData[TempDataKeys.Success] = $"{dto.Name} eklendi.";
                return RedirectToAction(nameof(Index));
            }
            catch (BusinessException ex) when (ex is not NotFoundException)
            {
                ModelState.AddBusinessError(ex);
            }
        }

        await FillLookupsAsync();
        return View(dto);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var dto = await _transferCenterService.GetForEditAsync(id);
        await FillLookupsAsync();
        return View(dto);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, TransferCenterFormDto dto)
    {
        dto.Id = id;

        if (ModelState.IsValid)
        {
            try
            {
                await _transferCenterService.UpdateAsync(dto);
                TempData[TempDataKeys.Success] = $"{dto.Name} güncellendi.";
                return RedirectToAction(nameof(Index));
            }
            catch (BusinessException ex) when (ex is not NotFoundException)
            {
                ModelState.AddBusinessError(ex);
            }
        }

        await FillLookupsAsync();
        return View(dto);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetActive(int id, bool isActive)
    {
        try
        {
            await _transferCenterService.SetActiveAsync(id, isActive);
            TempData[TempDataKeys.Success] = isActive ? "Transfer merkezi aktif yapıldı." : "Transfer merkezi pasif yapıldı.";
        }
        catch (BusinessException ex) when (ex is not NotFoundException)
        {
            TempData[TempDataKeys.Error] = ex.Message; // "aktif şubesi var"
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            await _transferCenterService.DeleteAsync(id);
            TempData[TempDataKeys.Success] = "Transfer merkezi silindi.";
        }
        catch (BusinessException ex) when (ex is not NotFoundException)
        {
            TempData[TempDataKeys.Error] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task FillLookupsAsync()
        => ViewBag.Cities = new SelectList(await _lookupService.GetCitiesAsync(), "Id", "Text");
}
