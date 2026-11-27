namespace CargoTrack.Business.Services.Abstract;

// "Şu an işlemi yapan kim?" sorusunun cevabı.
// Sözleşme Business'ta, uygulaması WebUI'da (HttpContext orada).
// Business böylece web'i hiç tanımadan kullanıcıyı öğrenir.
public interface ICurrentUserService
{
    // Giriş yapılmamışsa null
    int? UserId { get; }

    // Giriş yapan kullanıcının adı (bizde e-posta); AuditLog.UserName için
    string? UserName { get; }

    bool IsAuthenticated { get; }

    bool IsInRole(string role);

    // Personelin (Manager/Officer/Courier) şubesi; personel değilse null.
    // Şube bazlı veri filtrelemenin anahtarı.
    int? BranchId { get; }

    // Müşteri hesabıysa Customer.Id; değilse null. User paneli kendi kargolarını bununla görür.
    int? CustomerId { get; }
}
