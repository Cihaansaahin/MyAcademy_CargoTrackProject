using CargoTrack.Business.Dashboards;
using CargoTrack.Business.Exceptions;
using CargoTrack.DTO.Cargos;
using CargoTrack.Entity.Common;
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

    // Faz 13.1: Admin Genel Bakış. Tüm sistem (şube filtresi yok). Admin değilse fail closed:
    // şube personeli bu metodu çağırırsa "kendi şubesine filtrelenmiş" bir şey değil, HATA alır
    // (yanlışlıkla sistem geneli sayıların şube paneline sızmasın).
    public async Task<AdminDashboardDto> GetAdminDashboardAsync()
    {
        if (!_currentUser.IsInRole(RoleNames.Admin))
            throw new BusinessException("Bu ekran sadece yöneticiler içindir.");

        var today = Now().Date;
        var firstDay = AdminDashboardMath.FirstDay(today);
        var tomorrow = today.AddDays(1);

        var cargos = ScopedCargos(null);   // Admin = filtresiz (AsNoTracking)

        // 1) Kartlar TEK sorguda: SELECT COUNT(*), COUNT(CASE WHEN ...) ... (şube panelindeki kalıp)
        var counts = await cargos
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = g.Count(),
                Active = g.Count(c => c.Status != CargoStatus.Delivered && c.Status != CargoStatus.ReturnedToSender),
                // Gecikme kuralı: IsDelayed(...) ile aynı (SQL'e çevrilebilsin diye satır içi)
                Delayed = g.Count(c => c.EstimatedDeliveryDate < today
                                       && c.Status != CargoStatus.Delivered
                                       && c.Status != CargoStatus.ReturnedToSender),
                Delivered = g.Count(c => c.Status == CargoStatus.Delivered),
                Returned = g.Count(c => c.Status == CargoStatus.ReturnedToSender)
            })
            .FirstOrDefaultAsync();   // hiç kargo yoksa null → hepsi 0

        // 2) Durum dağılımı: GROUP BY Status (sadece kargosu olan durumlar gelir)
        var statusDistribution = await cargos
            .GroupBy(c => c.Status)
            .Select(g => new StatusCountDto { Status = g.Key, Count = g.Count() })
            .OrderBy(x => x.Status)
            .ToListAsync();

        // 3) Son 7 gün: gün bazında GROUP BY (SQL: CONVERT(date, ...)). Aralık yarı açık [ilk gün, yarın):
        //    "<= bugün 23:59:59" gibi saat oyunlarına gerek kalmaz. Boş günleri C# dolduracak.
        var acceptedByDay = await cargos
            .Where(c => c.CreatedDate >= firstDay && c.CreatedDate < tomorrow)
            .GroupBy(c => c.CreatedDate.Date)
            .Select(g => new { Day = g.Key, Count = g.Count() })
            .ToListAsync();

        var deliveredByDay = await _deliveryRepository.GetQueryable()
            .Where(d => d.DeliveredDate >= firstDay && d.DeliveredDate < tomorrow)
            .GroupBy(d => d.DeliveredDate.Date)
            .Select(g => new { Day = g.Key, Count = g.Count() })
            .ToListAsync();

        // 4) En yoğun 5 şube: hacim = çıkış şubesi olduğu kargo + varış şubesi olduğu kargo (BusiestBranchDto.Volume).
        //    Şube tablosundan başlayıp iki ilişkili alt sorgu (COUNT) → ad/kod da aynı sorguda gelir.
        var topBranches = await _branchRepository.GetQueryable()
            .Select(b => new
            {
                b.Id,
                b.Name,
                b.Code,
                OriginCount = cargos.Count(c => c.OriginBranchId == b.Id),
                DestinationCount = cargos.Count(c => c.DestinationBranchId == b.Id)
            })
            .Where(x => x.OriginCount + x.DestinationCount > 0)   // hiç kargosu olmayan şube "en yoğun" listesine girmez
            .OrderByDescending(x => x.OriginCount + x.DestinationCount).ThenBy(x => x.Code)
            .Take(5)
            .Select(x => new BusiestBranchDto
            {
                BranchId = x.Id,
                Name = x.Name,
                Code = x.Code,
                OriginCount = x.OriginCount,
                DestinationCount = x.DestinationCount,
                Volume = x.OriginCount + x.DestinationCount
            })
            .ToListAsync();

        // 5) Aktif şube / aktif personel (tanım: AdminDashboardDto yorumları)
        var activeBranchCount = await _branchRepository.GetQueryable().CountAsync(b => b.IsActive);
        var activeEmployeeCount = await _employeeRepository.GetQueryable()
            .CountAsync(e => e.AppUserId == null || e.AppUser!.IsActive);

        var delivered = counts?.Delivered ?? 0;
        var returned = counts?.Returned ?? 0;

        return new AdminDashboardDto
        {
            TotalCargos = counts?.Total ?? 0,
            ActiveCargos = counts?.Active ?? 0,
            DelayedCargos = counts?.Delayed ?? 0,
            DeliveredCount = delivered,
            ReturnedCount = returned,
            DeliveryRate = AdminDashboardMath.DeliveryRate(delivered, returned),
            ActiveBranchCount = activeBranchCount,
            ActiveEmployeeCount = activeEmployeeCount,
            Last7Days = AdminDashboardMath.BuildDailyTraffic(
                today,
                acceptedByDay.Select(x => KeyValuePair.Create(x.Day, x.Count)),
                deliveredByDay.Select(x => KeyValuePair.Create(x.Day, x.Count))),
            StatusDistribution = statusDistribution,
            TopBranches = topBranches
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
