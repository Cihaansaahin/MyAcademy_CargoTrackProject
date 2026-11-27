using CargoTrack.Business.Exceptions;
using CargoTrack.Business.Extensions;
using CargoTrack.Business.Services.Abstract;
using CargoTrack.DataAccess.Repositories.Abstract;
using CargoTrack.DTO.Branches;
using CargoTrack.DTO.Common;
using CargoTrack.Entity.Entities;
using FluentValidation;
using Mapster;
using MapsterMapper;
using Microsoft.EntityFrameworkCore;

namespace CargoTrack.Business.Services.Concrete;

public class BranchService : IBranchService
{
    private readonly IRepository<Branch> _branchRepository;
    private readonly IRepository<City> _cityRepository;
    private readonly IRepository<TransferCenter> _transferCenterRepository;
    private readonly IRepository<Employee> _employeeRepository;
    private readonly IRepository<Cargo> _cargoRepository;
    private readonly IRepository<CargoMovement> _movementRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly IValidator<BranchFormDto> _validator;

    public BranchService(
        IRepository<Branch> branchRepository,
        IRepository<City> cityRepository,
        IRepository<TransferCenter> transferCenterRepository,
        IRepository<Employee> employeeRepository,
        IRepository<Cargo> cargoRepository,
        IRepository<CargoMovement> movementRepository,
        IUnitOfWork unitOfWork,
        IMapper mapper,
        IValidator<BranchFormDto> validator)
    {
        _branchRepository = branchRepository;
        _cityRepository = cityRepository;
        _transferCenterRepository = transferCenterRepository;
        _employeeRepository = employeeRepository;
        _cargoRepository = cargoRepository;
        _movementRepository = movementRepository;
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _validator = validator;
    }

    public async Task<PagedResult<BranchListDto>> GetPagedAsync(string? search, int page)
    {
        var query = _branchRepository.GetQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(b => b.Name.Contains(term) || b.Code.Contains(term)
                                  || b.District.Contains(term) || b.City.Name.Contains(term));
        }

        // Filtre + sıralama + kolon seçimi + sayfalama: hepsi tek SQL sorgusunda
        return await query
            .OrderBy(b => b.City.Name).ThenBy(b => b.Name)
            .ProjectToType<BranchListDto>()
            .ToPagedResultAsync(page);
    }

    public async Task<BranchFormDto> GetForEditAsync(int id)
        => await _branchRepository.GetQueryable()
               .Where(b => b.Id == id)
               .ProjectToType<BranchFormDto>()
               .FirstOrDefaultAsync()
           ?? throw new NotFoundException("Şube bulunamadı.");

    public async Task<int> CreateAsync(BranchFormDto dto)
    {
        await _validator.ValidateOrThrowAsync(dto);
        Normalize(dto);

        await EnsureCodeIsUniqueAsync(dto.Code, excludeId: null);
        await EnsureReferencesAsync(dto, currentTransferCenterId: null);

        var branch = _mapper.Map<Branch>(dto);
        await _branchRepository.AddAsync(branch);
        await _unitOfWork.SaveChangesAsync();

        return branch.Id;
    }

    public async Task UpdateAsync(BranchFormDto dto)
    {
        await _validator.ValidateOrThrowAsync(dto);
        Normalize(dto);

        // Takipli oku → değiştir → SaveChanges (Update() çağırmaya gerek yok, Faz 3 kalıbı)
        var branch = await _branchRepository.GetByIdAsync(dto.Id)
            ?? throw new NotFoundException("Şube bulunamadı.");

        await EnsureCodeIsUniqueAsync(dto.Code, excludeId: dto.Id);
        await EnsureReferencesAsync(dto, currentTransferCenterId: branch.TransferCenterId);

        _mapper.Map(dto, branch); // DTO'daki alanları takipli nesnenin üstüne yaz
        await _unitOfWork.SaveChangesAsync();
    }

    public async Task SetActiveAsync(int id, bool isActive)
    {
        var branch = await _branchRepository.GetByIdAsync(id)
            ?? throw new NotFoundException("Şube bulunamadı.");

        branch.IsActive = isActive;
        await _unitOfWork.SaveChangesAsync();
    }

    public async Task DeleteAsync(int id)
    {
        var branch = await _branchRepository.GetByIdAsync(id)
            ?? throw new NotFoundException("Şube bulunamadı.");

        // KURAL: Geçmişi olan kayıt silinmez, pasif yapılır.
        // Silseydik (soft delete) global filtre şubeyi gizler; ama kargo/personel hâlâ ona bağlı →
        // Include(c => c.OriginBranch) null döner, zorunlu ilişki "yok" görünür, raporlar sessizce bozulur.
        var hasEmployees = await _employeeRepository.AnyAsync(e => e.BranchId == id);
        var hasCargos = await _cargoRepository.AnyAsync(c =>
            c.OriginBranchId == id || c.DestinationBranchId == id || c.CurrentBranchId == id);
        var hasMovements = await _movementRepository.AnyAsync(m => m.BranchId == id);

        if (hasEmployees || hasCargos || hasMovements)
            throw new BusinessException(
                $"{branch.Name} şubesine bağlı personel veya kargo kaydı var, silinemez. Bunun yerine pasif yapabilirsiniz.");

        _branchRepository.Delete(branch); // SaveChanges override'ı bunu IsDeleted = 1'e çevirir
        await _unitOfWork.SaveChangesAsync();
    }

    // "ist-kad " ile "IST-KAD" aynı kod sayılmalı
    private static void Normalize(BranchFormDto dto)
    {
        dto.Code = dto.Code.Trim().ToUpperInvariant();
        dto.Name = dto.Name.Trim();
        dto.District = dto.District.Trim();
        dto.AddressLine = dto.AddressLine.Trim();
        dto.Phone = dto.Phone.Trim();
    }

    // Kullanıcıya düzgün mesaj için önce biz bakarız. Son savunma hattı yine DB'deki unique index
    // (iki admin aynı anda aynı kodu kaydederse ikisi de bu kontrolü geçebilir → race condition).
    private async Task EnsureCodeIsUniqueAsync(string code, int? excludeId)
    {
        var exists = await _branchRepository.AnyAsync(b => b.Code == code && b.Id != excludeId);
        if (exists)
            throw new BusinessException($"'{code}' kodlu bir şube zaten var.");
    }

    // Formdan gelen Id'lere güvenme: dropdown elle değiştirilip olmayan/pasif bir Id gönderilebilir
    private async Task EnsureReferencesAsync(BranchFormDto dto, int? currentTransferCenterId)
    {
        if (!await _cityRepository.AnyAsync(c => c.Id == dto.CityId))
            throw new BusinessException("Seçilen il bulunamadı.");

        var transferCenter = await _transferCenterRepository.GetQueryable()
            .Where(t => t.Id == dto.TransferCenterId)
            .Select(t => new { t.IsActive })
            .FirstOrDefaultAsync()
            ?? throw new BusinessException("Seçilen transfer merkezi bulunamadı.");

        // Zaten bağlı olduğu TM sonradan pasif olduysa şubeyi düzenlemek engellenmez;
        // YENİ bağlantı pasif bir TM'ye yapılamaz
        if (!transferCenter.IsActive && dto.TransferCenterId != currentTransferCenterId)
            throw new BusinessException("Pasif bir transfer merkezine şube bağlanamaz.");
    }
}
