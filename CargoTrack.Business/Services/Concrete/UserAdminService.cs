using CargoTrack.Business.Exceptions;
using CargoTrack.Business.Extensions;
using CargoTrack.Business.Services.Abstract;
using CargoTrack.Business.Users;
using CargoTrack.DataAccess.Repositories.Abstract;
using CargoTrack.DTO.Common;
using CargoTrack.DTO.Users;
using CargoTrack.Entity.Common;
using CargoTrack.Entity.Entities;
using CargoTrack.Entity.Enums;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CargoTrack.Business.Services.Concrete;

// FAZ 14.5b — Kullanıcılar ekranı. Hesapları Identity'nin UserManager'ı ile yönetir (şifre, kilit, damga).
//
// İşlem kaydı + değişiklik TEK SaveChanges: UserManager ile bizim repository'ler AYNI DbContext'i (scoped) kullanır.
// İşlem kaydı önce "sepete" eklenir, sonra UserManager.UpdateAsync / UpdateSecurityStampAsync kaydeder → ikisi birlikte yazılır.
// Birden fazla kayıt adımı olan işlemlerde (kilit açma, şifre sıfırlama) transaction kullanılır.
//
// Oturum düşürme: security stamp değişince eski cookie, bir sonraki damga kontrolünde (Program.cs: 1 dakikada bir)
// geçersiz olur ve kullanıcı çıkışa zorlanır.
// Eşzamanlılık: AppUser.ConcurrencyStamp'i Identity kontrol eder; iki Admin aynı hesabı aynı anda değiştirirse ikincisi hata alır.
public class UserAdminService : IUserAdminService
{
    private const string EntityName = nameof(AppUser);

    private readonly UserManager<AppUser> _userManager;
    private readonly IRepository<AuditLog> _auditLogRepository;
    private readonly IAuditLogService _auditLog;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;
    private readonly TimeProvider _timeProvider;
    private readonly IValidator<UserPasswordResetDto> _passwordValidator;

    public UserAdminService(
        UserManager<AppUser> userManager,
        IRepository<AuditLog> auditLogRepository,
        IAuditLogService auditLog,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser,
        TimeProvider timeProvider,
        IValidator<UserPasswordResetDto> passwordValidator)
    {
        _userManager = userManager;
        _auditLogRepository = auditLogRepository;
        _auditLog = auditLog;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _timeProvider = timeProvider;
        _passwordValidator = passwordValidator;
    }

    public async Task<PagedResult<UserSummaryDto>> GetPagedAsync(UserFilterDto filter)
    {
        EnsureAdmin();
        var now = _timeProvider.GetUtcNow();
        var query = _userManager.Users.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            query = query.Where(u => u.FirstName.Contains(term) || u.LastName.Contains(term)
                                     || (u.FirstName + " " + u.LastName).Contains(term) || u.Email!.Contains(term));
        }

        // Rol filtresi: rolü bilinen listeden; bilinmeyen rol adı → boş sonuç (sessizce "hepsi" değil)
        if (!string.IsNullOrWhiteSpace(filter.Role))
        {
            var ids = RoleNames.All.Contains(filter.Role)
                ? (await _userManager.GetUsersInRoleAsync(filter.Role)).Select(u => u.Id).ToList()
                : [];
            query = query.Where(u => ids.Contains(u.Id));
        }

        query = filter.Status switch
        {
            UserStatusFilter.Active => query.Where(u => u.IsActive && !(u.LockoutEnd != null && u.LockoutEnd > now)),
            UserStatusFilter.Passive => query.Where(u => !u.IsActive),
            UserStatusFilter.Locked => query.Where(u => u.LockoutEnd != null && u.LockoutEnd > now),
            _ => query
        };

        var result = await Project(query.OrderBy(u => u.FirstName).ThenBy(u => u.LastName).ThenBy(u => u.Id), now)
            .ToPagedResultAsync(filter.Page);

