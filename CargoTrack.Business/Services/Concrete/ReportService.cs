using CargoTrack.Business.Exceptions;
using CargoTrack.Business.Extensions;
using CargoTrack.Business.Reports;
using CargoTrack.Business.Services.Abstract;
using CargoTrack.DataAccess.Repositories.Abstract;
using CargoTrack.DTO.Common;
using CargoTrack.DTO.Reports;
using CargoTrack.Entity.Common;
using CargoTrack.Entity.Entities;
using CargoTrack.Entity.Enums;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CargoTrack.Business.Services.Concrete;

// Faz 13.2: Admin performans raporları. Sadece OKUR (AsNoTracking), sayımlar SQL'de yapılır:
// tablo belleğe çekilmez, sadece sonuç satırları gelir. Oran/ortalama gibi küçük hesaplar C#'ta (ReportMath, testli).
// Her metodun ilk işi PrepareAsync: önce yetki, sonra doğrulama, sonra aralık.
public class ReportService : IReportService
{
    private const int TopCount = 10;

    private readonly IRepository<Cargo> _cargoRepository;
    private readonly IRepository<CargoMovement> _movementRepository;
    private readonly IRepository<Delivery> _deliveryRepository;
    private readonly IRepository<DeliveryException> _deliveryExceptionRepository;
    private readonly IRepository<Branch> _branchRepository;
    private readonly IRepository<Employee> _employeeRepository;
    private readonly ICurrentUserService _currentUser;
    private readonly TimeProvider _timeProvider;
    private readonly IValidator<ReportFilterDto> _validator;

    public ReportService(
        IRepository<Cargo> cargoRepository,
        IRepository<CargoMovement> movementRepository,
        IRepository<Delivery> deliveryRepository,
        IRepository<DeliveryException> deliveryExceptionRepository,
        IRepository<Branch> branchRepository,
        IRepository<Employee> employeeRepository,
        ICurrentUserService currentUser,
        TimeProvider timeProvider,
        IValidator<ReportFilterDto> validator)
    {
        _cargoRepository = cargoRepository;
        _movementRepository = movementRepository;
        _deliveryRepository = deliveryRepository;
        _deliveryExceptionRepository = deliveryExceptionRepository;
        _branchRepository = branchRepository;
        _employeeRepository = employeeRepository;
        _currentUser = currentUser;
        _timeProvider = timeProvider;
        _validator = validator;
    }

    // ---------------- R1 ----------------
    public async Task<BranchRankingReportDto> GetBranchRankingAsync(ReportFilterDto filter)
    {
        var period = await PrepareAsync(filter);
        var (from, toExclusive) = (period.From, period.ToExclusive);

        // GROUP BY şube Id + kod + ad: ad/kod JOIN ile aynı sorguda gelir, eşitlikte koda göre sıralanabilir
        var topSenders = await _cargoRepository.GetQueryable()
            .Where(c => c.CreatedDate >= from && c.CreatedDate < toExclusive)
            .GroupBy(c => new { c.OriginBranchId, c.OriginBranch.Code, c.OriginBranch.Name })
            .Select(g => new BranchCountDto
            {
                BranchId = g.Key.OriginBranchId,
                Code = g.Key.Code,
                Name = g.Key.Name,
                Count = g.Count()
            })
            .OrderByDescending(x => x.Count).ThenBy(x => x.Code)
            .Take(TopCount)
            .ToListAsync();

        var topDeliverers = await _deliveryRepository.GetQueryable()
            .Where(d => d.DeliveredDate >= from && d.DeliveredDate < toExclusive)
            .GroupBy(d => new { d.Cargo.DestinationBranchId, d.Cargo.DestinationBranch.Code, d.Cargo.DestinationBranch.Name })
            .Select(g => new BranchCountDto
            {
                BranchId = g.Key.DestinationBranchId,
                Code = g.Key.Code,
                Name = g.Key.Name,
                Count = g.Count()
            })
            .OrderByDescending(x => x.Count).ThenBy(x => x.Code)
            .Take(TopCount)
            .ToListAsync();

        return new BranchRankingReportDto { Period = period, TopSenders = topSenders, TopDeliverers = topDeliverers };
    }

