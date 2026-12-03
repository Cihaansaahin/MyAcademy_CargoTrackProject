using CargoTrack.Entity.Enums;
using System.Globalization;

namespace CargoTrack.WebUI.Extensions;

// Herkese açık takip sayfalarının GÖRÜNÜM kuralları (ikon, renk, ilerleme, tarih biçimi).
// İş kuralı değil, sadece sunum → WebUI'da. Durum → görünüm eşlemesi tek yerde (iki view de kullanır).
public static class TrackingDisplay
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    // Material Symbols ikon adı. Faz 15.4: tek kaynak CargoStatusPalette (grafik ve kartlarla aynı ikon)
    public static string Icon(CargoStatus status) => CargoStatusPalette.Icon(status);

    // Durum rozeti: Faz 15.5'ten beri <status-badge> TagHelper'ı (renkler status.css'te, panelle ortak)

    // "Gönderi kabul → teslimat" çubuğu (%). Normal akış için; iade durumlarında çubuk gösterilmez.
    public static int Progress(CargoStatus status) => status switch
    {
        CargoStatus.Created => 10,
        CargoStatus.AtOriginBranch => 25,
        CargoStatus.AtTransferCenter => 50,
        CargoStatus.AtDestinationBranch => 70,
        CargoStatus.OutForDelivery or CargoStatus.DeliveryFailed => 85,
        CargoStatus.Delivered => 100,
        _ => 0
    };

    public static bool IsReturn(CargoStatus status)
        => status is CargoStatus.ReturnInProcess or CargoStatus.ReturnedToSender;

    // "18 Ağustos 2026" — sunucunun kültürü ne olursa olsun Türkçe
    public static string LongDate(DateTime date) => date.ToString("d MMMM yyyy", Turkish);

    // "18 Ağu, 09:42"
    public static string ShortDateTime(DateTime date) => date.ToString("d MMM, HH:mm", Turkish);
}
