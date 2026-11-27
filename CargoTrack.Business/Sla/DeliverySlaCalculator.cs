using CargoTrack.Entity.Enums;

namespace CargoTrack.Business.Sla;

// SLA (Service Level Agreement) = müşteriye verilen teslim süresi sözü.
// SAF FONKSİYON: "şimdi" dışarıdan parametre olarak gelir, içeride DateTime.Now YOK.
// Yoksa "Cuma 18:00'de oluşan kargo" testini yazmak için Cuma akşamını beklemek gerekirdi.
public static class DeliverySlaCalculator
{
    // Bu saatten sonra kabul edilen kargo ertesi iş günü kabul edilmiş sayılır (araç o gün çıkmıştır).
    public static readonly TimeSpan CutoffTime = new(17, 0, 0);

    // Kabul gününden sonra kaç İŞ GÜNÜ içinde teslim edilir.
    // Kodda sabit tablo: bu bir iş kararı; ileride değişirse Admin ekranı + DB tablosuna taşınır.
    public static int GetBusinessDays(DistanceZone zone, DeliveryType deliveryType) => (deliveryType, zone) switch
    {
        (DeliveryType.Standard, DistanceZone.SameCity) => 1,
        (DeliveryType.Standard, DistanceZone.SameRegion) => 2,
        (DeliveryType.Standard, DistanceZone.DifferentRegion) => 3,
        (DeliveryType.Express, DistanceZone.SameCity) => 1,
        (DeliveryType.Express, DistanceZone.SameRegion) => 1,
        (DeliveryType.Express, DistanceZone.DifferentRegion) => 2,
        // Yeni enum değeri eklenip burası unutulursa sessizce "0 gün" demek yerine patla
        _ => throw new ArgumentOutOfRangeException(nameof(zone), $"SLA tanımı yok: {deliveryType}/{zone}")
    };

    // Dönen değer SADECE TARİH (saat 00:00) = "o günün sonuna kadar teslim".
    // Gecikme kuralı buna göre: EstimatedDeliveryDate < BUGÜN && teslim/iade edilmemiş.
    // (Saatiyle "< şimdi" deseydik, teslim günü sabah 00:01'de kargo "gecikmiş" görünürdü.)
    public static DateTime CalculateEstimatedDeliveryDate(DateTime createdAt, DistanceZone zone, DeliveryType deliveryType)
    {
        var day = GetAcceptanceDay(createdAt);

        for (var remaining = GetBusinessDays(zone, deliveryType); remaining > 0; remaining--)
            day = NextBusinessDay(day);

        return day;
    }

    // Kargonun "işleme alındığı" iş günü: iş günü + kesim saatinden önce → bugün; değilse sonraki iş günü.
    public static DateTime GetAcceptanceDay(DateTime createdAt)
    {
        var today = createdAt.Date;
        return IsBusinessDay(today) && createdAt.TimeOfDay < CutoffTime
            ? today
            : NextBusinessDay(today);
    }

    // Resmi tatiller şimdilik yok (bilinçli eksik): eklenecekse tek yer burası.
    public static bool IsBusinessDay(DateTime date)
        => date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);

    private static DateTime NextBusinessDay(DateTime date)
    {
        do { date = date.AddDays(1); } while (!IsBusinessDay(date));
        return date;
    }
}
