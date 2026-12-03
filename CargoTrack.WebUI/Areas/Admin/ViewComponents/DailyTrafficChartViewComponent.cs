using CargoTrack.DTO.Cargos;
using CargoTrack.Entity.Enums;
using CargoTrack.WebUI.Extensions;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;

namespace CargoTrack.WebUI.Areas.Admin.ViewComponents;

// Faz 13.1: Son 7 günün trafiği (bar, iki seri: kabul + teslim). Veri parametreyle gelir (DB'ye gitmez).
// View: Areas/Admin/Views/Shared/Components/DailyTrafficChart/Default.cshtml
public class DailyTrafficChartViewComponent : ViewComponent
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    public IViewComponentResult Invoke(IReadOnlyList<DailyTrafficDto> data)
    {
        var model = ChartViewModel.Create(
            "traffic-chart",
            data.Count == 0,
            new
            {
                type = "bar",
                data = new
                {
                    // "03.12 Per": kısa Türkçe tarih + gün adı (hafta sonu düşüşü göze çarpsın)
                    labels = data.Select(d => d.Date.ToString("dd.MM ddd", Tr)),
                    datasets = new object[]
                    {
                        // Faz 15.4: şablon renkleri — kabul lacivert (ana renk), teslim yeşil (paletteki "Teslim edildi")
                        new { label = "Kabul edilen", data = data.Select(d => d.AcceptedCount), backgroundColor = "#001e3c", borderRadius = 6, maxBarThickness = 28 },
                        new { label = "Teslim edilen", data = data.Select(d => d.DeliveredCount), backgroundColor = CargoStatusPalette.Color(CargoStatus.Delivered), borderRadius = 6, maxBarThickness = 28 }
                    }
                },
                options = new
                {
                    maintainAspectRatio = false,
                    scales = new
                    {
                        x = new { grid = new { display = false } },
                        y = new { beginAtZero = true, ticks = new { precision = 0 }, grid = new { color = "#e1e6f0" }, border = new { display = false } }   // kargo sayısı tam sayı
                    },
                    plugins = new { legend = new { position = "bottom", labels = new { usePointStyle = true, pointStyle = "circle", padding = 14 } } }
                }
            });
        return View(model);
    }
}
