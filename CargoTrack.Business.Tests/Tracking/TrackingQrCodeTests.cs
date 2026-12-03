using CargoTrack.Business.Tracking;

namespace CargoTrack.Business.Tests.Tracking;

public class TrackingQrCodeTests
{
    private const string Url = "https://localhost:7001/takip/MYC-2026-849251";

    [Fact]
    public void ToPng_GecerliPngUretir()
    {
        var png = TrackingQrCode.ToPng(Url);

        // PNG dosyalarının ilk 4 baytı (imza): 0x89 'P' 'N' 'G'
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png[..4]);
    }

    [Fact]
    public void ToPngDataUri_ImgEtiketineUygun()
        => Assert.StartsWith("data:image/png;base64,", TrackingQrCode.ToPngDataUri(Url));

    [Theory]
    [InlineData("/takip/MYC-2026-849251")]          // göreli: telefon nereye gideceğini bilemez
    [InlineData("MYC-2026-849251")]
    [InlineData("javascript:alert(1)")]             // http(s) dışı şema
    [InlineData("")]
    public void ToPng_MutlakHttpDegilse_HataVerir(string url)
        => Assert.Throws<ArgumentException>(() => TrackingQrCode.ToPng(url));
}
