using CargoTrack.Business.Exceptions;
using CargoTrack.DTO.Cargos;
using CargoTrack.Entity.Entities;
using CargoTrack.Entity.Enums;
using Microsoft.EntityFrameworkCore;

namespace CargoTrack.Business.Services.Concrete;

// Faz 12.3: Şube Genel Bakış. CargoService'in PARÇASI (partial): ayrı servis yazsaydık şube filtresini
// (ScopedCargos, private) kopyalamak zorunda kalırdık → kural iki yerde olur, biri güncellenip öteki unutulur.
public partial class CargoService
{
    public async Task<BranchDashboardDto> GetBranchDashboardAsync()
    {
        // Admin'in şubesi yok → fail closed (Admin dashboard'u Faz 13'te, tüm sistem için ayrı)
        var branchId = RequireBranchId();
        var today = Now().Date;

        var branch = await _branchRepository.GetQueryable()
            .Where(b => b.Id == branchId)
            .Select(b => new { b.Code, b.Name })
            .FirstOrDefaultAsync()
            ?? throw new NotFoundException("Şube bulunamadı.");

        var scoped = ScopedCargos(branchId);   // ŞUBE FİLTRESİNİN TEK YERİ (Faz 8)

        // Yedi sayı TEK sorguda: SELECT COUNT(CASE WHEN ...) ... (müşteri panelindeki kalıp)
        var counts = await scoped
            .GroupBy(_ => 1)
            .Select(g => new
            {
                ToDispatch = g.Count(c => c.CurrentBranchId == branchId
                                          && (c.Status == CargoStatus.Created || c.Status == CargoStatus.AtOriginBranch)),
                ReadyForDistribution = g.Count(c => c.CurrentBranchId == branchId && c.Status == CargoStatus.AtDestinationBranch),
                OutForDelivery = g.Count(c => c.CurrentBranchId == branchId && c.Status == CargoStatus.OutForDelivery),
                Problem = g.Count(c => c.Status == CargoStatus.DeliveryFailed || c.Status == CargoStatus.ReturnInProcess),
                // Dikkat: CurrentBranchId TM'deyken NULL. SQL'de "NULL <> 5" doğru DEĞİL, bilinmez → satır sayılmazdı.
                // Null durumunu açıkça yazıyoruz (EF de telafi eder ama niyet kodda görünsün).
                Incoming = g.Count(c => c.DestinationBranchId == branchId
                                        && (c.CurrentBranchId == null || c.CurrentBranchId != branchId)
                                        && (c.Status == CargoStatus.Created
                                            || c.Status == CargoStatus.AtOriginBranch
                                            || c.Status == CargoStatus.AtTransferCenter)),
                Delayed = g.Count(c => c.EstimatedDeliveryDate < today
                                       && c.Status != CargoStatus.Delivered
                                       && c.Status != CargoStatus.ReturnedToSender),
                AcceptedToday = g.Count(c => c.OriginBranchId == branchId && c.CreatedDate >= today)
            })
            .FirstOrDefaultAsync();   // şubenin hiç kargosu yoksa null → hepsi 0

        var delayedCargos = await ToListItems(
                scoped.Where(c => c.EstimatedDeliveryDate < today
                                  && c.Status != CargoStatus.Delivered
                                  && c.Status != CargoStatus.ReturnedToSender)
                      .OrderBy(c => c.EstimatedDeliveryDate).ThenBy(c => c.Id),
                today)
            .Take(10)
            .ToListAsync();

        return new BranchDashboardDto
        {
            BranchCode = branch.Code,
            BranchName = branch.Name,
            ToDispatch = counts?.ToDispatch ?? 0,
            ReadyForDistribution = counts?.ReadyForDistribution ?? 0,
            OutForDelivery = counts?.OutForDelivery ?? 0,
            Problem = counts?.Problem ?? 0,
            Incoming = counts?.Incoming ?? 0,
            Delayed = counts?.Delayed ?? 0,
            AcceptedToday = counts?.AcceptedToday ?? 0,
            DelayedCargos = delayedCargos
        };
    }

    // Kargo listesi satırı (Şube Kargoları listesi + Genel Bakış ortak). Sıralama çağırandan gelir.
    // "Bugün" C#'ta hesaplanıp parametre olarak SQL'e gider (DB sunucusunun saatine değil TimeProvider'a güveniriz).
    private static IQueryable<CargoListDto> ToListItems(IQueryable<Cargo> query, DateTime today)
        => query.Select(c => new CargoListDto
        {
            Id = c.Id,
            TrackingNumber = c.TrackingNumber,
            Status = c.Status,
            OriginBranchCode = c.OriginBranch.Code,
            DestinationBranchCode = c.DestinationBranch.Code,
            CurrentLocation = c.CurrentBranch != null ? c.CurrentBranch.Code
                            : c.CurrentTransferCenter != null ? c.CurrentTransferCenter.Code
                            : null,
            IsAtTransferCenter = c.CurrentTransferCenterId != null,
            EstimatedDeliveryDate = c.EstimatedDeliveryDate,
            CreatedDate = c.CreatedDate,
            // Saklanmaz, her sorguda hesaplanır (SQL'de CASE WHEN). Kural: IsDelayed(...) ile aynı.
            IsDelayed = c.EstimatedDeliveryDate < today
                        && c.Status != CargoStatus.Delivered
                        && c.Status != CargoStatus.ReturnedToSender
        });
}
