using CargoTrack.Business.Tracking;

namespace CargoTrack.Business.Tests.Tracking;

public class PersonalDataMaskTests
{
    [Theory]
    [InlineData("Murat", "Yücedağ", "M*** Y***")]
    [InlineData("Ayşe Nur", "Kaya", "A*** N*** K***")]   // iki isimli
    [InlineData("ismail", "çelik", "İ*** Ç***")]          // küçük harf + Türkçe i → İ
    [InlineData("  Ali  ", " Su ", "A*** S***")]          // fazla boşluk
    public void MaskName_HerKelimeninSadeceIlkHarfi(string first, string last, string expected)
        => Assert.Equal(expected, PersonalDataMask.MaskName(first, last));

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData("   ", null)]
    public void MaskName_Bos_SadeceYildiz(string? first, string? last)
        => Assert.Equal(PersonalDataMask.Hidden, PersonalDataMask.MaskName(first, last));

    [Fact]
    public void MaskName_UzunlukSizdirmaz()
        => Assert.Equal(
            PersonalDataMask.MaskName("Al", "Su").Length,
            PersonalDataMask.MaskName("Abdurrahman", "Yıldırımoğlu").Length);

    [Fact]
    public void MaskName_IlkHarftenSonrasiGorunmez()
    {
        var masked = PersonalDataMask.MaskName("Murat", "Yücedağ");

        Assert.DoesNotContain("urat", masked);
        Assert.DoesNotContain("ücedağ", masked);
    }
}
