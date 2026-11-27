using CargoTrack.Entity.Enums;
using System.ComponentModel.DataAnnotations;

namespace CargoTrack.DTO.Employees;

public class EmployeeListDto
{
    public int Id { get; init; }
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public string Phone { get; init; } = string.Empty;
    public EmployeePosition Position { get; init; }
    public string BranchCode { get; init; } = string.Empty;
    public string BranchName { get; init; } = string.Empty;

    // Giriş hesabı (AppUser) bilgisi: hesabı olmayan personel de olabilir (ör. sadece kayıtta tutulan kurye)
    public bool HasAccount { get; init; }
    public string? AccountEmail { get; init; }
    public bool AccountIsActive { get; init; }
}

// Uzunluklar EmployeeConfiguration ile aynı
public class EmployeeFormDto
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

    [Required(ErrorMessage = "Görev seçiniz.")] // açık yazıldı: yoksa MVC İngilizce "field is required" ekler
    [Range(1, int.MaxValue, ErrorMessage = "Görev seçiniz.")]
    [Display(Name = "Görev")]
    public EmployeePosition Position { get; set; }

    [Required(ErrorMessage = "Şube seçiniz.")] // açık yazıldı: yoksa MVC İngilizce "field is required" ekler
    [Range(1, int.MaxValue, ErrorMessage = "Şube seçiniz.")]
    [Display(Name = "Şube")]
    public int BranchId { get; set; }
}

// Personele giriş hesabı açma formu. Rol alanı YOK: rolü sunucu verir (overposting / yetki yükseltme koruması)
public class EmployeeAccountDto
{
    public int EmployeeId { get; set; }

    [Required(ErrorMessage = "E-posta zorunludur.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girin.")]
    [Display(Name = "Giriş E-postası")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Şifre zorunludur.")]
    [DataType(DataType.Password)]
    [Display(Name = "Geçici Şifre")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Şifre tekrarı zorunludur.")]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Şifreler eşleşmiyor.")]
    [Display(Name = "Şifre (tekrar)")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
