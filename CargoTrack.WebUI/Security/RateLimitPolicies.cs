namespace CargoTrack.WebUI.Security;

// İstek sınırı politika adları tek yerde: Program.cs'teki tanım ile [EnableRateLimiting] aynı sabiti kullanır,
// "public-tracking" / "publc-tracking" gibi bir yazım hatası sessizce "politika yok" demesin.
public static class RateLimitPolicies
{
    // Herkese açık kargo takibi (Faz 11): IP başına dakikada 20
    public const string PublicTracking = "public-tracking";

    // Giriş formu gönderimi (Faz 14.2b): IP başına dakikada 10
    public const string Login = "login";
}
