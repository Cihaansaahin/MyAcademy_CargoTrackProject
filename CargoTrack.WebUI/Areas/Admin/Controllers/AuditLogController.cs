using CargoTrack.Business.Exceptions;
using CargoTrack.Business.Services.Abstract;
using CargoTrack.DTO.AuditLogs;
using CargoTrack.DTO.Common;
using CargoTrack.WebUI.Extensions;
using Microsoft.AspNetCore.Mvc;

namespace CargoTrack.WebUI.Areas.Admin.Controllers;

// Faz 13.3: İşlem Kayıtları. SALT OKUNUR: bu controller'da POST action YOK, ekranda düzenle/sil YOK.
// Audit log append-only: kayıtlar sadece işin kendi transaction'ında (IAuditLogService) yazılır.
public class AuditLogController : AdminBaseController
{
    private readonly IAuditLogQueryService _auditLogQueryService;

    public AuditLogController(IAuditLogQueryService auditLogQueryService)
    {
        _auditLogQueryService = auditLogQueryService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(AuditLogFilterDto filter)
    {
        ViewBag.Filter = filter;
        ViewBag.EntityNames = await _auditLogQueryService.GetEntityNamesAsync();

        // Geçersiz filtre (bağlama ya da validator) → form + hata, liste yok
        if (!ModelState.IsValid)
            return View((PagedResult<AuditLogListItemDto>?)null);

        try
        {
            return View(await _auditLogQueryService.GetListAsync(filter));
        }
        catch (BusinessException ex) when (ex is not NotFoundException)
        {
            ModelState.AddBusinessError(ex);
            return View((PagedResult<AuditLogListItemDto>?)null);
        }
    }

    // Yoksa NotFoundException → middleware 404
    [HttpGet]
    public async Task<IActionResult> Detail(int id)
        => View(await _auditLogQueryService.GetDetailAsync(id));
}