    // ---------------- R2 ----------------
    public async Task<BranchVolumeReportDto> GetBranchVolumeAsync(ReportFilterDto filter)
    {
        var period = await PrepareAsync(filter);
        var (from, toExclusive) = (period.From, period.ToExclusive);

        var movements = _movementRepository.GetQueryable();
        var deliveries = _deliveryRepository.GetQueryable();
        var failures = _deliveryExceptionRepository.GetQueryable();

        // Şube tablosundan başlıyoruz: işlemi 0 olan aktif şube de listede kalır (GROUP BY onu kaybederdi).
        // Her sayı ilişkili bir COUNT alt sorgusu (WHERE ... = b.Id): tek SQL, şube başına üç index araması.
        var rows = await _branchRepository.GetQueryable()
            .Where(b => b.IsActive)
            .Select(b => new
            {
                b.Id,
                b.Code,
                b.Name,
                Movements = movements.Count(m => m.BranchId == b.Id
                                                 && m.MovementDate >= from && m.MovementDate < toExclusive),
                Delivered = deliveries.Count(d => d.Cargo.DestinationBranchId == b.Id
                                                  && d.DeliveredDate >= from && d.DeliveredDate < toExclusive),
                Failed = failures.Count(x => x.Cargo.DestinationBranchId == b.Id
                                             && x.AttemptDate >= from && x.AttemptDate < toExclusive)
            })
            .OrderByDescending(x => x.Movements).ThenBy(x => x.Code)
            .ToListAsync();

        return new BranchVolumeReportDto
        {
            Period = period,
            Rows = rows.Select(x => new BranchVolumeRowDto
            {
                BranchId = x.Id,
                Code = x.Code,
                Name = x.Name,
                MovementCount = x.Movements,
                DailyAverage = ReportMath.DailyAverage(x.Movements, period.DayCount),
                SuccessfulDeliveries = x.Delivered,
                FailedAttempts = x.Failed,
                SuccessRate = ReportMath.Ratio(x.Delivered, x.Delivered + x.Failed)
            }).ToList()
        };
    }

    // ---------------- R3 ----------------
    public async Task<DelayedBranchesReportDto> GetDelayedBranchesAsync(ReportFilterDto filter)
    {
        var period = await PrepareAsync(filter);
        var (from, toExclusive) = (period.From, period.ToExclusive);
        var today = Today();

        var cargos = _cargoRepository.GetQueryable();
        var deliveries = _deliveryRepository.GetQueryable();

        // Pasif şube de dahil: kapatılmış şubede bekleyen geciken kargo tam da görülmesi gereken şey.
        var rows = await _branchRepository.GetQueryable()
            .Select(b => new
            {
                b.Id,
                b.Code,
                b.Name,
                // Gecikme kuralı: CargoService.IsDelayed ile aynı (SQL'e çevrilebilsin diye satır içi)
                CurrentlyDelayed = cargos.Count(c => c.DestinationBranchId == b.Id
                                                     && c.EstimatedDeliveryDate < today
                                                     && c.Status != CargoStatus.Delivered
                                                     && c.Status != CargoStatus.ReturnedToSender),
                // Geç teslim: teslim GÜNÜ tahmini teslim gününden sonra (gün bazında, saat önemsiz)
                LateDelivered = deliveries.Count(d => d.Cargo.DestinationBranchId == b.Id
                                                      && d.DeliveredDate >= from && d.DeliveredDate < toExclusive
                                                      && d.DeliveredDate.Date > d.Cargo.EstimatedDeliveryDate.Date)
            })
            .Where(x => x.CurrentlyDelayed > 0 || x.LateDelivered > 0)
            .OrderByDescending(x => x.CurrentlyDelayed).ThenByDescending(x => x.LateDelivered).ThenBy(x => x.Code)
            .Take(TopCount)
            .Select(x => new DelayedBranchRowDto
            {
                BranchId = x.Id,
                Code = x.Code,
                Name = x.Name,
                CurrentlyDelayed = x.CurrentlyDelayed,
                LateDelivered = x.LateDelivered
            })
            .ToListAsync();

        return new DelayedBranchesReportDto { Period = period, Rows = rows };
    }

