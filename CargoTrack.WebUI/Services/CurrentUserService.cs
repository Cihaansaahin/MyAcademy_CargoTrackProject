using CargoTrack.Business.Services.Abstract;
using System.Security.Claims;

namespace CargoTrack.WebUI.Services;

// ICurrentUserService'in WebUI'daki uygulaması: cookie'den gelen bilgiyi okur.
// Cookie (bileklik) her istekte çözülür ve HttpContext.User içine konur.
public class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    // HttpContext null olabilir (ör. istek dışı çalışan arka plan işi); o zaman "kimse yok"
    private ClaimsPrincipal? Principal => _httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated ?? false;

    public int? UserId
    {
        get
        {
            var value = Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(value, out var id) ? id : null;
        }
    }

    public string? UserName => Principal?.Identity?.Name;

    public bool IsInRole(string role) => Principal?.IsInRole(role) ?? false;
}
