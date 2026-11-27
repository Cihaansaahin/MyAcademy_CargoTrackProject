using CargoTrack.Business.Exceptions;
using CargoTrack.Business.Services.Abstract;
using CargoTrack.DTO.Employees;
using CargoTrack.WebUI.Extensions;
using CargoTrack.WebUI.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CargoTrack.WebUI.Areas.Admin.Controllers;

public class EmployeeController : AdminBaseController
{
    private readonly IEmployeeService _employeeService;
    private readonly ILookupService _lookupService;

    public EmployeeController(IEmployeeService employeeService, ILookupService lookupService)
    {
        _employeeService = employeeService;
        _lookupService = lookupService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? search, int? branchId, int page = 1)
    {
        ViewBag.Search = search;
        ViewBag.BranchId = branchId;
        ViewBag.Branches = new SelectList(await _lookupService.GetBranchesAsync(branchId), "Id", "Text", branchId);
        return View(await _employeeService.GetPagedAsync(search, branchId, page));
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await FillLookupsAsync(currentBranchId: null);
        return View(new EmployeeFormDto());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(EmployeeFormDto dto)
    {
        if (ModelState.IsValid)
        {
            try
            {
                var id = await _employeeService.CreateAsync(dto);
                TempData[TempDataKeys.Success] = $"{dto.FirstName} {dto.LastName} eklendi. İsterseniz giriş hesabı açabilirsiniz.";
                return RedirectToAction(nameof(Index));
            }
            catch (BusinessException ex) when (ex is not NotFoundException)
            {
                ModelState.AddBusinessError(ex);
            }
        }

        await FillLookupsAsync(currentBranchId: null);
        return View(dto);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var dto = await _employeeService.GetForEditAsync(id);
        await FillLookupsAsync(dto.BranchId);
        return View(dto);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, EmployeeFormDto dto)
    {
        dto.Id = id;

        if (ModelState.IsValid)
        {
            try
            {
                await _employeeService.UpdateAsync(dto);
                TempData[TempDataKeys.Success] = $"{dto.FirstName} {dto.LastName} güncellendi.";
                return RedirectToAction(nameof(Index));
            }
            catch (BusinessException ex) when (ex is not NotFoundException)
            {
                ModelState.AddBusinessError(ex);
            }
        }

        // Pasif şubedeki personeli düzenlerken mevcut şubesi listede kalsın
        var current = await _employeeService.GetForEditAsync(id);
        await FillLookupsAsync(current.BranchId);
        return View(dto);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            await _employeeService.DeleteAsync(id);
            TempData[TempDataKeys.Success] = "Personel silindi.";
        }
        catch (BusinessException ex) when (ex is not NotFoundException)
        {
            TempData[TempDataKeys.Error] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> CreateAccount(int id)
    {
        var employee = await _employeeService.GetForEditAsync(id); // yoksa 404
        ViewBag.EmployeeName = $"{employee.FirstName} {employee.LastName}";
        return View(new EmployeeAccountDto { EmployeeId = id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateAccount(int id, EmployeeAccountDto dto)
    {
        dto.EmployeeId = id;

        if (ModelState.IsValid)
        {
            try
            {
                await _employeeService.CreateAccountAsync(dto);
                TempData[TempDataKeys.Success] = $"Giriş hesabı açıldı: {dto.Email}";
                return RedirectToAction(nameof(Index));
            }
            catch (BusinessException ex) when (ex is not NotFoundException)
            {
                ModelState.AddBusinessError(ex);
            }
        }

        var employee = await _employeeService.GetForEditAsync(id);
        ViewBag.EmployeeName = $"{employee.FirstName} {employee.LastName}";
        return View(dto);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetAccountActive(int id, bool isActive)
    {
        try
        {
            await _employeeService.SetAccountActiveAsync(id, isActive);
            TempData[TempDataKeys.Success] = isActive
                ? "Giriş hesabı aktif yapıldı."
                : "Giriş hesabı pasif yapıldı; açık oturumu en geç 1 dakika içinde kapanır.";
        }
        catch (BusinessException ex) when (ex is not NotFoundException)
        {
            TempData[TempDataKeys.Error] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task FillLookupsAsync(int? currentBranchId)
        => ViewBag.Branches = new SelectList(await _lookupService.GetBranchesAsync(currentBranchId), "Id", "Text");
}
