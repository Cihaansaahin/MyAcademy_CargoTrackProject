using CargoTrack.Business.Services.Abstract;
using CargoTrack.DataAccess.Repositories.Abstract;
using CargoTrack.Entity.Entities;
using CargoTrack.Entity.Enums;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CargoTrack.Business.Services.Concrete;

public class AuditLogService : IAuditLogService
{
    private const int MaxDescriptionLength = 500; // AuditLogConfiguration ile aynı sınır

    // Tek seferlik ayar (JsonSerializerOptions her çağrıda yaratılırsa iç önbelleği boşa gider).
    // - JsonStringEnumConverter: "Status": 3 yerine "Status": "AtTransferCenter" → log yıllar sonra da okunur,
    //   enum'un sayısı değişse bile eski kayıt yanlış anlama gelmez.
    // - UnsafeRelaxedJsonEscaping: "Şube" → "Şube" olmasın. "Unsafe" adı HTML'e gömme durumu için;
    //   biz bu metni DB'ye yazıyoruz, ekranda Razor zaten encode eder.
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Converters = { new JsonStringEnumConverter() },
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly IRepository<AuditLog> _auditLogRepository;
    private readonly ICurrentUserService _currentUser;

    public AuditLogService(IRepository<AuditLog> auditLogRepository, ICurrentUserService currentUser)
    {
        _auditLogRepository = auditLogRepository;
        _currentUser = currentUser;
    }

    public Task AddAsync(AuditActionType action, string entityName, int entityId,
                         object? oldValues, object? newValues, string? description)
    {
        var log = new AuditLog
        {
            // UserName anın fotoğrafı: kullanıcı sonradan silinse/e-postası değişse de log "kim yaptı"yı kaybetmez.
            // FK yok (bilerek): log, kullanıcı tablosundaki değişikliklerden bağımsız yaşamalı.
            UserId = _currentUser.UserId,
            UserName = _currentUser.UserName,
            ActionType = action,
            EntityName = entityName,
            EntityId = entityId,
            OldValues = Serialize(oldValues),
            NewValues = Serialize(newValues),
            Description = description is { Length: > MaxDescriptionLength } ? description[..MaxDescriptionLength] : description
            // CreatedDate = işlem tarihi → DbContext.SaveChanges override'ı doldurur.
        };

        // Sadece sepete: SaveChanges çağıranın işi (aynı transaction)
        return _auditLogRepository.AddAsync(log);
    }

    // Saf fonksiyon (DB yok) → birim testli: enum string mi, Türkçe karakter kaçıyor mu?
    public static string? Serialize(object? values)
        => values is null ? null : JsonSerializer.Serialize(values, values.GetType(), JsonOptions);
}
