using CargoTrack.DTO.Tracking;

namespace CargoTrack.WebUI.Models;

public class PublicTrackingViewModel
{
    // Kullanıcının yazdığı (forma geri basılır)
    public string? Query { get; set; }

    public PublicTrackingDto? Result { get; set; }

    // Biçimi bozuk ya da kayıtlı değil → TEK mesaj (hangisi olduğu söylenmez)
    public bool NotFound { get; set; }
}
