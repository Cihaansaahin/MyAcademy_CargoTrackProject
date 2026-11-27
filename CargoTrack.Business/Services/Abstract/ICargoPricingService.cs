using CargoTrack.DTO.Pricing;

namespace CargoTrack.Business.Services.Abstract;

public interface ICargoPricingService
{
    // Fiyatın TEK kaynağı: önizleme de, kargo kaydı da bu metodu çağırır.
    Task<PriceQuoteDto> CalculateAsync(PriceQuoteRequestDto request);
}
