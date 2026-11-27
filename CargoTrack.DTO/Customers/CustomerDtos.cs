using System.ComponentModel.DataAnnotations;

namespace CargoTrack.DTO.Customers;

// Müşteri ekranlarının DTO'ları tek dosyada: hepsi küçük ve birlikte değişiyor.

public class CustomerListDto
{
    public int Id { get; init; }
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public string Phone { get; init; } = string.Empty;
    public string? Email { get; init; }
    public bool HasAccount { get; init; }   // AppUserId != null → siteye kayıtlı (Register ile geldi)
    public int AddressCount { get; init; }
}

public class CustomerDetailDto
{
    public int Id { get; init; }
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public string Phone { get; init; } = string.Empty;
    public string? Email { get; init; }
    public bool HasAccount { get; init; }
    public DateTime CreatedDate { get; init; }
    public List<AddressDto> Addresses { get; init; } = [];
}

public class AddressDto
{
    public int Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string CityName { get; init; } = string.Empty;
    public string District { get; init; } = string.Empty;
    public string AddressLine { get; init; } = string.Empty;
    public string? PostalCode { get; init; }
}

// Uzunluklar CustomerConfiguration ile aynı
public class CustomerFormDto
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Ad zorunludur.")]
    [StringLength(50, ErrorMessage = "Ad en fazla {1} karakter olabilir.")]
    [Display(Name = "Ad")]
    public string FirstName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Soyad zorunludur.")]
    [StringLength(50, ErrorMessage = "Soyad en fazla {1} karakter olabilir.")]
    [Display(Name = "Soyad")]
    public string LastName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Telefon zorunludur.")]
    [StringLength(20, ErrorMessage = "Telefon en fazla {1} karakter olabilir.")]
    [Display(Name = "Cep Telefonu")]
    public string Phone { get; set; } = string.Empty;

    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girin.")]
    [StringLength(256, ErrorMessage = "E-posta en fazla {1} karakter olabilir.")]
    [Display(Name = "E-posta (opsiyonel)")]
    public string? Email { get; set; }
}

// Uzunluklar AddressConfiguration ile aynı
public class AddressFormDto
{
    public int CustomerId { get; set; }

    [Required(ErrorMessage = "Adres başlığı zorunludur.")]
    [StringLength(50, ErrorMessage = "Başlık en fazla {1} karakter olabilir.")]
    [Display(Name = "Başlık (Ev, İş...)")]
    public string Title { get; set; } = string.Empty;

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
    [Display(Name = "Açık Adres")]
    public string AddressLine { get; set; } = string.Empty;

    [StringLength(10, ErrorMessage = "Posta kodu en fazla {1} karakter olabilir.")]
    [Display(Name = "Posta Kodu")]
    public string? PostalCode { get; set; }
}
