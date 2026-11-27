using CargoTrack.DTO.Cargos;

namespace CargoTrack.Business.Services.Abstract;

// Kargo yaşam döngüsünün servisi. Faz 7: oluşturma. Faz 8: durum makinesi (ChangeStatusAsync), liste, detay.
public interface ICargoService
{
    // Formdaki bilgilerle fiyat + tahmini teslim önizlemesi (kayıt YOK)
    Task<CargoQuoteResultDto> QuoteAsync(CargoCreateDto dto);

    // Kargoyu kabul eder: fiyat/SLA/takip no sunucuda üretilir, ilk hareket yazılır. Yeni kargonun Id'si döner.
    Task<int> CreateAsync(CargoCreateDto dto);

    // Kabul fişi. Şube filtreli: başka şubenin kargosu → 404 (IDOR).
    Task<CargoSummaryDto> GetSummaryAsync(int id);
}
