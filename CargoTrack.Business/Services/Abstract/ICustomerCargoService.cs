using CargoTrack.DTO.Common;
using CargoTrack.DTO.MyCargos;

namespace CargoTrack.Business.Services.Abstract;

// Faz 12: MÜŞTERİ PANELİ. "Kim soruyor?" sorusunun cevabı ŞUBE değil MÜŞTERİ.
// ICargoService (personel, şube filtresi) ve ICargoTrackingService (girişsiz, filtre yok) ile karıştırılmasın diye AYRI.
public interface ICustomerCargoService
{
    // Sadece giriş yapan müşterinin gönderdiği / aldığı kargolar
    Task<PagedResult<MyCargoListItemDto>> GetMyCargosAsync(MyCargoFilterDto filter);

    // Benim değilse (ya da hiç yoksa) → NotFoundException (404). İkisi dışarıya aynı görünür.
    Task<MyCargoDetailDto> GetMyCargoDetailAsync(int id);

    // Faz 12.2: Genel Bakış kartları (aktif, dağıtımda, geciken, tamamlanan) + yakında gelecek 5 kargo
    Task<MyCargoDashboardDto> GetDashboardAsync();
}
