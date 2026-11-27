using System.ComponentModel.DataAnnotations;

namespace CargoTrack.DTO.Branches;

// Ekle ve Düzenle aynı formu kullanır: Id = 0 ise yeni kayıt.
// Uzunluklar BranchConfiguration ile aynı (DB'de patlamadan önce formda yakala).
public class BranchFormDto
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Şube kodu zorunludur.")]
    [StringLength(20, ErrorMessage = "Kod en fazla {1} karakter olabilir.")]
    [Display(Name = "Şube Kodu")]
    public string Code { get; set; } = string.Empty;

    [Required(ErrorMessage = "Şube adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Ad en fazla {1} karakter olabilir.")]
    [Display(Name = "Şube Adı")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "İl seçiniz.")] // açık yazıldı: yoksa MVC İngilizce "field is required" ekler
    [Range(1, int.MaxValue, ErrorMessage = "İl seçiniz.")]
    [Display(Name = "İl")]
    public int CityId { get; set; }

    [Required(ErrorMessage = "İlçe zorunludur.")]
    [StringLength(50, ErrorMessage = "İlçe en fazla {1} karakter olabilir.")]
    [Display(Name = "İlçe")]
    public string District { get; set; } = string.Empty;

    [Required(ErrorMessage = "Adres zorunludur.")]
    [StringLength(250, ErrorMessage = "Adres en fazla {1} karakter olabilir.")]
    [Display(Name = "Adres")]
    public string AddressLine { get; set; } = string.Empty;

    [Required(ErrorMessage = "Telefon zorunludur.")]
    [StringLength(20, ErrorMessage = "Telefon en fazla {1} karakter olabilir.")]
    [Display(Name = "Telefon")]
    public string Phone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Transfer merkezi seçiniz.")] // açık yazıldı: yoksa MVC İngilizce "field is required" ekler
    [Range(1, int.MaxValue, ErrorMessage = "Transfer merkezi seçiniz.")]
    [Display(Name = "Bağlı Transfer Merkezi")]
    public int TransferCenterId { get; set; }

    [Display(Name = "Aktif")]
    public bool IsActive { get; set; } = true;
}
