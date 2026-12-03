using CargoTrack.Entity.Enums;

namespace CargoTrack.WebUI.Extensions;

// Faz 13.3: İşlem Kayıtları ekranının görüntü yardımcıları. EntityName DB'de kod adıyla durur (nameof(Cargo));
// ekranda Türkçe adı ve — Admin'de karşılığı olan bir ekran varsa — o kayda giden link gösterilir.
public static class AuditLogDisplay
{
    private static readonly Dictionary<string, (string Name, string? Controller, string? Action)> Entities = new()
    {
        ["Cargo"] = ("Kargo", "Cargo", "Detail"),
        ["Branch"] = ("Şube", "Branch", "Edit"),
        ["Customer"] = ("Müşteri", "Customer", "Details"),
        ["Employee"] = ("Personel", "Employee", "Edit"),
        ["TransferCenter"] = ("Transfer merkezi", "TransferCenter", "Edit"),
        ["AppUser"] = ("Kullanıcı", "User", "Detail"),                 // Faz 14.5b
        ["CargoPrice"] = ("Tarife satırı", "PriceRule", "EditPrice"),   // Faz 14.5a
        ["ExtraServiceFee"] = ("Ek hizmet ücreti", "PriceRule", "EditFee")
    };

    // Bilinmeyen tür → kod adı olduğu gibi
    public static string EntityDisplayName(string entityName)
        => Entities.TryGetValue(entityName, out var e) ? e.Name : entityName;

    // Admin'de karşılığı olan ekran (controller, action); yoksa null → link verilmez
    public static (string Controller, string Action)? EntityRoute(string entityName)
        => Entities.TryGetValue(entityName, out var e) && e.Controller is not null && e.Action is not null
            ? (e.Controller, e.Action)
            : null;

    // Log enum'ları ADIYLA yazar ("ReturnInProcess": sayı değişse de anlamı kaybolmasın). Ekranda Türkçe adı da
    // gösterilir. Sadece bilinen alanlar ve isim biçimindeki değerler (sayı metni "3" enum'a çevrilmez).
    public static string? FriendlyValue(string field, string? value)
    {
        if (string.IsNullOrEmpty(value) || char.IsDigit(value[0]) || value[0] == '-')
            return null;

        if (field.EndsWith("Status", StringComparison.Ordinal) && Enum.TryParse<CargoStatus>(value, out var status))
            return status.GetDisplayName();
        if (field == "Reason" && Enum.TryParse<DeliveryFailureReason>(value, out var reason))
            return reason.GetDisplayName();
        if (field == "DeliveryType" && Enum.TryParse<DeliveryType>(value, out var deliveryType))
            return deliveryType.GetDisplayName();
        return null;
    }
}
