using CargoTrack.Business.Deliveries;

namespace CargoTrack.Business.Tests.Deliveries;

public class DeliveryCodeTests
{
    // Test anahtarı: 32 bayt (1, 2, ..., 32). Gerçek anahtar User Secrets'ta, burada sabit olması sorun değil.
    private static readonly string TestKey = Convert.ToBase64String(Enumerable.Range(1, 32).Select(i => (byte)i).ToArray());
    private static readonly string OtherKey = Convert.ToBase64String(Enumerable.Range(100, 32).Select(i => (byte)i).ToArray());

    [Fact]
    public void Generate_HepAltiHaneliRakam()
    {
        for (var i = 0; i < 1000; i++)
            Assert.True(DeliveryCode.IsValidFormat(DeliveryCode.Generate()));
    }

    [Theory]
    [InlineData("123456", true)]
    [InlineData("004512", true)]     // baş sıfır geçerli
    [InlineData("12345", false)]
    [InlineData("1234567", false)]
    [InlineData("12a456", false)]
    [InlineData(" 12345", false)]
    [InlineData("١٢٣٤٥٦", false)]   // Arapça rakamlar: char.IsDigit kabul ederdi
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsValidFormat_BicimKontrolu(string? code, bool expected)
        => Assert.Equal(expected, DeliveryCode.IsValidFormat(code));

    [Fact]
    public void Hash_64HexKarakter_VeKoduIcermez()
    {
        var hash = new DeliveryCodeHasher(TestKey).Hash("123456");

        Assert.Equal(64, hash.Length);
        Assert.DoesNotContain("123456", hash);
    }

    [Fact]
    public void Hash_AyniKodAyniAnahtar_AyniSonuc()
    {
        var hasher = new DeliveryCodeHasher(TestKey);
        Assert.Equal(hasher.Hash("123456"), hasher.Hash("123456"));
    }

    [Fact]
    public void Hash_FarkliAnahtar_FarkliSonuc()
        => Assert.NotEqual(new DeliveryCodeHasher(TestKey).Hash("123456"), new DeliveryCodeHasher(OtherKey).Hash("123456"));

    [Fact]
    public void Verify_DogruKod_True()
    {
        var hasher = new DeliveryCodeHasher(TestKey);
        Assert.True(hasher.Verify("004512", hasher.Hash("004512")));
    }

    [Theory]
    [InlineData("654321")]   // yanlış kod
    [InlineData("12345")]    // biçim bozuk
    [InlineData(null)]
    public void Verify_YanlisVeyaBozukKod_False(string? code)
    {
        var hasher = new DeliveryCodeHasher(TestKey);
        Assert.False(hasher.Verify(code, hasher.Hash("123456")));
    }

    [Fact]
    public void Verify_BaskaAnahtarlaUretilmisHash_False()
        => Assert.False(new DeliveryCodeHasher(TestKey).Verify("123456", new DeliveryCodeHasher(OtherKey).Hash("123456")));

    [Theory]
    [InlineData(null)]       // geçerli kod yok (dağıtımda değil)
    [InlineData("")]
    [InlineData("XYZ")]      // DB'de bozuk değer → patlamaz, false
    public void Verify_SakliHashYokVeyaBozuk_False(string? storedHash)
        => Assert.False(new DeliveryCodeHasher(TestKey).Verify("123456", storedHash));

    [Theory]
    [InlineData("")]
    [InlineData("bu-base64-degil!")]
    [InlineData("AQIDBA==")] // 4 bayt: çok kısa
    public void Constructor_BozukAnahtar_AcilistaPatlar(string key)
        => Assert.Throws<InvalidOperationException>(() => new DeliveryCodeHasher(key));
}
