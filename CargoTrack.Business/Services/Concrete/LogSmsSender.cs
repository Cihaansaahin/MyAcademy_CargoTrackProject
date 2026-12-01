using CargoTrack.Business.Services.Abstract;
using Microsoft.Extensions.Logging;

namespace CargoTrack.Business.Services.Concrete;

// SMS SİMÜLASYONU: mesajı uygulama log'una yazar (VS → Output penceresi, "Show output from: ... ASP.NET Core Web Server").
// SADECE geliştirme/demo içindir: log'a teslim kodu düşer. Gerçek ortamda gerçek SMS sağlayıcısı kullanılmalı.
public sealed class LogSmsSender : ISmsSender
{
    private readonly ILogger<LogSmsSender> _logger;

    public LogSmsSender(ILogger<LogSmsSender> logger) => _logger = logger;

    public Task SendAsync(string phoneNumber, string message)
    {
        // Telefon maskeli (kişisel veri log'a tam yazılmaz): 05320000002 → 0532****002
        _logger.LogWarning("[SMS SİMÜLASYONU] {Phone} → {Message}", Mask(phoneNumber), message);
        return Task.CompletedTask;
    }

    private static string Mask(string phone)
        => phone.Length >= 7 ? $"{phone[..4]}****{phone[^3..]}" : "****";
}
