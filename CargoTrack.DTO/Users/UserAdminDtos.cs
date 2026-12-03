using CargoTrack.Entity.Enums;
using System.ComponentModel.DataAnnotations;

namespace CargoTrack.DTO.Users;

// FAZ 14.5b — Admin "Kullanıcılar" ekranının modelleri.
// BEYAZ LİSTE: PasswordHash, SecurityStamp, ConcurrencyStamp, telefon vb. bu sınıflara HİÇ girmez.
// Ekranda gösterilmeyecek bir alan DTO'da yoksa, yanlışlıkla sayfaya/JSON'a basılması da mümkün değildir.

public enum UserStatusFilter
{
    [Display(Name = "Aktif")]
    Active = 1,
    [Display(Name = "Pasif")]
    Passive = 2,
    [Display(Name = "Kilitli")]
    Locked = 3
}

public class UserFilterDto
{
    public string? Search { get; set; }          // ad, soyad veya e-posta içerir
    public string? Role { get; set; }            // RoleNames'ten biri
    public UserStatusFilter? Status { get; set; }
    public int Page { get; set; } = 1;
}

// Hesabın bağlı olduğu iş kaydı: rol buradan gelir (personel → Manager, müşteri → User)
public enum UserLinkKind
{
    None = 0,
    Employee = 1,
    Customer = 2
}

public class UserSummaryDto
{
    public int Id { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public IReadOnlyList<string> Roles { get; set; } = [];

    public UserLinkKind LinkKind { get; init; }
    public int? EmployeeId { get; init; }
    public string? BranchName { get; init; }
    public EmployeePosition? Position { get; init; }
    public int? CustomerId { get; init; }

    public bool IsActive { get; init; }
    public bool IsLocked { get; init; }
    public DateTimeOffset? LockoutEnd { get; init; }
    public int AccessFailedCount { get; init; }

    public DateTime CreatedDate { get; init; }
    public DateTime? LastChangeDate { get; init; }   // bu hesapla ilgili son işlem kaydı (yoksa null)

    public bool IsSelf { get; set; }                 // ekrandaki kullanıcının kendisi mi (butonları gizlemek için; asıl kural serviste)
}

// Şifre sıfırlama formu. Şifre hiçbir yerde saklanmaz/loglanmaz; hata olursa forma GERİ BASILMAZ.
public class UserPasswordResetDto
{
    public int UserId { get; set; }

    [Required(ErrorMessage = "Yeni şifre zorunludur.")]
    [DataType(DataType.Password)]
    [Display(Name = "Yeni şifre")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Şifre tekrarı zorunludur.")]
    [DataType(DataType.Password)]
    [Compare(nameof(NewPassword), ErrorMessage = "Şifreler eşleşmiyor.")]
    [Display(Name = "Yeni şifre (tekrar)")]
    public string ConfirmPassword { get; set; } = string.Empty;
}
