using CargoTrack.Business.Exceptions;
using CargoTrack.Business.Extensions;
using CargoTrack.Business.Pricing;
using CargoTrack.Business.Services.Abstract;
using CargoTrack.DataAccess.Repositories.Abstract;
using CargoTrack.DTO.Pricing;
using CargoTrack.Entity.Common;
using CargoTrack.Entity.Entities;
using CargoTrack.Entity.Enums;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CargoTrack.Business.Services.Concrete;

// FAZ 14.5a — Fiyat kuralları. Yeni fiyat SADECE bundan sonraki teklif/kabulleri etkiler:
// kabul edilmiş kargonun ücreti kabul anında Cargo.Price'a yazılmıştır (CargoService.CreateAsync), tarifeden yeniden hesaplanmaz.
//
// Eşzamanlılık: CargoPrice / ExtraServiceFee'de concurrency token yok. İki Admin aynı satırı aynı anda
// değiştirirse son kaydeden kazanır; ikisi de işlem kayıtlarında eski/yeni değerle görünür.
public class PriceRuleService : IPriceRuleService
{
    private readonly IRepository<CargoPrice> _priceRepository;
    private readonly IRepository<ExtraServiceFee> _feeRepository;
    private readonly IAuditLogService _auditLog;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;
    private readonly IValidator<CargoPriceEditDto> _priceValidator;
    private readonly IValidator<ExtraServiceFeeEditDto> _feeValidator;

    public PriceRuleService(
        IRepository<CargoPrice> priceRepository,
        IRepository<ExtraServiceFee> feeRepository,
        IAuditLogService auditLog,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser,
        IValidator<CargoPriceEditDto> priceValidator,
        IValidator<ExtraServiceFeeEditDto> feeValidator)
    {
        _priceRepository = priceRepository;
        _feeRepository = feeRepository;
        _auditLog = auditLog;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _priceValidator = priceValidator;
        _feeValidator = feeValidator;
    }

    public async Task<PriceRuleOverviewDto> GetOverviewAsync()
    {
        EnsureAdmin();

        var prices = await _priceRepository.GetQueryable()
            .OrderBy(p => p.DeliveryType).ThenBy(p => p.MinWeight).ThenBy(p => p.Zone)
            .Select(p => new CargoPriceRowDto
            {
                Id = p.Id,
                Zone = p.Zone,
                DeliveryType = p.DeliveryType,
                MinWeight = p.MinWeight,
                MaxWeight = p.MaxWeight,
                Price = p.Price,
                IsActive = p.IsActive
            })
            .ToListAsync();

        var fees = await _feeRepository.GetQueryable()
            .OrderBy(f => f.Service)
            .Select(f => new ExtraServiceFeeRowDto { Id = f.Id, Service = f.Service, Fee = f.Fee, IsActive = f.IsActive })
            .ToListAsync();

        return new PriceRuleOverviewDto { Prices = prices, Fees = fees };
    }

    public async Task<CargoPriceEditDto> GetPriceForEditAsync(int id)
    {
        EnsureAdmin();

        var price = await _priceRepository.GetByIdAsync(id)
            ?? throw new NotFoundException("Tarife satırı bulunamadı.");

        return new CargoPriceEditDto
        {
            Id = price.Id,
            Price = price.Price,
            Zone = price.Zone,
            DeliveryType = price.DeliveryType,
            MinWeight = price.MinWeight,
            MaxWeight = price.MaxWeight,
            CurrentPrice = price.Price,
            CounterpartPrice = await FindCounterpartPriceAsync(price)
        };
    }

    public async Task<bool> UpdatePriceAsync(CargoPriceEditDto dto)
    {
        EnsureAdmin();
        await _priceValidator.ValidateOrThrowAsync(dto);

        // Takip edilen (tracking) kayıt: değişiklik SaveChanges'ta UPDATE olur
        var price = await _priceRepository.GetQueryable(asNoTracking: false).FirstOrDefaultAsync(p => p.Id == dto.Id)
            ?? throw new NotFoundException("Tarife satırı bulunamadı.");

        if (price.Price == dto.Price)
            return false;

        // Bölge/tip/bant formdan DEĞİL, veritabanındaki satırdan: kural doğru satırla karşılaştırılır
        var error = PriceRules.CheckExpressNotCheaper(price.DeliveryType, dto.Price, await FindCounterpartPriceAsync(price));
        if (error is not null)
            throw new BusinessException(error);

        var oldPrice = price.Price;
        price.Price = dto.Price;

        await _auditLog.AddAsync(AuditActionType.Update, nameof(CargoPrice), price.Id,
            new { price.Zone, price.DeliveryType, price.MinWeight, price.MaxWeight, Price = oldPrice },
            new { price.Zone, price.DeliveryType, price.MinWeight, price.MaxWeight, Price = dto.Price },
            $"Tarife fiyatı değişti: {PriceRuleText.Describe(price.Zone, price.DeliveryType, price.MinWeight, price.MaxWeight)}, " +
            $"{oldPrice:0.00} TL → {dto.Price:0.00} TL");

        // Fiyat + işlem kaydı TEK SaveChanges: ya ikisi ya hiçbiri
        await _unitOfWork.SaveChangesAsync();
        return true;
    }

    public async Task<ExtraServiceFeeEditDto> GetFeeForEditAsync(int id)
    {
        EnsureAdmin();

        var fee = await _feeRepository.GetByIdAsync(id)
            ?? throw new NotFoundException("Ek hizmet bulunamadı.");

        return new ExtraServiceFeeEditDto { Id = fee.Id, Fee = fee.Fee, Service = fee.Service, CurrentFee = fee.Fee };
    }

    public async Task<bool> UpdateFeeAsync(ExtraServiceFeeEditDto dto)
    {
        EnsureAdmin();
        await _feeValidator.ValidateOrThrowAsync(dto);

        var fee = await _feeRepository.GetQueryable(asNoTracking: false).FirstOrDefaultAsync(f => f.Id == dto.Id)
            ?? throw new NotFoundException("Ek hizmet bulunamadı.");

        if (fee.Fee == dto.Fee)
            return false;

        var oldFee = fee.Fee;
        fee.Fee = dto.Fee;

        await _auditLog.AddAsync(AuditActionType.Update, nameof(ExtraServiceFee), fee.Id,
            new { fee.Service, Fee = oldFee },
            new { fee.Service, Fee = dto.Fee },
            $"Ek hizmet ücreti değişti: {PriceRuleText.ServiceName(fee.Service)}, {oldFee:0.00} TL → {dto.Fee:0.00} TL");

        await _unitOfWork.SaveChangesAsync();
        return true;
    }

    // Aynı bölge + aynı bant, DİĞER teslimat tipi, aktif satır
    private async Task<decimal?> FindCounterpartPriceAsync(CargoPrice price)
    {
        var otherType = price.DeliveryType == DeliveryType.Express ? DeliveryType.Standard : DeliveryType.Express;

        return await _priceRepository.GetQueryable()
            .Where(p => p.IsActive && p.Id != price.Id
                        && p.Zone == price.Zone && p.DeliveryType == otherType
                        && p.MinWeight == price.MinWeight && p.MaxWeight == price.MaxWeight)
            .Select(p => (decimal?)p.Price)
            .FirstOrDefaultAsync();
    }

    // Controller kilidi ([Authorize(Roles = Admin)]) unutulsa bile servis kapıyı kapalı tutar (fail closed)
    private void EnsureAdmin()
    {
        if (!_currentUser.IsInRole(RoleNames.Admin))
            throw new BusinessException("Fiyat kuralları sadece yöneticiler içindir.");
    }
}
