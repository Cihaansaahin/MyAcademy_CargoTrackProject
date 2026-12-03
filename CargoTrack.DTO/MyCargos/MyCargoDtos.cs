using CargoTrack.DTO.Tracking;
using CargoTrack.Entity.Enums;

namespace CargoTrack.DTO.MyCargos;

// Faz 12: MÜŞTERİ PANELİ ("Kargolarım"). Giriş yapmış müşteri SADECE gönderici ya da alıcısı olduğu kargoları görür.
// Personel DTO'larından (CargoSummaryDto vb.) AYRI, beyaz liste: müşteri bir kargonun TARAFIDIR, personel değil.
// YOK (bilerek): telefonlar, teslim kodu bilgisi, personel adları, şube kodları, hareket açıklaması (serbest metin),
// düzeltme hareketleri, iç notlar.

// Bu kargoda ben kimim? Aynı kargo, iki farklı bakış (ör. ücreti sadece gönderen görür).
public enum CargoPartyRole
{
    Sender = 1,     // ben gönderdim
    Receiver = 2,   // bana geliyor
    Both = 3        // kendime gönderdim (gönderici = alıcı)
}

// GET query string: /User/Cargo?completed=true&page=2
public class MyCargoFilterDto
{
    // false = yoldaki (aktif) kargolar, true = tamamlananlar (teslim edildi / iade edildi)
    public bool Completed { get; set; }

    public int Page { get; set; } = 1;
}

public class MyCargoListItemDto
{
    public int Id { get; init; }
    public string TrackingNumber { get; init; } = string.Empty;
    public CargoStatus Status { get; init; }
    public CargoPartyRole Role { get; init; }

    // Karşı taraf: ben gönderdiysem alıcı, bana geliyorsa gönderen. Tam ad (iki taraf zaten birbirini tanıyor).
    public string CounterpartName { get; init; } = string.Empty;

    public string OriginCity { get; init; } = string.Empty;
    public string DestinationCity { get; init; } = string.Empty;

    public DateTime CreatedDate { get; init; }
    public DateTime EstimatedDeliveryDate { get; init; }
    public bool IsDelayed { get; init; }
}

public class MyCargoDetailDto
{
    public int Id { get; init; }
    public string TrackingNumber { get; init; } = string.Empty;
    public CargoStatus Status { get; init; }
    public CargoPartyRole Role { get; init; }

    public DateTime AcceptedDate { get; init; }
    public DateTime EstimatedDeliveryDate { get; init; }
    public bool IsDelayed { get; init; }

    public DeliveryType DeliveryType { get; init; }
    public ExtraService ExtraServices { get; init; }
    public decimal Weight { get; init; }
    public string? Content { get; init; }

    // SADECE gönderen görür (ödeyen o). Alıcıya null: hediye gönderilen kişi ücreti görmesin.
    public decimal? Price { get; init; }

    public string SenderName { get; init; } = string.Empty;
    public string ReceiverName { get; init; } = string.Empty;

    // Teslimat adresi: iki taraf da biliyor (gönderen yazdı, alıcının kendi adresi)
    public string DeliveryAddress { get; init; } = string.Empty;

    // Şube bilgisi herkese açık sayfadakiyle aynı biçim (il/ilçe/şube adı)
    public PublicLocationDto Origin { get; init; } = null!;
    public PublicLocationDto Destination { get; init; } = null!;
    public string? CurrentLocation { get; init; }

    // Teslim edildiyse: ne zaman, kim aldı ("komşusu Ayşe" gibi; taraflar bunu bilmek ister)
    public DateTime? DeliveredDate { get; init; }
    public string? ReceivedByName { get; init; }

    // Teslim edilemediyse: kaç deneme, son neden. Neden bir ENUM (serbest metin değil) → güvenle gösterilir.
    public int FailedAttempts { get; init; }
    public DeliveryFailureReason? LastFailureReason { get; init; }

    public IReadOnlyList<MyCargoEventDto> Events { get; init; } = [];
}

// Zaman çizelgesi satırı: durum + yer + zaman (açıklama yok; herkese açık takiple aynı kural)
public class MyCargoEventDto
{
    public CargoStatus Status { get; init; }
    public DateTime Date { get; init; }
    public string? Location { get; init; }
}

// Faz 12.2: Müşteri panelinin Genel Bakış sayfası
public class MyCargoDashboardDto
{
    public int ActiveCount { get; init; }          // yoldaki (teslim/iade edilmemiş)
    public int OutForDeliveryCount { get; init; }  // bugün dağıtımda
    public int DelayedCount { get; init; }         // tahmini teslim günü geçmiş
    public int CompletedCount { get; init; }       // teslim edildi + iade edildi

    // Yoldaki kargolar, teslimi en yakın olan önce (en fazla 5)
    public IReadOnlyList<MyCargoListItemDto> Upcoming { get; init; } = [];
}
