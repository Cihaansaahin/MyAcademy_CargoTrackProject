using CargoTrack.DTO.Reports;

namespace CargoTrack.Business.Services.Abstract;

// Faz 13.2: Admin performans raporları. Hepsi sadece Admin (değilse BusinessException, fail closed).
// Tarih aralığı doğrulanır (ValidationFailedException), boşsa son 30 gün. Tanımlar DTO yorumlarında.
public interface IReportService
{
    // R1: en çok gönderen / en çok teslim eden şubeler (ilk 10)
    Task<BranchRankingReportDto> GetBranchRankingAsync(ReportFilterDto filter);

    // R2: aktif şubelerin işlem hacmi, günlük ortalaması ve deneme bazlı teslimat başarı oranı
    Task<BranchVolumeReportDto> GetBranchVolumeAsync(ReportFilterDto filter);

    // R3: geciken kargosu en çok olan şubeler (şu an geciken + aralıkta geç teslim)
    Task<DelayedBranchesReportDto> GetDelayedBranchesAsync(ReportFilterDto filter);

    // R4: personel bazında teslimat / başarısız deneme / işlem (sayfalı, isteğe bağlı şube filtresi)
    Task<EmployeePerformanceReportDto> GetEmployeePerformanceAsync(EmployeeReportFilterDto filter);

    // R5: genel performans kartları (ortalama teslim süresi, zamanında teslim, iade oranı)
    Task<PerformanceSummaryDto> GetSummaryAsync(ReportFilterDto filter);
}
