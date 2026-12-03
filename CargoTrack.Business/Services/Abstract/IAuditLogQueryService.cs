using CargoTrack.DTO.AuditLogs;
using CargoTrack.DTO.Common;

namespace CargoTrack.Business.Services.Abstract;

// Faz 13.3: İşlem Kayıtlarını OKUMA servisi (sadece Admin). Yazan servisten (IAuditLogService) bilerek ayrı:
// - IAuditLogService her iş servisine enjekte edilir ve rol kontrolü YOKTUR (her personel işlemi log yazar).
//   Okuma oraya eklenseydi, log yazabilen her servis tüm sistemin geçmişini de okuyabilir hale gelirdi.
// - Yazma SaveChanges yapmaz, çağıranın transaction'ına girer; okuma ise tek başına çalışır, AsNoTracking.
//   İki farklı sorumluluk, iki farklı yaşam kuralı → iki ayrı sözleşme.
public interface IAuditLogQueryService
{
    // Filtreli, sayfalı liste (20). Yeniden eskiye. Old/New JSON listede yok (sadece detayda).
    Task<PagedResult<AuditLogListItemDto>> GetListAsync(AuditLogFilterDto filter);

    // Tek kayıt + alan bazlı eski/yeni karşılaştırması. Yoksa NotFoundException (404).
    Task<AuditLogDetailDto> GetDetailAsync(int id);

    // Filtredeki "kayıt türü" açılır listesi: DB'de geçen farklı EntityName'ler (alfabetik).
    Task<IReadOnlyList<string>> GetEntityNamesAsync();
}
