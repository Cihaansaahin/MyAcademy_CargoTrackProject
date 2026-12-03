using CargoTrack.Business.Pricing;
using CargoTrack.Business.Validators.Pricing;
using CargoTrack.DTO.Pricing;
using CargoTrack.Entity.Enums;

namespace CargoTrack.Business.Tests.Pricing;

// FAZ 14.5a — Admin fiyat kuralları: biçim kuralları (validator) ve saf iş kuralları (PriceRules, PriceRuleText).
public class PriceRuleTests
{
    private readonly CargoPriceEditDtoValidator _priceValidator = new();
    private readonly ExtraServiceFeeEditDtoValidator _feeValidator = new();

    // ---------------- tarife fiyatı validator ----------------

    [Theory]
    [InlineData("0.01")]
    [InlineData("185")]
    [InlineData("185.5")]
    [InlineData("185.55")]
    [InlineData("100000")]
    public void PriceValidator_GecerliFiyat_Gecer(string price)
        => Assert.True(_priceValidator.Validate(new CargoPriceEditDto { Id = 1, Price = decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture) }).IsValid);

    [Theory]
    [InlineData("0", "Fiyat 0'dan büyük olmalıdır.")]
    [InlineData("-10", "Fiyat 0'dan büyük olmalıdır.")]
    [InlineData("100000.01", "Fiyat en fazla")]
    [InlineData("185.555", "Fiyat en fazla 2 ondalık basamak içerebilir.")]
    public void PriceValidator_GecersizFiyat_TurkceHata(string price, string expectedMessageStart)
    {
        var result = _priceValidator.Validate(new CargoPriceEditDto { Id = 1, Price = decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture) });
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.ErrorMessage.StartsWith(expectedMessageStart));
    }

    [Fact]
    public void PriceValidator_IdYok_Reddeder()
        => Assert.False(_priceValidator.Validate(new CargoPriceEditDto { Id = 0, Price = 100 }).IsValid);

    // ---------------- ek hizmet ücreti validator ----------------

    [Theory]
    [InlineData("0", false)]
    [InlineData("-5", false)]
    [InlineData("0.01", true)]
    [InlineData("25", true)]
    [InlineData("10000", true)]
    [InlineData("10000.01", false)]
    [InlineData("12.345", false)]
    public void FeeValidator_SinirDegerleri(string fee, bool expectedValid)
        => Assert.Equal(expectedValid,
            _feeValidator.Validate(new ExtraServiceFeeEditDto { Id = 1, Fee = decimal.Parse(fee, System.Globalization.CultureInfo.InvariantCulture) }).IsValid);

    // ---------------- ekspres ≥ standart ----------------

    [Fact]
    public void ExpressNotCheaper_EkspresStandarttanUcuz_Hata()
    {
        var error = PriceRules.CheckExpressNotCheaper(DeliveryType.Express, newPrice: 100, counterpartPrice: 110);
        Assert.NotNull(error);
        Assert.StartsWith("Ekspres fiyat", error);
    }

    [Fact]
    public void ExpressNotCheaper_EkspresStandartlaEsit_Gecer()
        => Assert.Null(PriceRules.CheckExpressNotCheaper(DeliveryType.Express, newPrice: 110, counterpartPrice: 110));

    [Fact]
    public void ExpressNotCheaper_StandartEkspresinUstune_Hata()
    {
        var error = PriceRules.CheckExpressNotCheaper(DeliveryType.Standard, newPrice: 200, counterpartPrice: 165);
        Assert.NotNull(error);
        Assert.StartsWith("Standart fiyat", error);
    }

    [Fact]
    public void ExpressNotCheaper_StandartDusurulur_Gecer()
        => Assert.Null(PriceRules.CheckExpressNotCheaper(DeliveryType.Standard, newPrice: 90, counterpartPrice: 165));

    [Fact]
    public void ExpressNotCheaper_KarsiSatirYok_KuralUygulanmaz()
        => Assert.Null(PriceRules.CheckExpressNotCheaper(DeliveryType.Express, newPrice: 1, counterpartPrice: null));

    // ---------------- işlem kaydı metni ----------------

    [Fact]
    public void Describe_TurkceVeOkunakli()
        => Assert.Equal("Bölge içi / Ekspres / 2–5 kg",
            PriceRuleText.Describe(DistanceZone.SameRegion, DeliveryType.Express, 2m, 5m));

    [Fact]
    public void ServiceName_DisplayAdi()
        => Assert.Equal("İmzalı teslim", PriceRuleText.ServiceName(ExtraService.SignatureRequired));
}
