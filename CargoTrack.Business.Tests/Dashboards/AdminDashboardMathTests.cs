using CargoTrack.Business.Dashboards;

namespace CargoTrack.Business.Tests.Dashboards;

// Faz 13.1: Admin Genel Bakış'ın saf hesapları (teslimat oranı, 7 günlük trafik doldurma)
public class AdminDashboardMathTests
{
    private static readonly DateTime Today = new(2026, 12, 3);

    private static KeyValuePair<DateTime, int> Row(DateTime day, int count) => KeyValuePair.Create(day, count);

    [Theory]
    [InlineData(7, 1, 0.875)]
    [InlineData(5, 0, 1)]
    [InlineData(0, 3, 0)]       // hepsi iade → %0 (null DEĞİL: sonuçlanmış kargo var)
    [InlineData(2, 1, 0.6667)]  // 4 basamağa yuvarlanır
    public void TeslimatOrani_TeslimBoluSonuclanan(int delivered, int returned, double expected)
        => Assert.Equal((decimal)expected, AdminDashboardMath.DeliveryRate(delivered, returned));

    [Fact]
    public void TeslimatOrani_SonuclanmisKargoYoksa_Null()
        => Assert.Null(AdminDashboardMath.DeliveryRate(0, 0));

    [Fact]
    public void YediGun_BugunDahil_EskidenYeniye()
    {
        var days = AdminDashboardMath.BuildDailyTraffic(Today, [], []);

        Assert.Equal(7, days.Count);
        Assert.Equal(new DateTime(2026, 11, 27), days[0].Date);
        Assert.Equal(Today, days[^1].Date);
        Assert.All(days, d => { Assert.Equal(0, d.AcceptedCount); Assert.Equal(0, d.DeliveredCount); });
    }

    [Fact]
    public void YediGun_HareketsizGunler0IleDolar_VeriDogruGuneYazilir()
    {
        var days = AdminDashboardMath.BuildDailyTraffic(
            Today,
            accepted: [Row(Today, 4), Row(Today.AddDays(-6), 2)],
            delivered: [Row(Today.AddDays(-3), 5)]);

        Assert.Equal(2, days[0].AcceptedCount);
        Assert.Equal(4, days[6].AcceptedCount);
        Assert.Equal(5, days[3].DeliveredCount);
        Assert.Equal(0, days[3].AcceptedCount);
        Assert.Equal(0, days[1].AcceptedCount + days[1].DeliveredCount);
    }

    [Fact]
    public void YediGun_AralikDisiTarihlerYokSayilir_SaatKismiOnemsiz()
    {
        var days = AdminDashboardMath.BuildDailyTraffic(
            Today.AddHours(15),   // "bugün" saatli gelse de gün bazında çalışır
            accepted: [Row(Today.AddDays(-7), 9), Row(Today.AddDays(1), 9), Row(Today.AddHours(10), 3)],
            delivered: []);

        Assert.Equal(Today, days[^1].Date);
        Assert.Equal(3, days.Sum(d => d.AcceptedCount));
        Assert.Equal(3, days[^1].AcceptedCount);
    }
}
