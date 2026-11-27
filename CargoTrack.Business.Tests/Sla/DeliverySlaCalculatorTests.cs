using CargoTrack.Business.Sla;
using CargoTrack.Entity.Enums;

namespace CargoTrack.Business.Tests.Sla;

// Ocak 2026: 5 Pzt, 6 Sal, 7 Çar, 8 Per, 9 Cum, 10 Cmt, 11 Paz, 12 Pzt, 13 Sal
public class DeliverySlaCalculatorTests
{
    [Fact]
    public void TakvimVarsayimi_5Ocak2026Pazartesi()
        => Assert.Equal(DayOfWeek.Monday, new DateTime(2026, 1, 5).DayOfWeek);

    [Theory]
    // oluşturma zamanı,   bölge,                       tip,                   beklenen tarih
    [InlineData("2026-01-05 10:00", DistanceZone.DifferentRegion, DeliveryType.Standard, "2026-01-08")] // Pzt + 3 iş günü = Per
    [InlineData("2026-01-05 16:59", DistanceZone.SameCity, DeliveryType.Standard, "2026-01-06")]        // kesimden önce
    [InlineData("2026-01-05 17:00", DistanceZone.SameCity, DeliveryType.Standard, "2026-01-07")]        // kesim saati = ertesi gün kabul
    [InlineData("2026-01-08 10:00", DistanceZone.DifferentRegion, DeliveryType.Standard, "2026-01-13")] // Per → Cum, (hafta sonu), Pzt, Sal
    [InlineData("2026-01-09 18:00", DistanceZone.SameCity, DeliveryType.Standard, "2026-01-13")]        // Cuma akşamı → Pzt kabul → Sal
    [InlineData("2026-01-10 10:00", DistanceZone.SameRegion, DeliveryType.Express, "2026-01-13")]       // Cumartesi → Pzt kabul → Sal
    [InlineData("2026-01-05 10:00", DistanceZone.DifferentRegion, DeliveryType.Express, "2026-01-07")]  // ekspres daha hızlı
    public void CalculateEstimatedDeliveryDate_IsGunuVeKesimSaati(
        string createdAt, DistanceZone zone, DeliveryType type, string expected)
    {
        var result = DeliverySlaCalculator.CalculateEstimatedDeliveryDate(DateTime.Parse(createdAt), zone, type);

        Assert.Equal(DateTime.Parse(expected), result);
        Assert.Equal(TimeSpan.Zero, result.TimeOfDay);   // sadece tarih: "o günün sonuna kadar"
    }

    [Fact]
    public void CalculateEstimatedDeliveryDate_SonucAsla_HaftaSonuOlmaz()
    {
        var start = new DateTime(2026, 1, 5, 9, 0, 0);
        for (var hour = 0; hour < 24 * 14; hour += 5)
        foreach (var zone in Enum.GetValues<DistanceZone>())
        foreach (var type in Enum.GetValues<DeliveryType>())
        {
            var result = DeliverySlaCalculator.CalculateEstimatedDeliveryDate(start.AddHours(hour), zone, type);
            Assert.True(DeliverySlaCalculator.IsBusinessDay(result));
        }
    }

    [Fact]
    public void GetBusinessDays_TanimsizKombinasyon_SessizKalmaz()
        => Assert.Throws<ArgumentOutOfRangeException>(() =>
            DeliverySlaCalculator.GetBusinessDays((DistanceZone)99, DeliveryType.Standard));
}
