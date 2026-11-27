using CargoTrack.DTO.Pricing;
using CargoTrack.Entity.Enums;
using System.ComponentModel.DataAnnotations;

namespace CargoTrack.DTO.Cargos;

// KARGO KABUL FORMU
// Formda OLMAYANLAR (bilerek): fiyat, takip no, tahmini teslim, durum, ÇIKIŞ ŞUBESİ.
// Hepsini sunucu üretir; çıkış şubesi giriş yapan personelin şubesidir (claim).
// Gönderici / alıcı: Id > 0 → kayıtlı müşteri seçildi; Id = 0 → yeni müşteri, ad/soyad/telefon doldurulur.
// "Yeni ise zorunlu" gibi koşullu kurallar DataAnnotations ile yazılamaz → CargoCreateDtoValidator (Business).
public class CargoCreateDto
{
    // --- Gönderici ---
    public int SenderCustomerId { get; set; }

    [StringLength(50, ErrorMessage = "{0} en fazla {1} karakter olabilir.")] [Display(Name = "Gönderici adı")]
    public string? SenderFirstName { get; set; }

    [StringLength(50, ErrorMessage = "{0} en fazla {1} karakter olabilir.")] [Display(Name = "Gönderici soyadı")]
    public string? SenderLastName { get; set; }

    [StringLength(20, ErrorMessage = "{0} en fazla {1} karakter olabilir.")] [Display(Name = "Gönderici telefonu")]
    public string? SenderPhone { get; set; }

    // --- Alıcı ---
    public int ReceiverCustomerId { get; set; }

    [StringLength(50, ErrorMessage = "{0} en fazla {1} karakter olabilir.")] [Display(Name = "Alıcı adı")]
    public string? ReceiverFirstName { get; set; }

    [StringLength(50, ErrorMessage = "{0} en fazla {1} karakter olabilir.")] [Display(Name = "Alıcı soyadı")]
    public string? ReceiverLastName { get; set; }

    [StringLength(20, ErrorMessage = "{0} en fazla {1} karakter olabilir.")] [Display(Name = "Alıcı telefonu")]
    public string? ReceiverPhone { get; set; }

    // --- Alıcı adresi: Id > 0 → alıcının kayıtlı adresi; 0 → yeni adres ---
    public int ReceiverAddressId { get; set; }

    [StringLength(50, ErrorMessage = "{0} en fazla {1} karakter olabilir.")] [Display(Name = "Adres başlığı")]
    public string? AddressTitle { get; set; }

    [Display(Name = "İl")]
    public int? AddressCityId { get; set; }

    [StringLength(50, ErrorMessage = "{0} en fazla {1} karakter olabilir.")] [Display(Name = "İlçe")]
    public string? AddressDistrict { get; set; }

    [StringLength(250, ErrorMessage = "{0} en fazla {1} karakter olabilir.")] [Display(Name = "Açık adres")]
    public string? AddressLine { get; set; }

    // --- Gönderi ---
    [Required(ErrorMessage = "Varış şubesi seçiniz.")]
    [Range(1, int.MaxValue, ErrorMessage = "Varış şubesi seçiniz.")]
    [Display(Name = "Varış şubesi")]
    public int DestinationBranchId { get; set; }

    [StringLength(200, ErrorMessage = "İçerik en fazla {1} karakter olabilir.")]
    [Display(Name = "İçerik")]
    public string? Content { get; set; }

    [Range(typeof(decimal), "0.01", "1000", ParseLimitsInInvariantCulture = true, ErrorMessage = "Ağırlık 0,01 ile 1000 kg arasında olmalıdır.")]
    [Display(Name = "Ağırlık (kg)")]
    public decimal Weight { get; set; }

    [Range(typeof(decimal), "1", "300", ParseLimitsInInvariantCulture = true, ErrorMessage = "En 1 ile 300 cm arasında olmalıdır.")]
    [Display(Name = "En (cm)")]
    public decimal Width { get; set; }

    [Range(typeof(decimal), "1", "300", ParseLimitsInInvariantCulture = true, ErrorMessage = "Boy 1 ile 300 cm arasında olmalıdır.")]
    [Display(Name = "Boy (cm)")]
    public decimal Length { get; set; }

    [Range(typeof(decimal), "1", "300", ParseLimitsInInvariantCulture = true, ErrorMessage = "Yükseklik 1 ile 300 cm arasında olmalıdır.")]
    [Display(Name = "Yükseklik (cm)")]
    public decimal Height { get; set; }

    [Display(Name = "Teslimat tipi")]
    public DeliveryType DeliveryType { get; set; } = DeliveryType.Standard;

    // Formda checkbox listesi (her biri ayrı değer gönderir); servis bunları [Flags] olarak birleştirir.
    [Display(Name = "Ek hizmetler")]
    public List<ExtraService> ExtraServices { get; set; } = [];
}

// Telefonla müşteri arama sonucu (kargo kabul ekranındaki "Ara" butonu)
public class CustomerLookupDto
{
    public int Id { get; init; }
    public string FullName { get; init; } = string.Empty;
    public List<AddressLookupDto> Addresses { get; init; } = [];
}

public class AddressLookupDto
{
    public int Id { get; init; }
    public int CityId { get; init; }
    public string Text { get; init; } = string.Empty;   // "Ev - Kadıköy / İstanbul"
}

// Fiyat önizleme sonucu: fiyat dökümü + tahmini teslim tarihi
public class CargoQuoteResultDto
{
    public PriceQuoteDto Price { get; init; } = null!;
    public DateTime EstimatedDeliveryDate { get; init; }
}

// Kayıt sonrası özet ekranı (fiş)
public class CargoSummaryDto
{
    public int Id { get; init; }
    public string TrackingNumber { get; init; } = string.Empty;
    public CargoStatus Status { get; init; }
    public DateTime CreatedDate { get; init; }
    public string? Content { get; init; }

    public string SenderName { get; init; } = string.Empty;
    public string SenderPhone { get; init; } = string.Empty;
    public string ReceiverName { get; init; } = string.Empty;
    public string ReceiverPhone { get; init; } = string.Empty;
    public string ReceiverAddress { get; init; } = string.Empty;

    public string OriginBranch { get; init; } = string.Empty;
    public string DestinationBranch { get; init; } = string.Empty;

    public decimal Weight { get; init; }
    public decimal Desi { get; init; }
    public decimal ChargeableWeight { get; init; }
    public DeliveryType DeliveryType { get; init; }
    public ExtraService ExtraServices { get; init; }
    public decimal Price { get; init; }
    public DateTime EstimatedDeliveryDate { get; init; }
}
