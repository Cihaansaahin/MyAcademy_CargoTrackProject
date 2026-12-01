using CargoTrack.Entity.Enums;
using System.ComponentModel.DataAnnotations;

namespace CargoTrack.DTO.Cargos;

// TESLİM FORMU (Faz 9). Formda OLMAYANLAR (bilerek): personel, tarih, şube, durum → hepsi sunucuda.
public class CargoDeliverDto
{
    // URL'den alınır (controller yazar)
    public int CargoId { get; set; }

    // Ekranda görülen durum (eski ekran kontrolü, ChangeStatus ile aynı kalıp)
    public CargoStatus ExpectedStatus { get; set; }

    // Alıcının SMS'le aldığı 6 haneli kod. Uzunluk/rakam kuralı Business'ta (DeliveryCode.IsValidFormat).
    [Required(ErrorMessage = "{0} zorunludur.")]
    [Display(Name = "Teslim kodu")]
    public string DeliveryCode { get; set; } = string.Empty;

    // Uzunluklar DeliveryConfiguration ile aynı
    [Required(ErrorMessage = "{0} zorunludur.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "{0} en az {2}, en fazla {1} karakter olmalıdır.")]
    [Display(Name = "Teslim alan")]
    public string ReceivedByName { get; set; } = string.Empty;

    [StringLength(50, ErrorMessage = "{0} en fazla {1} karakter olabilir.")]
    [Display(Name = "Yakınlık")]
    public string? ReceiverRelation { get; set; }

    [StringLength(500, ErrorMessage = "{0} en fazla {1} karakter olabilir.")]
    [Display(Name = "Not")]
    public string? Note { get; set; }
}

// Teslim edilmiş kargonun detayında gösterilen bilgi
public class CargoDeliveryInfoDto
{
    public DateTime DeliveredDate { get; init; }
    public string ReceivedByName { get; init; } = string.Empty;
    public string? ReceiverRelation { get; init; }
    public string? Note { get; init; }
    public string DeliveredBy { get; init; } = string.Empty;   // teslim eden personel
}

// DAĞITIM LİSTESİ satırı: kuryenin işine yarayan alanlar (adres, telefon) + kod durumu (kodun kendisi DEĞİL)
public class DistributionListItemDto
{
    public int Id { get; init; }
    public string TrackingNumber { get; init; } = string.Empty;
    public string ReceiverName { get; init; } = string.Empty;
    public string ReceiverPhone { get; init; } = string.Empty;
    public string ReceiverAddress { get; init; } = string.Empty;
    public DeliveryType DeliveryType { get; init; }
    public DateTime EstimatedDeliveryDate { get; init; }
    public bool IsDelayed { get; init; }
    public DateTime? DispatchedAt { get; init; }   // son "dağıtıma çıktı" hareketinin zamanı
    public bool HasDeliveryCode { get; init; }
    public int DeliveryCodeFailedAttempts { get; init; }
}
