using CargoTrack.Business.Exceptions;
using CargoTrack.Business.Extensions;
using CargoTrack.Business.Services.Abstract;
using CargoTrack.DataAccess.Repositories.Abstract;
using CargoTrack.DTO.Common;
using CargoTrack.DTO.TransferCenters;
using CargoTrack.Entity.Entities;
using FluentValidation;
using Mapster;
using MapsterMapper;
using Microsoft.EntityFrameworkCore;

namespace CargoTrack.Business.Services.Concrete;

// BranchService ile aynı kalıp. Farkı: TM, şubelerin "üst"ü → pasif yapmanın da bir kuralı var.
public class TransferCenterService : ITransferCenterService
{
    private readonly IRepository<TransferCenter> _transferCenterRepository;
    private readonly IRepository<City> _cityRepository;
    private readonly IRepository<Branch> _branchRepository;
    private readonly IRepository<Cargo> _cargoRepository;
    private readonly IRepository<CargoMovement> _movementRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly IValidator<TransferCenterFormDto> _validator;

    public TransferCenterService(
        IRepository<TransferCenter> transferCenterRepository,
        IRepository<City> cityRepository,
        IRepository<Branch> branchRepository,
        IRepository<Cargo> cargoRepository,
        IRepository<CargoMovement> movementRepository,
        IUnitOfWork unitOfWork,
        IMapper mapper,
        IValidator<TransferCenterFormDto> validator)
    {
        _transferCenterRepository = transferCenterRepository;
        _cityRepository = cityRepository;
        _branchRepository = branchRepository;
        _cargoRepository = cargoRepository;
        _movementRepository = movementRepository;
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _validator = validator;
    }

    public async Task<PagedResult<TransferCenterListDto>> GetPagedAsync(string? search, int page)
    {
        var query = _transferCenterRepository.GetQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(t => t.Name.Contains(term) || t.Code.Contains(term) || t.City.Name.Contains(term));
        }

        return await query
            .OrderBy(t => t.Code)
            .ProjectToType<TransferCenterListDto>()
            .ToPagedResultAsync(page);
    }

    public async Task<TransferCenterFormDto> GetForEditAsync(int id)
        => await _transferCenterRepository.GetQueryable()
               .Where(t => t.Id == id)
               .ProjectToType<TransferCenterFormDto>()
               .FirstOrDefaultAsync()
           ?? throw new NotFoundException("Transfer merkezi bulunamadı.");

    public async Task<int> CreateAsync(TransferCenterFormDto dto)
    {
        await _validator.ValidateOrThrowAsync(dto);
        Normalize(dto);
        await EnsureCodeIsUniqueAsync(dto.Code, excludeId: null);
        await EnsureCityExistsAsync(dto.CityId);

        var transferCenter = _mapper.Map<TransferCenter>(dto);
        await _transferCenterRepository.AddAsync(transferCenter);
        await _unitOfWork.SaveChangesAsync();
        return transferCenter.Id;
    }

    public async Task UpdateAsync(TransferCenterFormDto dto)
    {
        await _validator.ValidateOrThrowAsync(dto);
        Normalize(dto);

        var transferCenter = await _transferCenterRepository.GetByIdAsync(dto.Id)
            ?? throw new NotFoundException("Transfer merkezi bulunamadı.");

        await EnsureCodeIsUniqueAsync(dto.Code, excludeId: dto.Id);
        await EnsureCityExistsAsync(dto.CityId);

        // Formdaki "Aktif" kutusu da pasif yapmanın bir yolu: kural iki kapıda da aynı metotla korunur
        if (transferCenter.IsActive && !dto.IsActive)
            await EnsureCanDeactivateAsync(transferCenter);

        _mapper.Map(dto, transferCenter);
        await _unitOfWork.SaveChangesAsync();
    }

    public async Task SetActiveAsync(int id, bool isActive)
    {
        var transferCenter = await _transferCenterRepository.GetByIdAsync(id)
            ?? throw new NotFoundException("Transfer merkezi bulunamadı.");

        if (!isActive)
            await EnsureCanDeactivateAsync(transferCenter);

        transferCenter.IsActive = isActive;
        await _unitOfWork.SaveChangesAsync();
    }

    public async Task DeleteAsync(int id)
    {
        var transferCenter = await _transferCenterRepository.GetByIdAsync(id)
            ?? throw new NotFoundException("Transfer merkezi bulunamadı.");

        // Pasif şube de sayılır: o şube hâlâ bu TM'ye bağlı, TM silinirse şubenin zorunlu ilişkisi boşa düşer
        var hasBranches = await _branchRepository.AnyAsync(b => b.TransferCenterId == id);
        var hasCargos = await _cargoRepository.AnyAsync(c => c.CurrentTransferCenterId == id);
        var hasMovements = await _movementRepository.AnyAsync(m => m.TransferCenterId == id);

        if (hasBranches || hasCargos || hasMovements)
            throw new BusinessException(
                $"{transferCenter.Name} merkezine bağlı şube veya kargo kaydı var, silinemez. Bunun yerine pasif yapabilirsiniz.");

        _transferCenterRepository.Delete(transferCenter);
        await _unitOfWork.SaveChangesAsync();
    }

    // Aktif şubesi olan TM pasif olursa o şubelerin kargoları hangi merkeze gidecek? → önce şubeler taşınmalı/pasif olmalı
    private async Task EnsureCanDeactivateAsync(TransferCenter transferCenter)
    {
        var activeBranchCount = await _branchRepository.GetQueryable()
            .CountAsync(b => b.TransferCenterId == transferCenter.Id && b.IsActive);

        if (activeBranchCount > 0)
            throw new BusinessException(
                $"{transferCenter.Name} merkezine bağlı {activeBranchCount} aktif şube var. " +
                "Önce şubeleri başka merkeze bağlayın veya pasif yapın.");
    }

    private static void Normalize(TransferCenterFormDto dto)
    {
        dto.Code = dto.Code.Trim().ToUpperInvariant();
        dto.Name = dto.Name.Trim();
        dto.AddressLine = dto.AddressLine.Trim();
    }

    private async Task EnsureCodeIsUniqueAsync(string code, int? excludeId)
    {
        if (await _transferCenterRepository.AnyAsync(t => t.Code == code && t.Id != excludeId))
            throw new BusinessException($"'{code}' kodlu bir transfer merkezi zaten var.");
    }

    private async Task EnsureCityExistsAsync(int cityId)
    {
        if (!await _cityRepository.AnyAsync(c => c.Id == cityId))
            throw new BusinessException("Seçilen il bulunamadı.");
    }
}
