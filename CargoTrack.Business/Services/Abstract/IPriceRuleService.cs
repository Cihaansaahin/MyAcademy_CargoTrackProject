using CargoTrack.DTO.Pricing;

namespace CargoTrack.Business.Services.Abstract;

// FAZ 14.5a — Admin fiyat kuralları (tarife + ek hizmet ücretleri). Sadece Admin.
// Kapsam bilinçli olarak dar: sadece mevcut satırların FİYATI değişir. Bant/bölge/tip ekleme-silme yok
// (fiyat hesabı her bölge × tip için kesintisiz bantlara güvenir; satır silmek tarifede delik açar).
public interface IPriceRuleService
{
    Task<PriceRuleOverviewDto> GetOverviewAsync();

    Task<CargoPriceEditDto> GetPriceForEditAsync(int id);
    // Değişiklik olduysa true; fiyat aynıysa false (kayıt ve işlem kaydı yazılmaz)
    Task<bool> UpdatePriceAsync(CargoPriceEditDto dto);

    Task<ExtraServiceFeeEditDto> GetFeeForEditAsync(int id);
    Task<bool> UpdateFeeAsync(ExtraServiceFeeEditDto dto);
}
