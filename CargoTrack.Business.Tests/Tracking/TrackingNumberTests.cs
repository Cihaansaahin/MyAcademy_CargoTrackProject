using CargoTrack.Business.Tracking;

namespace CargoTrack.Business.Tests.Tracking;

public class TrackingNumberTests
{
    [Fact]
    public void Create_CasedekiBicim()
        => Assert.Equal("MYC-2026-849251", TrackingNumber.Create(2026, 849251));

    [Theory]
    [InlineData(99_999)]
    [InlineData(1_000_000)]
    public void Create_AltiHaneDisi_HataVerir(int sequence)
        => Assert.Throws<ArgumentOutOfRangeException>(() => TrackingNumber.Create(2026, sequence));

    [Theory]
    [InlineData("MYC-2026-849251", true)]
    [InlineData("MYC-2026-049251", false)]   // başta 0 üretmiyoruz
    [InlineData("myc-2026-849251", false)]   // önce Normalize edilmeli
    [InlineData("MYC-2026-84925", false)]
    [InlineData("MYC-2026-849251' OR 1=1", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsValid_BicimKontrolu(string? value, bool expected)
        => Assert.Equal(expected, TrackingNumber.IsValid(value));

    [Fact]
    public void Normalize_BoslukVeKucukHarf_Duzeltilir()
        => Assert.True(TrackingNumber.IsValid(TrackingNumber.Normalize("  myc-2026-849251 ")));
}
