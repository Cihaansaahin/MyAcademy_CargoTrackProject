using CargoTrack.Business.Exceptions;
using CargoTrack.Business.Extensions;
using CargoTrack.Business.Services.Abstract;
using CargoTrack.DataAccess.Repositories.Abstract;
using CargoTrack.DTO.Common;
using CargoTrack.DTO.Employees;
using CargoTrack.Entity.Common;
using CargoTrack.Entity.Entities;
using FluentValidation;
using Mapster;
using MapsterMapper;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CargoTrack.Business.Services.Concrete;

// Faz 6'nın kalbi: Employee (iş kaydı) ile AppUser (giriş hesabı) iki AYRI şey.
// Her personelin hesabı olmak zorunda değil; hesabı olanın şubesi login'de cookie'ye yazılır (5.1d).
public class EmployeeService : IEmployeeService
{
    private readonly IRepository<Employee> _employeeRepository;
    private readonly IRepository<Branch> _branchRepository;
    private readonly IRepository<CargoMovement> _movementRepository;
    private readonly IRepository<Delivery> _deliveryRepository;
    private readonly IRepository<DeliveryException> _deliveryExceptionRepository;
    private readonly UserManager<AppUser> _userManager;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly IValidator<EmployeeFormDto> _formValidator;
    private readonly IValidator<EmployeeAccountDto> _accountValidator;

    public EmployeeService(
        IRepository<Employee> employeeRepository,
        IRepository<Branch> branchRepository,
        IRepository<CargoMovement> movementRepository,
        IRepository<Delivery> deliveryRepository,
        IRepository<DeliveryException> deliveryExceptionRepository,
        UserManager<AppUser> userManager,
        IUnitOfWork unitOfWork,
        IMapper mapper,
        IValidator<EmployeeFormDto> formValidator,
        IValidator<EmployeeAccountDto> accountValidator)
    {
        _employeeRepository = employeeRepository;
        _branchRepository = branchRepository;
        _movementRepository = movementRepository;
        _deliveryRepository = deliveryRepository;
        _deliveryExceptionRepository = deliveryExceptionRepository;
        _userManager = userManager;
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _formValidator = formValidator;
        _accountValidator = accountValidator;
    }

    public async Task<PagedResult<EmployeeListDto>> GetPagedAsync(string? search, int? branchId, int page)
    {
        var query = _employeeRepository.GetQueryable();

        if (branchId.HasValue)
            query = query.Where(e => e.BranchId == branchId.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(e => e.FirstName.Contains(term) || e.LastName.Contains(term)
                                  || e.Phone.Contains(term)
                                  || (e.AppUser != null && e.AppUser.Email!.Contains(term)));
        }

        return await query
            .OrderBy(e => e.Branch.Code).ThenBy(e => e.Position).ThenBy(e => e.FirstName)
            .ProjectToType<EmployeeListDto>()
            .ToPagedResultAsync(page);
    }

    public async Task<EmployeeFormDto> GetForEditAsync(int id)
        => await _employeeRepository.GetQueryable()
               .Where(e => e.Id == id)
               .ProjectToType<EmployeeFormDto>()
               .FirstOrDefaultAsync()
           ?? throw new NotFoundException("Personel bulunamadı.");

    public async Task<int> CreateAsync(EmployeeFormDto dto)
    {
        await _formValidator.ValidateOrThrowAsync(dto);
        Normalize(dto);
        await EnsureBranchAsync(dto.BranchId, currentBranchId: null);

        var employee = _mapper.Map<Employee>(dto);
        await _employeeRepository.AddAsync(employee);
        await _unitOfWork.SaveChangesAsync();
        return employee.Id;
    }

    public async Task UpdateAsync(EmployeeFormDto dto)
    {
        await _formValidator.ValidateOrThrowAsync(dto);
        Normalize(dto);

        var employee = await _employeeRepository.GetByIdAsync(dto.Id)
            ?? throw new NotFoundException("Personel bulunamadı.");

        await EnsureBranchAsync(dto.BranchId, currentBranchId: employee.BranchId);

        var branchChanged = employee.BranchId != dto.BranchId;
        _mapper.Map(dto, employee);

        // ŞUBE DEĞİŞTİYSE ESKİ COOKIE TEHLİKELİ: içinde hâlâ eski BranchId claim'i var (5.1 "eskiyen claim").
        // Security stamp'i değiştirince, cookie'deki eski damga tutmaz → kullanıcı çıkışa zorlanır,
        // tekrar girişte claim'ler yeni şubeyle üretilir.
        if (branchChanged && employee.AppUserId is not null)
        {
            var user = await _userManager.FindByIdAsync(employee.AppUserId.Value.ToString())
                ?? throw new InvalidOperationException("Personelin bağlı olduğu kullanıcı bulunamadı.");

            // İki ayrı SaveChanges (bizimki + Identity'nin) → tek paket
            await _unitOfWork.BeginTransactionAsync();
            try
            {
                await _unitOfWork.SaveChangesAsync();
                EnsureSucceeded(await _userManager.UpdateSecurityStampAsync(user));
                await _unitOfWork.CommitTransactionAsync();
            }
            catch
            {
                await _unitOfWork.RollbackTransactionAsync();
                throw;
            }
            return;
        }

        await _unitOfWork.SaveChangesAsync();
    }

