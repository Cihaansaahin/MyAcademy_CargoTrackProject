using System.ComponentModel.DataAnnotations;

namespace CargoTrack.DTO.TransferCenters;

// Uzunluklar TransferCenterConfiguration ile aynı
public class TransferCenterFormDto
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Kod zorunludur.")]
    [StringLength(20, ErrorMessage = "Kod en fazla {1} karakter olabilir.")]
    [Display(Name = "Kod")]
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ad zorunludur.")]
    [StringLength(100, ErrorMessage = "Ad en fazla {1} karakter olabilir.")]
    [Display(Name = "Transfer Merkezi Adı")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "İl seçiniz.")] // açık yazıldı: yoksa MVC İngilizce "field is required" ekler
    [Range(1, int.MaxValue, ErrorMessage = "İl seçiniz.")]
    [Display(Name = "İl")]
    public int CityId { get; set; }

    [Required(ErrorMessage = "Adres zorunludur.")]
    [StringLength(250, ErrorMessage = "Adres en fazla {1} karakter olabilir.")]
    [Display(Name = "Adres")]
    public string AddressLine { get; set; } = string.Empty;

    [Display(Name = "Aktif")]
    public bool IsActive { get; set; } = true;
}
