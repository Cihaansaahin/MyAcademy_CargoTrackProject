using CargoTrack.Entity.Enums;

namespace CargoTrack.Business.Services.Abstract;

// "Kim, ne zaman, neyi, neyden neye değiştirdi?" kaydı.
// Otomatik (SaveChanges interceptor) DEĞİL, servisler AÇIKÇA çağırır: neyin loglanacağına iş kuralı karar verir,
// açıklama ("Durum: Şubede → Transfer merkezinde") insan diliyle yazılır, kişisel veri bilinçli olarak dışarıda kalır.
public interface IAuditLogService
{
    // Log satırını SADECE sepete ekler, SaveChanges YAPMAZ.
    // Çağıranın SaveChanges'ı ile aynı transaction'a girer: iş yazılmazsa log da yazılmaz, log yazılmazsa iş de.
    // oldValues / newValues: anonim nesne (ör. new { Status, CurrentBranchId }) → JSON. null → kolon NULL.
    Task AddAsync(AuditActionType action, string entityName, int entityId,
                  object? oldValues, object? newValues, string? description);
}
