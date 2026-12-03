using CargoTrack.Entity.Enums;

namespace CargoTrack.Business.Pricing;

// FAZ 14.5a — Admin'in tarife düzenlerken uyması gereken kurallar. SAF: DB yok → birim testli.
public static class PriceRules
{
    // Makul üst sınırlar: elle yanlışlıkla bir sıfır fazla yazılırsa (1500 yerine 15000) kayıt reddedilsin.
    // Bugünkü en pahalı tarife satırı 675 TL, en pahalı ek hizmet 25 TL; sınırlar bunun çok üstünde.
    public const decimal MaxPrice = 100_000m;
    public const decimal MaxFee = 10_000m;

    // Para 2 ondalık: DB kolonu decimal(18,2). 12,345 yazılırsa SQL sessizce yuvarlar → baştan reddedilir.
    public static bool HasAtMostTwoDecimals(decimal value) => decimal.Round(value, 2) == value;

    // EKSPRES ≥ STANDART (aynı bölge + aynı ağırlık bandı).
    // İki yönden de korunur: ekspres standardın altına indirilemez, standart ekspresin üstüne çıkarılamaz.
    // Aksi halde "hızlı gönderi daha ucuz" gibi anlamsız bir tarife oluşur.
    // counterpartPrice: aynı bölge + bandın DİĞER teslimat tipindeki aktif fiyatı (yoksa null → kural uygulanmaz).
    // Dönüş: hata mesajı ya da null (kural sağlanıyor).
    public static string? CheckExpressNotCheaper(DeliveryType deliveryType, decimal newPrice, decimal? counterpartPrice)
    {
        if (counterpartPrice is not decimal other)
            return null;

        return deliveryType switch
        {
            DeliveryType.Express when newPrice < other =>
                $"Ekspres fiyat, aynı bölge ve ağırlık bandının standart fiyatından ({other:0.00} TL) düşük olamaz.",
            DeliveryType.Standard when newPrice > other =>
                $"Standart fiyat, aynı bölge ve ağırlık bandının ekspres fiyatından ({other:0.00} TL) yüksek olamaz.",
            _ => null
        };
    }
}
