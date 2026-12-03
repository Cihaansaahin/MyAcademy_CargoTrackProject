using CargoTrack.Business.Exceptions;
using CargoTrack.Business.Services.Abstract;
using CargoTrack.DTO.Reports;
using CargoTrack.WebUI.Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CargoTrack.WebUI.Areas.Admin.Controllers;

// Faz 13.2: Admin performans raporları. Hepsi GET (sadece okuma): filtre adres çubuğunda durur,
// rapor linki kopyalanıp paylaşılabilir. Tarih hatası → formun üstünde mesaj, rapor gösterilmez.
public class ReportController : AdminBaseController
{
    private readonly IReportService _reportService;
    private readonly ILookupService _lookupService;

    public ReportController(IReportService reportService, ILookupService lookupService)
    {
        _reportService = reportService;
        _lookupService = lookupService;
    }

    // Rapor listesi (veri yok, sadece linkler)
    public IActionResult Index() => View();

    public Task<IActionResult> BranchRanking(ReportFilterDto filter)
        => RunAsync(filter, () => _reportService.GetBranchRankingAsync(filter));

    public Task<IActionResult> BranchVolume(ReportFilterDto filter)
        => RunAsync(filter, () => _reportService.GetBranchVolumeAsync(filter));

    public Task<IActionResult> DelayedBranches(ReportFilterDto filter)
        => RunAsync(filter, () => _reportService.GetDelayedBranchesAsync(filter));

    public async Task<IActionResult> EmployeePerformance(EmployeeReportFilterDto filter)
    {
        // Pasif şube de seçilebilsin diye includeId: şu an seçili şube listede kalır
        ViewBag.Branches = new SelectList(await _lookupService.GetBranchesAsync(filter.BranchId), "Id", "Text", filter.BranchId);
        return await RunAsync(filter, () => _reportService.GetEmployeePerformanceAsync(filter));
    }

    public Task<IActionResult> Summary(ReportFilterDto filter)
        => RunAsync(filter, () => _reportService.GetSummaryAsync(filter));

    // Beş raporun ortak akışı: model bağlama hatası (ör. geçersiz tarih metni) ya da servis hatası
    // → ModelState'e yaz, rapor yerine null model (view sadece formu ve hatayı gösterir).
    private async Task<IActionResult> RunAsync<T>(ReportFilterDto filter, Func<Task<T>> load) where T : class
    {
        ViewBag.Filter = filter;

        if (!ModelState.IsValid)
            return View((T?)null);

        try
        {
            return View(await load());
        }
        catch (BusinessException ex) when (ex is not NotFoundException)
        {
            ModelState.AddBusinessError(ex);
            return View((T?)null);
        }
    }
}
