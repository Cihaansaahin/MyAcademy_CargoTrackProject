using CargoTrack.Entity.Enums;
using System.ComponentModel.DataAnnotations;

namespace CargoTrack.DTO.Cargos;

// YENİ HAREKET GİRİŞİ (genel durum değişikliği)
// Formda OLMAYANLAR (bilerek): şube, personel, tarih, TM (sadece aktarmada seçilir) → hepsi sunucuda.
public class CargoStatusChangeDto
{
    // URL'den alınır (overposting'e karşı controller yazar)
    public int CargoId { get; set; }

    // Kullanıcının ekranda GÖRDÜĞÜ durum. Bu arada başka biri kargoyu ilerlettiyse
    // eski ekrana göre karar verilmesin: servis farkı görünce "sayfayı yenileyin" der.
    public CargoStatus ExpectedStatus { get; set; }

    [Display(Name = "Yeni durum")]
    public CargoStatus NewStatus { get; set; }

    // Sadece TM → TM aktarmada dolu (hedef transfer merkezi). Diğer geçişlerde TM sunucuda bulunur.
    [Display(Name = "Hedef transfer merkezi")]
    public int? TransferCenterId { get; set; }

    [StringLength(500, ErrorMessage = "{0} en fazla {1} karakter olabilir.")]
    [Display(Name = "Açıklama")]
    public string? Description { get; set; }
}
