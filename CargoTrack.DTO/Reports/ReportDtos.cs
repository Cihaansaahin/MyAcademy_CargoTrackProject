using CargoTrack.DTO.Common;
using CargoTrack.Entity.Enums;

namespace CargoTrack.DTO.Reports;

// Faz 13.2: Admin performans raporları. Hepsi TÜM sistem üzerinden (şube filtresi yok, sadece Admin).
// Kişisel veri yok: şube adı/kodu, personel adı ve sayılar (müşteri bilgisi hiçbir raporda yer almaz).

// Raporların ortak tarih aralığı (GET formundan gelir). İkisi de boşsa son 30 gün (bugün dahil).
public class ReportFilterDto
{
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
}

// R4 (personel) ek olarak şube filtresi ve sayfa alır.
public class EmployeeReportFilterDto : ReportFilterDto
{
    public int? BranchId { get; set; }
    public int Page { get; set; } = 1;
}

/// <summary>
/// Normalize edilmiş rapor aralığı: [From, To] gün olarak İKİSİ DE DAHİL. Sorgularda yarı açık
/// [From, ToExclusive) kullanılır (ToExclusive = To + 1 gün): saat oyunu yok, gün sonu kaçmaz.
/// </summary>
public class ReportPeriodDto
{
    public DateTime From { get; init; }
    public DateTime To { get; init; }
    public DateTime ToExclusive => To.AddDays(1);
    public int DayCount { get; init; }
}

// ---------------- R1: Şube sıralaması ----------------

/// <summary>
/// R1. En fazla kargo GÖNDEREN şubeler: aralıkta kabul edilen (Cargo.CreatedDate) kargolar, çıkış şubesine göre.
/// En fazla TESLİMAT yapan şubeler: aralıkta teslim edilen (Delivery.DeliveredDate) kargolar, varış şubesine göre.
/// Her liste ilk 10; eşitlikte şube koduna göre.
/// </summary>
public class BranchRankingReportDto
{
    public ReportPeriodDto Period { get; init; } = new();
    public IReadOnlyList<BranchCountDto> TopSenders { get; init; } = [];
    public IReadOnlyList<BranchCountDto> TopDeliverers { get; init; } = [];
}

public class BranchCountDto
{
    public int BranchId { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public int Count { get; init; }
}

// ---------------- R2: Şube hacmi ve teslimat başarı oranı ----------------

/// <summary>
/// R2. Tüm AKTİF şubeler (işlemi 0 olan da), işlem hacmine göre azalan.
/// İşlem = aralıkta o şubede kaydedilen kargo hareketi (CargoMovement.BranchId). Günlük ortalama = işlem / gün sayısı.
/// Teslimat başarı oranı DENEME bazlı = başarılı teslim / (başarılı teslim + başarısız deneme);
/// ikisi de aralıkta ve kargonun VARIŞ şubesine göre. Hiç deneme yoksa null ("-").
/// </summary>
public class BranchVolumeReportDto
{
    public ReportPeriodDto Period { get; init; } = new();
    public IReadOnlyList<BranchVolumeRowDto> Rows { get; init; } = [];
}

public class BranchVolumeRowDto
{
    public int BranchId { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public int MovementCount { get; init; }
    public decimal DailyAverage { get; init; }
    public int SuccessfulDeliveries { get; init; }
    public int FailedAttempts { get; init; }
    public decimal? SuccessRate { get; init; }
}

// ---------------- R3: Geciken kargosu en çok olan şubeler ----------------

/// <summary>
/// R3. Varış şubesine göre: şu an geciken kargo (bugünkü gecikme kuralı: tahmini teslim günü geçmiş,
/// teslim/iade edilmemiş; aralıktan BAĞIMSIZ, anlık durum) + aralıkta GEÇ teslim edilen
/// (teslim günü > tahmini teslim günü). Şu an gecikene göre azalan, ilk 10; iki sayısı da 0 olan şube listede yok.
/// </summary>
public class DelayedBranchesReportDto
{
    public ReportPeriodDto Period { get; init; } = new();
    public IReadOnlyList<DelayedBranchRowDto> Rows { get; init; } = [];
}

public class DelayedBranchRowDto
{
    public int BranchId { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public int CurrentlyDelayed { get; init; }
    public int LateDelivered { get; init; }
}

// ---------------- R4: Personel performansı ----------------

/// <summary>
/// R4. Her personel için aralıkta: teslimat (Delivery.EmployeeId), başarısız teslimat denemesi
/// (DeliveryException.EmployeeId), işlem (CargoMovement.EmployeeId; düzeltme hareketleri DAHİL) ve
/// günlük ortalama işlem (işlem / gün sayısı). İşlem sayısına göre azalan, sayfalı (20).
/// </summary>
public class EmployeePerformanceReportDto
{
    public ReportPeriodDto Period { get; init; } = new();
    public PagedResult<EmployeePerformanceRowDto> Employees { get; init; } = new();
}

public class EmployeePerformanceRowDto
{
    public int EmployeeId { get; init; }
    public string FullName { get; init; } = string.Empty;
    public EmployeePosition Position { get; init; }
    public string BranchCode { get; init; } = string.Empty;
    public string BranchName { get; init; } = string.Empty;
    public int DeliveryCount { get; init; }
    public int FailedDeliveryCount { get; init; }
    public int MovementCount { get; init; }
    public decimal DailyAverage { get; init; }
}

// ---------------- R5: Genel performans ----------------

/// <summary>
/// R5. Aralıkta teslim edilen kargolar üzerinden:
/// ortalama teslimat süresi = ortalama (teslim anı − kabul anı), saat;
/// zamanında teslimat oranı = teslim günü ≤ tahmini teslim günü olanlar / teslim edilenler;
/// iade oranı = aralıkta TAMAMLANAN iadeler (göndericiye iade edildi hareketi, düzeltme hariç) / (teslim + tamamlanan iade).
/// Payda 0 → null ("-").
/// </summary>
public class PerformanceSummaryDto
{
    public ReportPeriodDto Period { get; init; } = new();
    public int DeliveredCount { get; init; }
    public double? AverageDeliveryHours { get; init; }
    public int OnTimeCount { get; init; }
    public decimal? OnTimeRate { get; init; }
    public int ReturnedCount { get; init; }
    public decimal? ReturnRate { get; init; }
}
