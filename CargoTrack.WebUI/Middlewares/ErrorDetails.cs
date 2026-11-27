namespace CargoTrack.WebUI.Middlewares;

// Middleware'in yakaladığı hatanın, hata sayfasına taşınan özeti
public record ErrorDetails(int StatusCode, string Message, string TraceId);
