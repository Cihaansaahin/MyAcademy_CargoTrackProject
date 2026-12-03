using System.Text.Json;

namespace CargoTrack.WebUI.Areas.Admin.ViewComponents;

// İki grafik bileşeninin ortak view modeli. Chart.js config'i C#'ta JSON'a çevrilir, view'da canvas'ın
// data-chart özniteliğine STRING olarak yazılır → Razor HTML-encode eder (" → &quot;), etiket metni
// HTML/JS'e sızamaz. Grafiği çizen tek script dashboard sayfasında (Chart.js yüklendikten sonra).
public class ChartViewModel
{
    public string CanvasId { get; private init; } = string.Empty;
    public bool IsEmpty { get; private init; }
    public string ConfigJson { get; private init; } = "{}";

    public static ChartViewModel Create(string canvasId, bool isEmpty, object config) => new()
    {
        CanvasId = canvasId,
        IsEmpty = isEmpty,
        ConfigJson = JsonSerializer.Serialize(config)
    };
}
