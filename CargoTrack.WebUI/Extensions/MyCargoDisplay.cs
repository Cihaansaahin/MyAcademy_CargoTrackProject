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

    // Faz 15.5: yön etiketi panel.css'teki .chip tonlarıyla (durum rengi ise <status-badge> TagHelper'ında, burada değil)
    public static string RoleBadgeClass(CargoPartyRole role) => role switch
    {
        CargoPartyRole.Sender => "chip chip-info",
        CargoPartyRole.Receiver => "chip chip-primary",
        _ => "chip chip-muted"
    };
}
