namespace CargoTrack.WebUI.Models;

public class ErrorViewModel
{
    public int StatusCode { get; set; } = 500;

    public string Message { get; set; } = "Beklenmeyen bir hata oluştu. Lütfen daha sonra tekrar deneyin.";

    public string? RequestId { get; set; }

    public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
}
