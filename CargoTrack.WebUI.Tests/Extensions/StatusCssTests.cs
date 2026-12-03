using CargoTrack.Entity.Enums;
using CargoTrack.WebUI.Extensions;
using System.Text.RegularExpressions;

namespace CargoTrack.WebUI.Tests.Extensions;

// FAZ 15.5 — status.css ile CargoStatusPalette aynı renkleri mi söylüyor?
// Rozet renkleri (inline style yerine) CSS sınıflarında; C#'ta bir renk değişip CSS unutulursa burada kırmızı yanar.
public class StatusCssTests
{
    private static readonly string Css = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", "status.css"));

    public static TheoryData<CargoStatus> AllStatuses()
    {
        var data = new TheoryData<CargoStatus>();
        foreach (var status in Enum.GetValues<CargoStatus>())
            data.Add(status);
        return data;
    }

    // ".s-delivered { --status-color: #2e7d32; --status-light: #e8f5e9; --status-text: #1b5e20; }" satırını okur
    private static (string Color, string Light, string Text)? ReadRule(string cssClass)
    {
        var rule = Regex.Match(Css, @"\." + Regex.Escape(cssClass) + @"\s*\{([^}]*)\}");
        if (!rule.Success) return null;

        string Var(string name) => Regex.Match(rule.Groups[1].Value, "--status-" + name + @":\s*(#[0-9a-f]{6})").Groups[1].Value;
        return (Var("color"), Var("light"), Var("text"));
    }

    [Theory]
    [MemberData(nameof(AllStatuses))]
    public void HerDurumunCssSinifiVar_RenkleriPaletleAyni(CargoStatus status)
    {
        var style = CargoStatusPalette.For(status);
        var rule = ReadRule(CargoStatusPalette.CssClass(status));

        Assert.NotNull(rule);
        Assert.Equal((style.Color, style.Light, style.Text), rule.Value);
    }

    [Fact]
    public void NotrSinif_PaletinNotruyleAyni()
    {
        var n = CargoStatusPalette.Neutral;
        Assert.Equal((n.Color, n.Light, n.Text), ReadRule("s-neutral"));
    }

    [Theory]
    [InlineData(CargoStatus.AtTransferCenter, "s-at-transfer-center")]
    [InlineData(CargoStatus.Delivered, "s-delivered")]
    [InlineData(CargoStatus.ReturnedToSender, "s-returned-to-sender")]
    [InlineData((CargoStatus)999, "s-neutral")]
    public void CssSinifAdi_KebabCase(CargoStatus status, string expected)
    {
        Assert.Equal(expected, CargoStatusPalette.CssClass(status));
    }
}
