using CargoTrack.Entity.Enums;

namespace CargoTrack.DTO.Cargos;

// Liste ekranının filtresi (GET query string'den bağlanır: ?search=MYC-2026&status=3&page=2)
public class CargoListFilterDto
{
    // Takip numarası (tamamı ya da bir parçası)
    public string? Search { get; set; }

    // null = tüm durumlar
    public CargoStatus? Status { get; set; }

    public int Page { get; set; } = 1;
}

// Listede sadece gösterilecek kolonlar. KİŞİSEL VERİ YOK (ad/telefon/adres detayda):
// liste ekranı en çok bakılan, en çok ekran görüntüsü alınan yer.
public class CargoListDto
{
    public int Id { get; init; }
    public string TrackingNumber { get; init; } = string.Empty;
    public CargoStatus Status { get; init; }
    public string OriginBranchCode { get; init; } = string.Empty;
    public string DestinationBranchCode { get; init; } = string.Empty;

    // Şube kodu ya da TM kodu (kargo ya şubededir ya TM'de); ikisi de yoksa null
    public string? CurrentLocation { get; init; }
    public bool IsAtTransferCenter { get; init; }

    public DateTime EstimatedDeliveryDate { get; init; }
    public DateTime CreatedDate { get; init; }

    // Sorguda hesaplanır, SAKLANMAZ: "gecikmiş" bugünün tarihine bağlı, yarın kendiliğinden değişir.
    // Saklasaydık her gece bütün kargoları güncelleyen bir iş gerekirdi.
    public bool IsDelayed { get; init; }
}

// Faz 10.3: SORUNLU KARGOLAR satırı (teslim edilemedi + iade sürecinde). Liste kuralı aynı: KİŞİSEL VERİ YOK.
public class ProblemCargoListItemDto
{
    public int Id { get; init; }
    public string TrackingNumber { get; init; } = string.Empty;
    public CargoStatus Status { get; init; }
    public string OriginBranchCode { get; init; } = string.Empty;
    public string DestinationBranchCode { get; init; } = string.Empty;
    public string? CurrentLocation { get; init; }

    // Deneme sayısı = DeliveryException satır sayısı (tek doğru kaynak)
    public int FailedAttempts { get; init; }
    public DeliveryFailureReason? LastFailureReason { get; init; }
    public DateTime? LastFailureDate { get; init; }

    // "Sıradaki iş bende mi?" Ekran için ipucu; asıl kilit ilgili servis metodunda.
    public bool CanRedispatch { get; init; }       // teslim edilemedi + kargo benim şubemde
    public bool CanCompleteReturn { get; init; }   // iade sürecinde + ben çıkış şubesiyim
}
