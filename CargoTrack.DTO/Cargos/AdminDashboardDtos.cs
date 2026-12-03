using CargoTrack.Entity.Enums;

namespace CargoTrack.DTO.Cargos;

// Faz 13.1: Admin Genel Bakış. Şube filtresi YOK: tüm sistemin sayıları (merkez operasyon).
// Kişisel veri yok: sadece sayılar, şube adı/kodu ve tarihler.
public class AdminDashboardDto
{
    // ---- Kartlar (tek sorguda sayılır) ----
    public int TotalCargos { get; init; }
    public int ActiveCargos { get; init; }       // son durumda olmayan: teslim edildi / göndericiye iade edildi DIŞINDAKİLER
    public int DelayedCargos { get; init; }      // tahmini teslim günü geçmiş, teslim/iade edilmemiş (IsDelayed kuralı)
    public int DeliveredCount { get; init; }
    public int ReturnedCount { get; init; }      // göndericiye iade edildi (son durum)

    /// <summary>
    /// Teslimat oranı (0–1 arası): teslim edilen / (teslim edilen + göndericiye iade edilen).
    /// Sadece SONUÇLANMIŞ kargolar üzerinden; hiç sonuçlanmış kargo yoksa null (ekranda "-").
    /// </summary>
    public decimal? DeliveryRate { get; init; }

    public int ActiveBranchCount { get; init; }

    /// <summary>
    /// Aktif personel: silinmemiş personel kaydı; giriş hesabı varsa hesabı aktif olmalı.
    /// Hesabı olmayan personel (ör. sisteme girmeyen kurye) çalışıyor sayılır; hesabı pasife alınan sayılmaz.
    /// </summary>
    public int ActiveEmployeeCount { get; init; }

    // ---- Grafikler ----

    // Son 7 gün (bugün dahil), eskiden yeniye. Hareketsiz gün de 0 ile listede (grafikte boşluk kaybolmasın).
    public IReadOnlyList<DailyTrafficDto> Last7Days { get; init; } = [];

    // Durum dağılımı: sadece en az bir kargosu olan durumlar, enum sırasıyla.
    public IReadOnlyList<StatusCountDto> StatusDistribution { get; init; } = [];

    // ---- Tablo ----

    // İşlem hacmine göre en yoğun 5 şube (tanım: BusiestBranchDto.Volume)
    public IReadOnlyList<BusiestBranchDto> TopBranches { get; init; } = [];
}

public class DailyTrafficDto
{
    public DateTime Date { get; init; }
    public int AcceptedCount { get; init; }    // o gün kabul edilen (Cargo.CreatedDate)
    public int DeliveredCount { get; init; }   // o gün teslim edilen (Delivery.DeliveredDate)
}

public class StatusCountDto
{
    public CargoStatus Status { get; init; }
    public int Count { get; init; }
}

public class BusiestBranchDto
{
    public int BranchId { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Code { get; init; } = string.Empty;

    /// <summary>
    /// İşlem hacmi = çıkış şubesi olduğu kargo sayısı + varış şubesi olduğu kargo sayısı (tüm zamanlar, tüm durumlar).
    /// Kabul de teslim de şubeye iş yükü olduğu için ikisi toplanır; çıkış ve varışı aynı şube olan kargo
    /// o şubeye 2 işlem yazar (hem kabul hem teslim orada yapılır).
    /// </summary>
    public int Volume { get; init; }

    public int OriginCount { get; init; }        // çıkış şubesi olduğu kargo
    public int DestinationCount { get; init; }   // varış şubesi olduğu kargo
}