    public async Task DeleteAsync(int id)
    {
        var employee = await _employeeRepository.GetByIdAsync(id)
            ?? throw new NotFoundException("Personel bulunamadı.");

        // Bu kişi bir kargoyu taşıdı, teslim etti veya teslim edemedi → o kayıtlarda "kim yaptı" bilgisi o.
        // Geçmişi olan personel silinmez; işten ayrıldıysa hesabı pasif yapılır.
        var hasHistory = await _movementRepository.AnyAsync(m => m.EmployeeId == id)
                      || await _deliveryRepository.AnyAsync(d => d.EmployeeId == id)
                      || await _deliveryExceptionRepository.AnyAsync(d => d.EmployeeId == id);

        if (hasHistory)
            throw new BusinessException(
                $"{employee.FirstName} {employee.LastName} adına kargo hareketi/teslimat kaydı var, silinemez. " +
                "İşten ayrıldıysa giriş hesabını pasif yapın.");

        await _unitOfWork.BeginTransactionAsync();
        try
        {
            // Hesabı varsa açık kalmasın: Manager rolüyle ama şubesiz bir hesap, sahipsiz bir anahtardır
            if (employee.AppUserId is not null)
                await DeactivateUserAsync(employee.AppUserId.Value);

            _employeeRepository.Delete(employee);
            await _unitOfWork.SaveChangesAsync();
            await _unitOfWork.CommitTransactionAsync();
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync();
            throw;
        }
    }

    public async Task CreateAccountAsync(EmployeeAccountDto dto)
    {
        await _accountValidator.ValidateOrThrowAsync(dto);

        var employee = await _employeeRepository.GetByIdAsync(dto.EmployeeId)
            ?? throw new NotFoundException("Personel bulunamadı.");

        if (employee.AppUserId is not null)
            throw new BusinessException("Bu personelin zaten bir giriş hesabı var.");

        var user = new AppUser
        {
            UserName = dto.Email.Trim(),
            Email = dto.Email.Trim(),
            FirstName = employee.FirstName,
            LastName = employee.LastName,
            PhoneNumber = employee.Phone,
            IsActive = true,
            CreatedDate = DateTime.Now
        };

        // Register (4.4) ile aynı kalıp: 3 adım (kullanıcı, rol, bağlantı), ya hep ya hiç.
        // Yarıda kalsaydı: rolü olmayan kullanıcı ya da hiçbir personele bağlı olmayan Manager hesabı kalırdı.
        await _unitOfWork.BeginTransactionAsync();
        try
        {
            var createResult = await _userManager.CreateAsync(user, dto.Password);
            if (!createResult.Succeeded)
            {
                await _unitOfWork.RollbackTransactionAsync();
                throw new ValidationFailedException(createResult.Errors.Select(e => e.Description).Distinct().ToList());
            }

            // Rolü formdan değil, sunucu veriyor: tüm personel hesapları şube panelini (Manager) kullanır
            var roleResult = await _userManager.AddToRoleAsync(user, RoleNames.Manager);
            if (!roleResult.Succeeded)
            {
                await _unitOfWork.RollbackTransactionAsync();
                throw new ValidationFailedException(roleResult.Errors.Select(e => e.Description).ToList());
            }

            employee.AppUserId = user.Id; // takipli nesne
            await _unitOfWork.SaveChangesAsync();
            await _unitOfWork.CommitTransactionAsync();
        }
        catch (BusinessException)
        {
            throw; // yukarıda zaten rollback yapıldı, mesaj forma gidecek
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync();
            throw;
        }
    }

    public async Task SetAccountActiveAsync(int employeeId, bool isActive)
    {
        var appUserId = await _employeeRepository.GetQueryable()
            .Where(e => e.Id == employeeId)
            .Select(e => new { e.AppUserId })
            .FirstOrDefaultAsync()
            ?? throw new NotFoundException("Personel bulunamadı.");

        if (appUserId.AppUserId is null)
            throw new BusinessException("Bu personelin giriş hesabı yok.");

        if (isActive)
        {
            var user = await FindUserAsync(appUserId.AppUserId.Value);
            user.IsActive = true;
            EnsureSucceeded(await _userManager.UpdateAsync(user));
        }
        else
        {
            await DeactivateUserAsync(appUserId.AppUserId.Value);
        }
    }

    // Pasif yapmak tek başına YETMEZ: login'deki IsActive kontrolü (4.4) sadece YENİ girişi engeller.
    // Zaten içerideki kişinin cookie'si 8 saat geçerli. Security stamp'i değiştirmek o cookie'yi de öldürür.
    private async Task DeactivateUserAsync(int appUserId)
    {
        var user = await FindUserAsync(appUserId);
        user.IsActive = false;
        EnsureSucceeded(await _userManager.UpdateAsync(user));
        EnsureSucceeded(await _userManager.UpdateSecurityStampAsync(user));
    }

    private async Task<AppUser> FindUserAsync(int appUserId)
        => await _userManager.FindByIdAsync(appUserId.ToString())
           ?? throw new InvalidOperationException("Personelin bağlı olduğu kullanıcı bulunamadı.");

    // Identity hata fırlatmaz, sonuç döner: kontrol edilmezse sessiz felaket (4.2)
    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join(" ", result.Errors.Select(e => e.Description)));
    }

    private async Task EnsureBranchAsync(int branchId, int? currentBranchId)
    {
        var branch = await _branchRepository.GetQueryable()
            .Where(b => b.Id == branchId)
            .Select(b => new { b.IsActive })
            .FirstOrDefaultAsync()
            ?? throw new BusinessException("Seçilen şube bulunamadı.");

        if (!branch.IsActive && branchId != currentBranchId)
            throw new BusinessException("Pasif bir şubeye personel atanamaz.");
    }

    private static void Normalize(EmployeeFormDto dto)
    {
        dto.FirstName = dto.FirstName.Trim();
        dto.LastName = dto.LastName.Trim();
        dto.Phone = dto.Phone.Trim();
    }
}
