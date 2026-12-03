using CargoTrack.Entity.Enums;

namespace CargoTrack.WebUI.Extensions;

// FAZ 15.4 — KARGO DURUMLARININ RENK/İKON KAYNAĞI, TEK YER.
//
// Önceden aynı bilgi üç yere dağılmıştı: takip sayfasındaki rozetler (TrackingDisplay), müşteri panelindeki rozetler
// (MyCargoDisplay) ve dashboard grafiği (StatusDistributionChart'ta Bootstrap renkleriyle ayrı bir sözlük).
// "Transfer merkezinde" takipte turuncu, grafikte mor görünüyordu. Artık hepsi buradan okur.
// Faz 15.5: rozetler <status-badge> TagHelper'ı ile; renkleri wwwroot/css/status.css'teki .s-* sınıflarında
// (inline style değil). O dosyadaki renklerin buradakilerle aynı olduğunu StatusCssTests korur.
//
// Renk aileleri case şablonundan (index.html, cargo details.html):
//   yolda / şubede → lacivert-mavi tonları   transfer → turuncu   teslim → yeşil   sorun / iade → kırmızı tonları
// Her durumun üç rengi var:
//   Color  → grafikte dilim/çizgi rengi, kartta vurgu (beyaz zeminde görünür, birbirinden ayırt edilir)
//   Light  → rozet zemini (açık ton)
//   Text   → rozet yazısı; Light üstünde ≥ 4.5:1 kontrast (WCAG AA). Şablondaki turuncu #e65100 açık
//            turuncu zeminde 3.5:1 kaldığı için yazıda bir ton koyusu (#8a3c00, 7:1) kullanılıyor.
public sealed record CargoStatusStyle(string Color, string Light, string Text, string Icon);

public static class CargoStatusPalette
{
    // Enum'a yeni bir durum eklenip buraya eklenmeyi unutulursa: hata değil, nötr gri (test bunu da yakalar)
    public static readonly CargoStatusStyle Neutral = new("#74777e", "#eceef4", "#43474e", "help");

    private static readonly IReadOnlyDictionary<CargoStatus, CargoStatusStyle> Styles = new Dictionary<CargoStatus, CargoStatusStyle>
    {
        [CargoStatus.Created]             = new("#74777e", "#eceef4", "#43474e", "inventory_2"),
        [CargoStatus.AtOriginBranch]      = new("#8fa6c7", "#dce9ff", "#001e3c", "store"),
        [CargoStatus.AtTransferCenter]    = new("#fd8b00", "#fff3e0", "#8a3c00", "swap_horiz"),
        [CargoStatus.AtDestinationBranch] = new("#486081", "#dce9ff", "#001e3c", "warehouse"),
        [CargoStatus.OutForDelivery]      = new("#001e3c", "#dce9ff", "#001e3c", "local_shipping"),
        [CargoStatus.Delivered]           = new("#2e7d32", "#e8f5e9", "#1b5e20", "check_circle"),
        [CargoStatus.DeliveryFailed]      = new("#ba1a1a", "#ffdad6", "#93000a", "error"),
        [CargoStatus.ReturnInProcess]     = new("#e57373", "#ffdad6", "#93000a", "undo"),
        [CargoStatus.ReturnedToSender]    = new("#c4c6ce", "#eceef4", "#43474e", "assignment_return")
    };

    public static CargoStatusStyle For(CargoStatus status)
        => Styles.TryGetValue(status, out var style) ? style : Neutral;

    public static string Color(CargoStatus status) => For(status).Color;

    public static string Icon(CargoStatus status) => For(status).Icon;

    // CSS sınıfı: AtTransferCenter → "s-at-transfer-center" (status.css'te renkleri). Bilinmeyen değer → "s-neutral"
    public static string CssClass(CargoStatus status)
        => Styles.ContainsKey(status) ? "s-" + ToKebab(status.ToString()) : "s-neutral";

    private static string ToKebab(string name)
    {
        var sb = new System.Text.StringBuilder(name.Length + 4);
        for (var i = 0; i < name.Length; i++)
        {
            if (char.IsUpper(name[i]) && i > 0) sb.Append('-');
            sb.Append(char.ToLowerInvariant(name[i]));
        }
        return sb.ToString();
    }
}
