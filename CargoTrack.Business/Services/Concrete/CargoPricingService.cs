using CargoTrack.Business.Exceptions;
using CargoTrack.Business.Extensions;
using CargoTrack.Business.Pricing;
using CargoTrack.Business.Services.Abstract;
using CargoTrack.DataAccess.Repositories.Abstract;
using CargoTrack.DTO.Pricing;
using CargoTrack.Entity.Entities;
using CargoTrack.Entity.Enums;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CargoTrack.Business.Services.Concrete;

// Görevi: hesap için gereken GÜNCEL veriyi DB'den toplamak ve saf hesaplayıcıya vermek.
// Hesabın kendisi CargoPriceCalculator'da (DB'siz, test edilebilir).
// Kayıt YOK: bu servis sadece okur. Fiyatı Cargo'ya yazmak (anın fotoğrafı) CargoService'in işi.
public class CargoPricingService : ICargoPricingService
{
    private readonly IRepository<Branch> _branchRepository;
    private readonly IRepository<CargoPrice> _cargoPriceRepository;
    private readonly IRepository<ExtraServiceFee> _extraServiceFeeRepository;
    private readonly IValidator<PriceQuoteRequestDto> _validator;

    public CargoPricingService(
        IRepository<Branch> branchRepository,
        IRepository<CargoPrice> cargoPriceRepository,
        IRepository<ExtraServiceFee> extraServiceFeeRepository,
        IValidator<PriceQuoteRequestDto> validator)
    {
        _branchRepository = branchRepository;
        _cargoPriceRepository = cargoPriceRepository;
        _extraServiceFeeRepository = extraServiceFeeRepository;
        _validator = validator;
    }

    public async Task<PriceQuoteDto> CalculateAsync(PriceQuoteRequestDto request)
    {
        await _validator.ValidateOrThrowAsync(request);

        var zone = await ResolveZoneAsync(request.OriginBranchId, request.DestinationBranchId);

        // Sadece bu bölge + teslimat tipinin AKTİF satırları (en fazla birkaç satır)
        var bands = await _cargoPriceRepository.GetQueryable()
            .Where(p => p.IsActive && p.Zone == zone && p.DeliveryType == request.DeliveryType)
            .Select(p => new PriceBand(p.MinWeight, p.MaxWeight, p.Price))
            .ToListAsync();

        var fees = await _extraServiceFeeRepository.GetQueryable()
            .Where(f => f.IsActive)
            .ToDictionaryAsync(f => f.Service, f => f.Fee);

        return CargoPriceCalculator.Calculate(request, zone, bands, fees);
    }

    // Bölge, şubelerin ilinden hesaplanır (formdan "bölge" gelmez: kullanıcı ucuz bölgeyi seçemesin).
    private async Task<DistanceZone> ResolveZoneAsync(int originBranchId, int destinationBranchId)
    {
        var branches = await _branchRepository.GetQueryable()
            .Where(b => b.Id == originBranchId || b.Id == destinationBranchId)
            .Select(b => new { b.Id, b.IsActive, b.CityId, b.City.Region })
            .ToListAsync();

        var origin = branches.FirstOrDefault(b => b.Id == originBranchId)
            ?? throw new BusinessException("Çıkış şubesi bulunamadı.");
        var destination = branches.FirstOrDefault(b => b.Id == destinationBranchId)
            ?? throw new BusinessException("Varış şubesi bulunamadı.");

        // Pasif şube yeni iş almaz (Faz 6 kuralı) → ona fiyat da verilmez
        if (!origin.IsActive || !destination.IsActive)
            throw new BusinessException("Pasif şubeye/şubeden gönderi yapılamaz.");

        return CargoPriceCalculator.ResolveZone(origin.CityId, origin.Region, destination.CityId, destination.Region);
    }
}
