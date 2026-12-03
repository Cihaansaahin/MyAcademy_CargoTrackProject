using CargoTrack.DTO.Cargos;
using CargoTrack.Entity.Enums;
using CargoTrack.WebUI.Extensions;
using Microsoft.AspNetCore.Mvc;

namespace CargoTrack.WebUI.Areas.Admin.ViewComponents;

// Faz 13.1: Durum dağılımı (doughnut). Veriyi KENDİSİ çekmez, parametreyle alır:
// dashboard sorgusu zaten yapıldı, grafik sadece gösterir. View: Areas/Admin/Views/Shared/Components/StatusDistributionChart/Default.cshtml
public class StatusDistributionChartViewComponent : ViewComponent
{
    public IViewComponentResult Invoke(IReadOnlyList<StatusCountDto> data)
    {
        var model = ChartViewModel.Create(
            "status-chart",
            data.Count == 0,
            new
            {
                type = "doughnut",
                data = new
                {
                    labels = data.Select(x => x.Status.GetDisplayName()),
                    datasets = new[]
                    {
                        new
                        {
                            label = "Kargo",
                            data = data.Select(x => x.Count),
                            // Faz 15.4: renkler ortak paletten (takip rozetleriyle aynı aile); beyaz kenar dilimleri ayırır
                            backgroundColor = data.Select(x => CargoStatusPalette.Color(x.Status)),
                            borderColor = "#ffffff",
                            borderWidth = 2,
                            hoverOffset = 6
                        }
                    }
                },
                options = new
                {
                    maintainAspectRatio = false,
                    cutout = "62%",
                    plugins = new
                    {
                        // Lejant altta, yuvarlak işaretli: dar ekranda grafiği sıkıştırmaz
                        legend = new { position = "bottom", labels = new { usePointStyle = true, pointStyle = "circle", padding = 14 } },
                        // wwwroot/js/dashboard-charts.js'teki küçük eklenti: halkanın ortasına toplam + bu etiket
                        centerTotal = new { label = "kargo" }
                    }
                }
            });
        return View(model);
    }
}
