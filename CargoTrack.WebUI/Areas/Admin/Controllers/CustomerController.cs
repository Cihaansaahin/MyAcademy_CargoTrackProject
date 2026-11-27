using CargoTrack.Business.Exceptions;
using CargoTrack.Business.Services.Abstract;
using CargoTrack.DTO.Customers;
using CargoTrack.WebUI.Extensions;
using CargoTrack.WebUI.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CargoTrack.WebUI.Areas.Admin.Controllers;

public class CustomerController : AdminBaseController
{
    private readonly ICustomerService _customerService;
    private readonly ILookupService _lookupService;

    public CustomerController(ICustomerService customerService, ILookupService lookupService)
    {
        _customerService = customerService;
        _lookupService = lookupService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? search, int page = 1)
    {
        ViewBag.Search = search;
        return View(await _customerService.GetPagedAsync(search, page));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
        => View(await _customerService.GetDetailAsync(id));

    [HttpGet]
    public IActionResult Create() => View(new CustomerFormDto());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CustomerFormDto dto)
    {
        if (ModelState.IsValid)
        {
            try
            {
                var id = await _customerService.CreateAsync(dto);
                TempData[TempDataKeys.Success] = "Müşteri eklendi. Şimdi adres ekleyebilirsiniz.";
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (BusinessException ex) when (ex is not NotFoundException)
            {
                ModelState.AddBusinessError(ex);
            }
        }

        return View(dto);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
        => View(await _customerService.GetForEditAsync(id));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, CustomerFormDto dto)
    {
        dto.Id = id;

        if (ModelState.IsValid)
        {
            try
            {
                await _customerService.UpdateAsync(dto);
                TempData[TempDataKeys.Success] = "Müşteri güncellendi.";
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (BusinessException ex) when (ex is not NotFoundException)
            {
                ModelState.AddBusinessError(ex);
            }
        }

        return View(dto);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            await _customerService.DeleteAsync(id);
            TempData[TempDataKeys.Success] = "Müşteri silindi.";
            return RedirectToAction(nameof(Index));
        }
        catch (BusinessException ex) when (ex is not NotFoundException)
        {
            TempData[TempDataKeys.Error] = ex.Message;
            return RedirectToAction(nameof(Details), new { id });
        }
    }

    [HttpGet]
    public async Task<IActionResult> AddAddress(int customerId)
    {
        var customer = await _customerService.GetDetailAsync(customerId); // yoksa 404
        await FillAddressLookupsAsync(customer);
        return View(new AddressFormDto { CustomerId = customerId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddAddress(int customerId, AddressFormDto dto)
    {
        dto.CustomerId = customerId;

        if (ModelState.IsValid)
        {
            try
            {
                await _customerService.AddAddressAsync(dto);
                TempData[TempDataKeys.Success] = "Adres eklendi.";
                return RedirectToAction(nameof(Details), new { id = customerId });
            }
            catch (BusinessException ex) when (ex is not NotFoundException)
            {
                ModelState.AddBusinessError(ex);
            }
        }

        await FillAddressLookupsAsync(await _customerService.GetDetailAsync(customerId));
        return View(dto);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteAddress(int customerId, int addressId)
    {
        try
        {
            await _customerService.DeleteAddressAsync(customerId, addressId);
            TempData[TempDataKeys.Success] = "Adres silindi.";
        }
        catch (BusinessException ex) when (ex is not NotFoundException)
        {
            TempData[TempDataKeys.Error] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id = customerId });
    }

    private async Task FillAddressLookupsAsync(CustomerDetailDto customer)
    {
        ViewBag.CustomerName = $"{customer.FirstName} {customer.LastName}";
        ViewBag.Cities = new SelectList(await _lookupService.GetCitiesAsync(), "Id", "Text");
    }
}
