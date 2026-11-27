using CargoTrack.Business.Exceptions;
using CargoTrack.Business.Services.Abstract;
using Microsoft.AspNetCore.Mvc;

namespace CargoTrack.WebUI.Areas.Manager.Controllers;

public class DashboardController : ManagerBaseController
{
    private readonly ICurrentUserService _currentUser;
    private readonly IBranchService _branchService;

    public DashboardController(ICurrentUserService currentUser, IBranchService branchService)
    {
        _currentUser = currentUser;
        _branchService = branchService;
    }

    public async Task<IActionResult> Index()
    {
        // Şube bilgisi cookie'deki claim'den gelir (login'de AppUserClaimsPrincipalFactory yazdı).
        // Yoksa FAIL CLOSED: "her şeyi göster" değil, açık bir hata.
        var branchId = _currentUser.BranchId
            ?? throw new BusinessException("Hesabınız bir şubeye bağlı değil. Lütfen yöneticinizle iletişime geçin.");

        var branch = await _branchService.GetForEditAsync(branchId);
        ViewBag.BranchCode = branch.Code;
        ViewBag.BranchName = branch.Name;
        return View();
    }
}