        await FillRolesAsync(result.Items);
        return result;
    }

    public async Task<UserSummaryDto> GetAsync(int userId)
    {
        EnsureAdmin();
        var user = await Project(_userManager.Users.AsNoTracking().Where(u => u.Id == userId), _timeProvider.GetUtcNow())
            .FirstOrDefaultAsync()
            ?? throw new NotFoundException("Kullanıcı bulunamadı.");

        await FillRolesAsync([user]);
        return user;
    }

    public async Task<bool> SetActiveAsync(int userId, bool isActive)
    {
        EnsureAdmin();
        var user = await FindUserAsync(userId);

        if (user.IsActive == isActive)
            return false;

        if (!isActive)
        {
            var targetIsAdmin = await _userManager.IsInRoleAsync(user, RoleNames.Admin);
            var otherActiveAdmins = targetIsAdmin
                ? (await _userManager.GetUsersInRoleAsync(RoleNames.Admin)).Count(a => a.IsActive && a.Id != user.Id)
                : 0;

            var error = UserAdminRules.CheckDeactivate(_currentUser.UserId ?? 0, user.Id, targetIsAdmin, otherActiveAdmins);
            if (error is not null)
                throw new BusinessException(error);
        }

        user.IsActive = isActive;
        await _auditLog.AddAsync(AuditActionType.Update, EntityName, user.Id,
            new { IsActive = !isActive }, new { IsActive = isActive },
            isActive ? $"Hesap aktifleştirildi: {user.Email}" : $"Hesap pasifleştirildi (açık oturumlar sonlandırıldı): {user.Email}");

        // Pasifleştirme: login'deki IsActive kontrolü sadece YENİ girişi engeller. Açık cookie'yi düşürmek için
        // security stamp değişir. UpdateSecurityStampAsync kullanıcıyı (IsActive dahil) ve işlem kaydını birlikte kaydeder.
        EnsureSucceeded(isActive
            ? await _userManager.UpdateAsync(user)
            : await _userManager.UpdateSecurityStampAsync(user));
        return true;
    }

    public async Task UnlockAsync(int userId)
    {
        EnsureAdmin();
        var user = await FindUserAsync(userId);

        var oldValues = new { user.LockoutEnd, user.AccessFailedCount };
        if (user.LockoutEnd is null && user.AccessFailedCount == 0)
            throw new BusinessException("Bu hesap kilitli değil.");

        await _unitOfWork.BeginTransactionAsync();
        try
        {
            await _auditLog.AddAsync(AuditActionType.Update, EntityName, user.Id,
                oldValues, new { LockoutEnd = (DateTimeOffset?)null, AccessFailedCount = 0 },
                $"Hesap kilidi açıldı: {user.Email}");

            EnsureSucceeded(await _userManager.SetLockoutEndDateAsync(user, null));
            EnsureSucceeded(await _userManager.ResetAccessFailedCountAsync(user));
            await _unitOfWork.CommitTransactionAsync();
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync();
            throw;
        }
    }

    public async Task ResetPasswordAsync(UserPasswordResetDto dto)
    {
        EnsureAdmin();
        await _passwordValidator.ValidateOrThrowAsync(dto);
        var user = await FindUserAsync(dto.UserId);

        await _unitOfWork.BeginTransactionAsync();
        try
        {
            // Identity'nin kendi yolu: token + reset → şifre kuralları (uzunluk, harf, rakam) Identity'de uygulanır
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var result = await _userManager.ResetPasswordAsync(user, token, dto.NewPassword);
            if (!result.Succeeded)
            {
                await _unitOfWork.RollbackTransactionAsync();
                // Türkçe mesajlar TurkishIdentityErrorDescriber'dan; şifrenin kendisi mesaja girmez
                throw new ValidationFailedException(result.Errors.Select(e => e.Description).Distinct().ToList());
            }

            // İşlem kaydına şifre ya da hash YAZILMAZ: sadece "sıfırlandı" bilgisi
            await _auditLog.AddAsync(AuditActionType.Update, EntityName, user.Id, null, null,
                $"Şifre yönetici tarafından sıfırlandı (açık oturumlar sonlandırıldı): {user.Email}");

            // ResetPasswordAsync damgayı zaten yeniler; açıkça bir kez daha yenilemek niyeti belgeler ve işlem kaydını kaydeder
            EnsureSucceeded(await _userManager.UpdateSecurityStampAsync(user));
            await _unitOfWork.CommitTransactionAsync();
        }
        catch (ValidationFailedException)
        {
            throw;
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync();
            throw;
        }
    }

    // Beyaz liste projeksiyon: sadece ekranda gösterilen alanlar (hash/damga hiçbir zaman seçilmez)
    private IQueryable<UserSummaryDto> Project(IQueryable<AppUser> query, DateTimeOffset now)
        => query.Select(u => new UserSummaryDto
        {
            Id = u.Id,
            FullName = u.FirstName + " " + u.LastName,
            Email = u.Email ?? string.Empty,
            LinkKind = u.Employee != null ? UserLinkKind.Employee : u.Customer != null ? UserLinkKind.Customer : UserLinkKind.None,
            EmployeeId = u.Employee != null ? u.Employee.Id : null,
            BranchName = u.Employee != null ? u.Employee.Branch.Name : null,
            Position = u.Employee != null ? u.Employee.Position : null,
            CustomerId = u.Customer != null ? u.Customer.Id : null,
            IsActive = u.IsActive,
            IsLocked = u.LockoutEnd != null && u.LockoutEnd > now,
            LockoutEnd = u.LockoutEnd,
            AccessFailedCount = u.AccessFailedCount,
            CreatedDate = u.CreatedDate,
            LastChangeDate = _auditLogRepository.GetQueryable()
                .Where(a => a.EntityName == EntityName && a.EntityId == u.Id)
                .Max(a => (DateTime?)a.CreatedDate)
        });

    // Roller: sayfadaki en fazla 20 kullanıcı için (Identity rol tablosunu sorgulanabilir açmaz)
    private async Task FillRolesAsync(IEnumerable<UserSummaryDto> users)
    {
        var selfId = _currentUser.UserId;
        foreach (var dto in users)
        {
            var user = new AppUser { Id = dto.Id };
            dto.Roles = (await _userManager.GetRolesAsync(user)).OrderBy(r => r).ToList();
            dto.IsSelf = dto.Id == selfId;
        }
    }

    private async Task<AppUser> FindUserAsync(int userId)
        => await _userManager.FindByIdAsync(userId.ToString())
           ?? throw new NotFoundException("Kullanıcı bulunamadı.");

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new BusinessException(string.Join(" ", result.Errors.Select(e => e.Description)));
    }

    // Controller kilidi unutulsa bile servis kapıyı kapalı tutar (fail closed)
    private void EnsureAdmin()
    {
        if (!_currentUser.IsInRole(RoleNames.Admin))
            throw new BusinessException("Kullanıcı yönetimi sadece yöneticiler içindir.");
    }
}
