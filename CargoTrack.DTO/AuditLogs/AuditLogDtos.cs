using CargoTrack.Entity.Enums;

namespace CargoTrack.DTO.AuditLogs;

// Faz 13.3: İşlem Kayıtları (audit log) ekranı. SALT OKUNUR: kayıtlar sadece servislerin
// IAuditLogService.AddAsync çağrısıyla, işin kendi transaction'ında yazılır; bu ekran hiçbir şey değiştirmez.

// GET formundan gelen filtre. Tarih ikisi de boşsa son 30 gün (rapor ekranlarıyla aynı kural: ReportMath.Normalize);
// istisna: EntityId verilip tarih verilmediyse o kaydın TÜM geçmişi (tarih sınırı yok).
public class AuditLogFilterDto
{
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public string? UserName { get; set; }          // içerir araması (e-posta parçası)
    public AuditActionType? ActionType { get; set; }
    public string? EntityName { get; set; }        // DB'deki EntityName'lerden biri (ör. "Cargo")
    public int? EntityId { get; set; }             // EntityName ile birlikte verilmeli (validator)
    public int Page { get; set; } = 1;
}

// Liste satırı: Old/New JSON YOK (nvarchar(max), ağır) → sadece özet kolonlar SELECT edilir.
public class AuditLogListItemDto
{
    public int Id { get; init; }
    public DateTime CreatedDate { get; init; }
    public string? UserName { get; init; }
    public AuditActionType ActionType { get; init; }
    public string EntityName { get; init; } = string.Empty;
    public int EntityId { get; init; }
    public string? Description { get; init; }
}

public class AuditLogDetailDto
{
    public int Id { get; init; }
    public DateTime CreatedDate { get; init; }
    public int? UserId { get; init; }
    public string? UserName { get; init; }
    public AuditActionType ActionType { get; init; }
    public string EntityName { get; init; } = string.Empty;
    public int EntityId { get; init; }
    public string? Description { get; init; }

    // Ham JSON (ekranda katlanır bölümde) + alan bazlı karşılaştırma (AuditDiff)
    public string? OldValues { get; init; }
    public string? NewValues { get; init; }
    public IReadOnlyList<AuditFieldChangeDto> Changes { get; init; } = [];
}

/// <summary>
/// Eski/yeni değer karşılaştırmasının bir satırı. Değerler JSON'dan METİN olarak gelir
/// (string tırnaksız, sayı/bool olduğu gibi, iç içe nesne/dizi ham JSON). Alan o tarafta yoksa null.
/// </summary>
public class AuditFieldChangeDto
{
    public string Field { get; init; } = string.Empty;
    public string? OldValue { get; init; }
    public string? NewValue { get; init; }
    public bool Changed { get; init; }
}
