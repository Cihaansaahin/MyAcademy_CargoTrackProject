using CargoTrack.DTO.MyCargos;
using CargoTrack.Entity.Enums;

namespace CargoTrack.WebUI.Extensions;

// Faz 12.2: müşteri panelinin GÖRÜNÜM kuralları (Bootstrap). İş kuralı değil, sunum → WebUI'da.
public static class MyCargoDisplay
{
    public static string RoleText(CargoPartyRole role) => role switch
    {
        CargoPartyRole.Sender => "Gönderdiğim",
        CargoPartyRole.Receiver => "Bana gelen",
        CargoPartyRole.Both => "Kendime",
        _ => "-"
    };

    public static string RoleBadgeClass(CargoPartyRole role) => role switch
    {
        CargoPartyRole.Sender => "text-bg-info",
        CargoPartyRole.Receiver => "text-bg-primary",
        _ => "text-bg-secondary"
    };

    public static string StatusBadgeClass(CargoStatus status) => status switch
    {
        CargoStatus.Delivered => "text-bg-success",
        CargoStatus.OutForDelivery => "text-bg-warning",
        CargoStatus.DeliveryFailed or CargoStatus.ReturnInProcess or CargoStatus.ReturnedToSender => "text-bg-danger",
        _ => "text-bg-secondary"
    };
}
