using CargoTrack.DTO.Cargos;
using CargoTrack.DTO.Common;
using CargoTrack.Entity.Enums;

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

    // Kargo listesi (takip no araması, durum filtresi, sayfalama). Manager: şubesini ilgilendirenler; Admin: hepsi.
    Task<PagedResult<CargoListDto>> GetListAsync(CargoListFilterDto filter);

    // Özet + hareket zaman çizelgesi + sonraki durum seçenekleri. Şube filtreli (Admin filtresiz), yoksa 404.
    Task<CargoDetailDto> GetDetailAsync(int id);

    // Hareket düzeltmesi: geçmiş değişmez, açıklamalı yeni hareket eklenir. Sadece şube personeli.
    Task AddCorrectionAsync(CargoCorrectionDto dto);

    // Genel hareket girişi: geçiş tablosu + şube yetkisi + konum + CargoMovement, tek SaveChanges.
    // Özel kapılar (teslim, başarısız deneme, iade) buradan YAPILAMAZ → Faz 9/10'daki kendi metotları.
    Task ChangeStatusAsync(CargoStatusChangeDto dto);

    // ---- Faz 9: teslimat ----

    // Şubenin dağıtımdaki kargoları (sadece şube personeli).
    Task<IReadOnlyList<DistributionListItemDto>> GetDistributionListAsync();

    // TESLİMİN TEK KAPISI: teslim kodu doğrulanır (5 hatada kilit), Delivery + hareket + audit tek SaveChanges.
    Task DeliverAsync(CargoDeliverDto dto);

    // Yeni teslim kodu üretip alıcıya SMS gönderir (eski kod geçersiz, deneme sayacı sıfır).
    Task ResendDeliveryCodeAsync(int cargoId, CargoStatus expectedStatus);

    // ---- Faz 10: sorunlu kargo ----

    // "TESLİM EDİLEMEDİ"NİN TEK KAPISI: neden zorunlu, DeliveryException + kod imhası + hareket + audit tek SaveChanges.
    // 3. başarısız denemede iade OTOMATİK başlar (aynı işlemde ReturnInProcess + göndericiye SMS).
    // Dönüş: true = bu deneme iadeyi başlattı.
    Task<bool> ReportDeliveryFailureAsync(CargoDeliveryFailDto dto);

    // "GÖNDERİCİYE İADE EDİLDİ"NİN TEK KAPISI: sadece çıkış şubesinin personeli.
    Task CompleteReturnAsync(int cargoId, CargoStatus expectedStatus);

    // Sorunlu kargolar: teslim edilemedi + iade sürecinde. Manager: şubesini ilgilendirenler; Admin: hepsi.
    Task<IReadOnlyList<ProblemCargoListItemDto>> GetProblemCargosAsync();

    // ---- Faz 12.3: şube paneli ----

    // Şube Genel Bakış: bekleyen işler, gelenler, gecikmeler (sadece şube personeli; şube filtresinden geçer).
    Task<BranchDashboardDto> GetBranchDashboardAsync();

    // ---- Faz 13.1: admin paneli ----

    // Admin Genel Bakış: sistem geneli kartlar, 7 günlük trafik, durum dağılımı, en yoğun 5 şube (sadece Admin).
    Task<AdminDashboardDto> GetAdminDashboardAsync();
}
