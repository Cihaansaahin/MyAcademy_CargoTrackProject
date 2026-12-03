using CargoTrack.Entity.Enums;
using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace CargoTrack.Business.Pricing;

// İşlem kaydı açıklaması için insan diliyle tarife satırı: "Bölge içi / Ekspres / 2–5 kg". Saf → birim testli.
public static class PriceRuleText
{
    public static string Describe(DistanceZone zone, DeliveryType deliveryType, decimal minWeight, decimal maxWeight)
        => $"{DisplayName(zone)} / {DisplayName(deliveryType)} / {minWeight:0.##}–{maxWeight:0.##} kg";

    public static string ServiceName(ExtraService service) => DisplayName(service);

    private static string DisplayName(Enum value)
        => value.GetType().GetMember(value.ToString()).FirstOrDefault()?
               .GetCustomAttribute<DisplayAttribute>()?.GetName()
           ?? value.ToString();
}
