namespace CargoTrack.WebUI.Models;

// FAZ 15.4 — Genel Bakış sayfalarındaki istatistik kartı (Views/Shared/_StatCard.cshtml).
// Üç dashboard'da 16 kart aynı iskeleti tekrar ediyordu; görünüm tek yerde, sayılar/metinler/linkler view'da.
public enum StatTone
{
    Neutral,   // gri: sadece bilgi
    Primary,   // lacivert: ana sayılar
    Info,      // mavi: yolda olanlar
    Success,   // yeşil: tamamlanan
    Warning,   // turuncu: dikkat (dağıtımda)
    Danger     // kırmızı: sorun / gecikme
}

public sealed record StatCardViewModel(
    string Label,
    string Value,
    string Icon,               // Material Symbols adı
    StatTone Tone = StatTone.Primary,
    string? Hint = null,
    string? Href = null)       // null → tıklanamaz kart (div), değilse link (a)
{
    public string ToneClass => "stat-tone-" + Tone.ToString().ToLowerInvariant();
}
