using CargoTrack.DTO.Cargos;
using CargoTrack.Entity.Enums;
using CargoTrack.WebUI.Extensions;
using Microsoft.AspNetCore.Mvc;

namespace CargoTrack.WebUI.Areas.Admin.ViewComponents;

// Faz 13.1: Durum dağılımı (doughnut). Veriyi KENDİSİ çekmez, parametreyle alır:
// dashboard sorgusu zaten yapıldı, grafik sadece gösterir. View: Areas/Admin/Views/Shared/Components/StatusDistributionChart/Default.cshtml
public class StatusDistributionChartViewComponent : ViewComponent
{
    // Bootstrap renk paleti, durumun anlamına göre: yolda = mavi tonları, sorun = kırmızı/turuncu, bitti = yeşil/gri
    private static readonly Dictionary<CargoStatus, string> Colors = new()
    {
        [CargoStatus.Created] = "#6c757d",
        [CargoStatus.AtOriginBranch] = "#0dcaf0",
        [CargoStatus.AtTransferCenter] = "#6610f2",
        [CargoStatus.AtDestinationBranch] = "#0d6efd",
        [CargoStatus.OutForDelivery] = "#ffc107",
        [CargoStatus.Delivered] = "#198754",
        [CargoStatus.DeliveryFailed] = "#dc3545",
        [CargoStatus.ReturnInProcess] = "#fd7e14",
        [CargoStatus.ReturnedToSender] = "#adb5bd"
    };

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
                            backgroundColor = data.Select(x => Colors.GetValueOrDefault(x.Status, "#6c757d"))
                        }
                    }
                },
                options = new
                {
                    maintainAspectRatio = false,
                    plugins = new { legend = new { position = "right" } }
                }
            });
        return View(model);
    }
}
