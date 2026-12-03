using CargoTrack.Business.Audit;
using CargoTrack.Business.Exceptions;
using CargoTrack.Business.Extensions;
using CargoTrack.Business.Reports;
using CargoTrack.Business.Services.Abstract;
using CargoTrack.DataAccess.Repositories.Abstract;
using CargoTrack.DTO.AuditLogs;
using CargoTrack.DTO.Common;
using CargoTrack.Entity.Common;
using CargoTrack.Entity.Entities;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CargoTrack.Business.Services.Concrete;

// Faz 13.3: İşlem Kayıtları okuma servisi. Neden ayrı servis: IAuditLogQueryService yorumu.
// Ekranı okumak audit'e YAZILMAZ (okuma bir değişiklik değil; yazsaydık her sayfa açılışı log şişirirdi).
public class AuditLogQueryService : IAuditLogQueryService
{
    private readonly IRepository<AuditLog> _auditLogRepository;
    private readonly ICurrentUserService _currentUser;
    private readonly TimeProvider _timeProvider;
    private readonly IValidator<AuditLogFilterDto> _validator;

    public AuditLogQueryService(
        IRepository<AuditLog> auditLogRepository,
        ICurrentUserService currentUser,
        TimeProvider timeProvider,
        IValidator<AuditLogFilterDto> validator)
    {
        _auditLogRepository = auditLogRepository;
        _currentUser = currentUser;
        _timeProvider = timeProvider;
        _validator = validator;
    }

    public async Task<PagedResult<AuditLogListItemDto>> GetListAsync(AuditLogFilterDto filter)
    {
        EnsureAdmin();
        await _validator.ValidateOrThrowAsync(filter);

        var query = _auditLogRepository.GetQueryable();

        // Tarih kuralı rapor ekranlarıyla aynı: boşsa son 30 gün, gelecek bitiş bugüne kırpılır, [From, To+1).
        // İSTİSNA: tek bir kaydın geçmişi soruluyorsa (tür + no) ve tarih verilmediyse sınır YOK: "Kargo #5'in
        // işlemleri" 40 gün önce kabul edilmiş kargonun ilk kayıtlarını saklamamalı. (EntityName, EntityId) index'i
        // sayesinde bu sorgu tarih sınırı olmadan da ucuz.
        var wholeHistoryOfOneRecord = filter.EntityId.HasValue && !filter.From.HasValue && !filter.To.HasValue;
        if (!wholeHistoryOfOneRecord)
        {
            var period = ReportMath.Normalize(filter.From, filter.To, _timeProvider.GetLocalNow().DateTime.Date);
            var (from, toExclusive) = (period.From, period.ToExclusive);
            query = query.Where(a => a.CreatedDate >= from && a.CreatedDate < toExclusive);
        }

        if (!string.IsNullOrWhiteSpace(filter.UserName))
        {
            var term = filter.UserName.Trim();
            query = query.Where(a => a.UserName != null && a.UserName.Contains(term));   // LIKE '%...%'
        }

        if (filter.ActionType is { } action)
            query = query.Where(a => a.ActionType == action);

        if (!string.IsNullOrWhiteSpace(filter.EntityName))
        {
            var entityName = filter.EntityName.Trim();
            query = query.Where(a => a.EntityName == entityName);

            // Validator EntityId'yi EntityName'siz kabul etmez → burada ikisi birlikte: (EntityName, EntityId) index'i
            if (filter.EntityId is int entityId)
                query = query.Where(a => a.EntityId == entityId);
        }

        return await query
            .OrderByDescending(a => a.CreatedDate).ThenByDescending(a => a.Id)
            .Select(a => new AuditLogListItemDto
            {
                Id = a.Id,
                CreatedDate = a.CreatedDate,
                UserName = a.UserName,
                ActionType = a.ActionType,
                EntityName = a.EntityName,
                EntityId = a.EntityId,
                Description = a.Description
            })
            .ToPagedResultAsync(filter.Page);
    }

    public async Task<AuditLogDetailDto> GetDetailAsync(int id)
    {
        EnsureAdmin();

        var log = await _auditLogRepository.GetQueryable()
            .Where(a => a.Id == id)
            .Select(a => new
            {
                a.Id,
                a.CreatedDate,
                a.UserId,
                a.UserName,
                a.ActionType,
                a.EntityName,
                a.EntityId,
                a.Description,
                a.OldValues,
                a.NewValues
            })
            .FirstOrDefaultAsync()
            ?? throw new NotFoundException("İşlem kaydı bulunamadı.");

        return new AuditLogDetailDto
        {
            Id = log.Id,
            CreatedDate = log.CreatedDate,
            UserId = log.UserId,
            UserName = log.UserName,
            ActionType = log.ActionType,
            EntityName = log.EntityName,
            EntityId = log.EntityId,
            Description = log.Description,
            OldValues = log.OldValues,
            NewValues = log.NewValues,
            Changes = AuditDiff.Compare(log.OldValues, log.NewValues)
        };
    }

    public async Task<IReadOnlyList<string>> GetEntityNamesAsync()
    {
        EnsureAdmin();

        return await _auditLogRepository.GetQueryable()
            .Select(a => a.EntityName)
            .Distinct()
            .OrderBy(n => n)
            .ToListAsync();
    }

    // SQL çalışmadan önce: Admin değilse hiçbir sorgu gitmez (fail closed)
    private void EnsureAdmin()
    {
        if (!_currentUser.IsInRole(RoleNames.Admin))
            throw new BusinessException("İşlem kayıtları sadece yöneticiler içindir.");
    }
}
