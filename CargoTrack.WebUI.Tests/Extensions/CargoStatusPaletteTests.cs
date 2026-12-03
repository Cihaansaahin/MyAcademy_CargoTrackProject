using CargoTrack.Entity.Enums;
using CargoTrack.WebUI.Extensions;
using System.Text.RegularExpressions;

namespace CargoTrack.WebUI.Tests.Extensions;

// FAZ 15.4 — durum paleti bekçileri: enum'a yeni durum eklenip palete eklenmezse burada kırmızı yanar.
public class CargoStatusPaletteTests
{
    private static readonly Regex Hex = new("^#[0-9a-f]{6}$");

    public static TheoryData<CargoStatus> AllStatuses()
    {
        var data = new TheoryData<CargoStatus>();
        foreach (var status in Enum.GetValues<CargoStatus>())
            data.Add(status);
        return data;
    }

    [Theory]
    [MemberData(nameof(AllStatuses))]
    public void HerDurumunKendiStiliVar_NotrGriyeDusmez(CargoStatus status)
    {
        var style = CargoStatusPalette.For(status);

        Assert.NotSame(CargoStatusPalette.Neutral, style);
        Assert.Matches(Hex, style.Color);
        Assert.Matches(Hex, style.Light);
        Assert.Matches(Hex, style.Text);
        Assert.False(string.IsNullOrWhiteSpace(style.Icon));
    }

    [Fact]
    public void GrafikRenkleri_BirbirindenFarkli()
    {
        // Halka grafikte iki dilim aynı renkte olursa lejanttan ayırt edilemez
        var colors = Enum.GetValues<CargoStatus>().Select(CargoStatusPalette.Color).ToList();
        Assert.Equal(colors.Count, colors.Distinct().Count());
    }

    [Fact]
    public void BilinmeyenDurum_HataVermez_NotrGriDoner()
    {
        var style = CargoStatusPalette.For((CargoStatus)999);

        Assert.Same(CargoStatusPalette.Neutral, style);
        Assert.Equal("#74777e", CargoStatusPalette.Color((CargoStatus)999));
    }

    [Theory]
    [MemberData(nameof(AllStatuses))]
    public void TakipSayfasiIkonu_PaletleAyni(CargoStatus status)
    {
        Assert.Equal(CargoStatusPalette.Icon(status), TrackingDisplay.Icon(status));
    }

    [Theory]
    [InlineData(CargoStatus.Delivered, "#2e7d32")]
    [InlineData(CargoStatus.AtTransferCenter, "#fd8b00")]
    [InlineData(CargoStatus.DeliveryFailed, "#ba1a1a")]
    public void SablonunAnaRenkleri(CargoStatus status, string expected)
    {
        // Şablondaki teslim yeşili, transfer turuncusu, hata kırmızısı
        Assert.Equal(expected, CargoStatusPalette.Color(status));
    }
}