    // ---------------- R4 ----------------
    public async Task<EmployeePerformanceReportDto> GetEmployeePerformanceAsync(EmployeeReportFilterDto filter)
    {
        var period = await PrepareAsync(filter);
        var (from, toExclusive) = (period.From, period.ToExclusive);

        var movements = _movementRepository.GetQueryable();
        var deliveries = _deliveryRepository.GetQueryable();
        var failures = _deliveryExceptionRepository.GetQueryable();

        var query = _employeeRepository.GetQueryable();
        if (filter.BranchId is int branchId)
            query = query.Where(e => e.BranchId == branchId);

        // Sayfalama SQL'de (COUNT + OFFSET/FETCH); sıralama deterministik olsun diye en sonda Id.
        var page = await query
            .Select(e => new
            {
                e.Id,
                e.FirstName,
                e.LastName,
                e.Position,
                BranchCode = e.Branch.Code,
                BranchName = e.Branch.Name,
                Deliveries = deliveries.Count(d => d.EmployeeId == e.Id
                                                   && d.DeliveredDate >= from && d.DeliveredDate < toExclusive),
                Failures = failures.Count(x => x.EmployeeId == e.Id
                                               && x.AttemptDate >= from && x.AttemptDate < toExclusive),
                Movements = movements.Count(m => m.EmployeeId == e.Id
                                                 && m.MovementDate >= from && m.MovementDate < toExclusive)
            })
            .OrderByDescending(x => x.Movements).ThenBy(x => x.FirstName).ThenBy(x => x.LastName).ThenBy(x => x.Id)
            .ToPagedResultAsync(filter.Page);

        return new EmployeePerformanceReportDto
        {
            Period = period,
            Employees = new PagedResult<EmployeePerformanceRowDto>
            {
                Page = page.Page,
                PageSize = page.PageSize,
                TotalCount = page.TotalCount,
                Items = page.Items.Select(x => new EmployeePerformanceRowDto
                {
                    EmployeeId = x.Id,
                    FullName = x.FirstName + " " + x.LastName,
                    Position = x.Position,
                    BranchCode = x.BranchCode,
                    BranchName = x.BranchName,
                    DeliveryCount = x.Deliveries,
                    FailedDeliveryCount = x.Failures,
                    MovementCount = x.Movements,
                    DailyAverage = ReportMath.DailyAverage(x.Movements, period.DayCount)
                }).ToList()
            }
        };
    }

    // ---------------- R5 ----------------
    public async Task<PerformanceSummaryDto> GetSummaryAsync(ReportFilterDto filter)
    {
        var period = await PrepareAsync(filter);
        var (from, toExclusive) = (period.From, period.ToExclusive);

        // Teslimler TEK sorguda: adet + zamanında adet + ortalama süre (dakika; SQL Server DATEDIFF).
        var delivered = await _deliveryRepository.GetQueryable()
            .Where(d => d.DeliveredDate >= from && d.DeliveredDate < toExclusive)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Count = g.Count(),
                OnTime = g.Count(d => d.DeliveredDate.Date <= d.Cargo.EstimatedDeliveryDate.Date),
                AverageMinutes = g.Average(d => (double)EF.Functions.DateDiffMinute(d.Cargo.CreatedDate, d.DeliveredDate))
            })
            .FirstOrDefaultAsync();   // aralıkta teslim yoksa null

        // Tamamlanan iade = "göndericiye iade edildi" hareketi. Düzeltme hareketi (Önceki durum = yeni durum)
        // yeni bir iade değildir → sayılmaz (yoksa düzeltilen iade iki kez sayılırdı).
        var returned = await _movementRepository.GetQueryable()
            .CountAsync(m => m.ToStatus == CargoStatus.ReturnedToSender
                             && (m.FromStatus == null || m.FromStatus != CargoStatus.ReturnedToSender)
                             && m.MovementDate >= from && m.MovementDate < toExclusive);

        var deliveredCount = delivered?.Count ?? 0;
        var onTime = delivered?.OnTime ?? 0;

        return new PerformanceSummaryDto
        {
            Period = period,
            DeliveredCount = deliveredCount,
            AverageDeliveryHours = delivered is null ? null : delivered.AverageMinutes / 60d,
            OnTimeCount = onTime,
            OnTimeRate = ReportMath.Ratio(onTime, deliveredCount),
            ReturnedCount = returned,
            ReturnRate = ReportMath.Ratio(returned, deliveredCount + returned)
        };
    }

    // Sıra önemli: yetkisiz kullanıcı doğrulama mesajı bile görmesin → önce rol, sonra doğrulama.
    private async Task<ReportPeriodDto> PrepareAsync(ReportFilterDto filter)
    {
        if (!_currentUser.IsInRole(RoleNames.Admin))
            throw new BusinessException("Raporlar sadece yöneticiler içindir.");

        await _validator.ValidateOrThrowAsync(filter);
        return ReportMath.Normalize(filter.From, filter.To, Today());
    }

    private DateTime Today() => _timeProvider.GetLocalNow().DateTime.Date;
}
