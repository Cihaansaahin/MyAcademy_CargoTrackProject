using CargoTrack.Business.Exceptions;
using CargoTrack.Business.Services.Abstract;
using CargoTrack.DTO.Users;
using CargoTrack.WebUI.Extensions;
using CargoTrack.WebUI.Models;
using Microsoft.AspNetCore.Mvc;

namespace CargoTrack.WebUI.Areas.Admin.Controllers;

// FAZ 14.5b — Kullanıcılar (giriş hesapları). Her aksiyon POST + anti-forgery + PRG.
// Rol değiştirme aksiyonu YOK (bkz. IUserAdminService).
public class UserController : AdminBaseController
{
    private readonly IUserAdminService _userAdminService;

    public UserController(IUserAdminService userAdminService) => _userAdminService = userAdminService;

    [HttpGet]
    public async Task<IActionResult> Index(UserFilterDto filter)
    {
        ViewBag.Filter = filter;
        return View(await _userAdminService.GetPagedAsync(filter));
    }

    [HttpGet]
    public async Task<IActionResult> Detail(int id)
        => View(await _userAdminService.GetAsync(id));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetActive(int id, bool isActive)
    {
        try
        {
            var changed = await _userAdminService.SetActiveAsync(id, isActive);
            TempData[TempDataKeys.Success] = !changed
                ? "Hesap zaten bu durumda."
                : isActive ? "Hesap aktifleştirildi." : "Hesap pasifleştirildi; açık oturumları en geç 1 dakika içinde sonlanır.";
        }
        catch (BusinessException ex) when (ex is not NotFoundException)
        {
            TempData[TempDataKeys.Error] = ex.Message;   // "kendi hesabınız", "son yönetici"
        }

        return RedirectToAction(nameof(Detail), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Unlock(int id)
    {
        try
        {
            await _userAdminService.UnlockAsync(id);
            TempData[TempDataKeys.Success] = "Hesabın kilidi açıldı.";
        }
        catch (BusinessException ex) when (ex is not NotFoundException)
        {
            TempData[TempDataKeys.Error] = ex.Message;
        }

        return RedirectToAction(nameof(Detail), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> ResetPassword(int id)
    {
        ViewBag.User = await _userAdminService.GetAsync(id);
        return View(new UserPasswordResetDto { UserId = id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(int id, UserPasswordResetDto dto)
    {
        dto.UserId = id;

        if (ModelState.IsValid)
        {
            try
            {
                await _userAdminService.ResetPasswordAsync(dto);
                TempData[TempDataKeys.Success] = "Şifre sıfırlandı; kullanıcının açık oturumları en geç 1 dakika içinde sonlanır.";
                return RedirectToAction(nameof(Detail), new { id });
            }
            catch (BusinessException ex) when (ex is not NotFoundException)
            {
                ModelState.AddBusinessError(ex);
            }
        }

        // Girilen şifre forma GERİ BASILMAZ (password input value yazmaz; model de temizlenir)
        ViewBag.User = await _userAdminService.GetAsync(id);
        return View(new UserPasswordResetDto { UserId = id });
    }
}
