using CargoTrack.DTO.Cargos;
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
                        new { label = "Kabul edilen", data = data.Select(d => d.AcceptedCount), backgroundColor = "#0d6efd" },
                        new { label = "Teslim edilen", data = data.Select(d => d.DeliveredCount), backgroundColor = "#198754" }
                    }
                },
                options = new
                {
                    maintainAspectRatio = false,
                    scales = new { y = new { beginAtZero = true, ticks = new { precision = 0 } } },   // kargo sayısı tam sayı
                    plugins = new { legend = new { position = "bottom" } }
                }
            });
        return View(model);
    }
}
