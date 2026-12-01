using CargoTrack.Entity.Enums;
using System.ComponentModel.DataAnnotations;

namespace CargoTrack.DTO.Cargos;

// Kargo detay ekranı: özet (kabul fişindeki bilgiler) + hareket geçmişi + "buradan nereye gidilebilir?"
public class CargoDetailDto
{
    // Kabul fişiyle AYNI alanlar → aynı projeksiyon (CargoService.SummaryProjection) tekrar kullanılır
    public CargoSummaryDto Summary { get; init; } = null!;

    public string? CurrentLocation { get; init; }
    public bool IsAtTransferCenter { get; init; }
    public int? CurrentTransferCenterId { get; init; }
    public bool IsDelayed { get; init; }

    // Eskiden yeniye (zaman çizelgesi yukarıdan aşağı okunur)
    public IReadOnlyList<CargoMovementDto> Movements { get; init; } = [];

    // Genel hareket formunun seçenekleri (özel kapılar ve TM → TM aktarma hariç)
    public IReadOnlyList<CargoStatus> NextStatuses { get; init; } = [];

    // TM → TM aktarma ayrı bir form: sadece Admin ve kargo TM'deyken
    public bool CanTransferBetweenCenters { get; init; }

    // Düzeltme hareketi: sadece şube personeli (Admin'in personel kaydı yok)
    public bool CanAddCorrection { get; init; }

    // ---- Faz 9: teslimat ----
    // Teslim formu: sadece şube personeli, kargo dağıtımdayken ve şu an onun şubesindeyken
    public bool CanDeliver { get; init; }

    // Kodun KENDİSİ hiçbir DTO'da yok; ekran sadece "kod var mı, kaç yanlış deneme yapıldı" bilir.
    public bool HasDeliveryCode { get; init; }
    public int DeliveryCodeFailedAttempts { get; init; }
    public int DeliveryCodeMaxAttempts { get; init; }
    public bool IsDeliveryCodeLocked => DeliveryCodeFailedAttempts >= DeliveryCodeMaxAttempts;

    // Teslim edilmişse: kime, ne zaman, kim teslim etti
    public CargoDeliveryInfoDto? Delivery { get; init; }

    // ---- Faz 10: başarısız teslim denemeleri ----
    // "Teslim edilemedi" bildirimini de teslim formunu gören kişi girer (kargo dağıtımda + onun şubesinden).
    public bool CanReportFailure => CanDeliver;

    // Eskiden yeniye. Deneme sayısı = bu listenin uzunluğu (ayrı bir sayaç kolonu yok, tek doğru kaynak).
    public IReadOnlyList<DeliveryAttemptDto> DeliveryAttempts { get; init; } = [];
    public int MaxDeliveryAttempts { get; init; }

    // Faz 10.2: iade sürecindeki kargoyu göndericiye teslim etme (sadece çıkış şubesi personeli)
    public bool CanCompleteReturn { get; init; }
}

public class CargoMovementDto
{
    public CargoStatus? FromStatus { get; init; }   // null = ilk hareket (kabul)
    public CargoStatus ToStatus { get; init; }
    public DateTime MovementDate { get; init; }

    // "IST-KAD - Kadıköy Şubesi" ya da "TM-IST - İstanbul Transfer Merkezi"
    public string? Location { get; init; }
    public bool IsTransferCenter { get; init; }

    // Personel adı ya da "Merkez operasyon" (Admin)
    public string PerformedBy { get; init; } = string.Empty;
    public string? Description { get; init; }

    // Düzeltme kaydı mı? (kural ve gerekçesi: CargoService.IsCorrectionMovement)
    public bool IsCorrection { get; init; }
}

// HAREKET DÜZELTMESİ: yanlış girilen bir hareket SİLİNMEZ/DEĞİŞTİRİLMEZ; üstüne açıklamalı yeni bir satır eklenir.
// Muhasebedeki "ters kayıt" gibi: defterden sayfa yırtılmaz, düzeltme kaydı atılır.
public class CargoCorrectionDto
{
    // URL'den alınır (controller yazar)
    public int CargoId { get; set; }

    // Ekrandaki durum: bu arada kargo ilerlediyse düzeltme yanlış duruma yazılmasın (ChangeStatus ile aynı kalıp)
    public CargoStatus ExpectedStatus { get; set; }

    // 490 = hareket açıklaması kolonu (500) − "DÜZELTME: " öneki (10 karakter)
    [Required(ErrorMessage = "{0} zorunludur.")]
    [StringLength(490, MinimumLength = 10, ErrorMessage = "{0} en az {2}, en fazla {1} karakter olmalıdır.")]
    [Display(Name = "Düzeltme açıklaması")]
    public string Description { get; set; } = string.Empty;
}
