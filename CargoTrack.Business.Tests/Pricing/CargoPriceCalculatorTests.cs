using CargoTrack.Business.Exceptions;
using CargoTrack.Business.Pricing;
using CargoTrack.DTO.Pricing;
using CargoTrack.Entity.Enums;

namespace CargoTrack.Business.Tests.Pricing;

// Saf hesaplayıcının testleri: veritabanı yok, sahte nesne (mock) yok → milisaniyede çalışır.
// Test adı kalıbı: Metot_Durum_Beklenen
public class CargoPriceCalculatorTests
{
    // Seed'deki standart tarifenin "farklı bölge" satırları
    private static readonly PriceBand[] Bands =
    [
        new(0, 2, 140), new(2, 5, 185), new(5, 10, 240), new(10, 20, 340), new(20, 30, 450)
    ];

    private static readonly Dictionary<ExtraService, decimal> Fees = new()
    {
        [ExtraService.Insurance] = 25,
        [ExtraService.Fragile] = 15,
        [ExtraService.SmsNotification] = 5,
        [ExtraService.SignatureRequired] = 10
    };

    [Fact]
    public void CalculateDesi_30x40x50_Returns20()
        => Assert.Equal(20m, CargoPriceCalculator.CalculateDesi(30, 40, 50));

    [Fact]
    public void CalculateDesi_KusuratliSonuc_YukariYuvarlanir()
        // 10×10×10 / 3000 = 0,3333... → 0,34 (aşağı yuvarlasaydık şirket zarar ederdi)
        => Assert.Equal(0.34m, CargoPriceCalculator.CalculateDesi(10, 10, 10));

    [Theory]
    [InlineData(1, 20, 20)]    // hafif ama büyük (yastık) → desiden
    [InlineData(25, 2, 25)]    // küçük ama ağır (demir) → kilodan
    [InlineData(5, 5, 5)]      // eşit
    public void CalculateChargeableWeight_BuyukOlaniSecer(decimal kg, decimal desi, decimal expected)
        => Assert.Equal(expected, CargoPriceCalculator.CalculateChargeableWeight(kg, desi));

    [Theory]
    [InlineData(34, Region.Marmara, 34, Region.Marmara, DistanceZone.SameCity)]
    [InlineData(34, Region.Marmara, 16, Region.Marmara, DistanceZone.SameRegion)]
    [InlineData(34, Region.Marmara, 6, Region.IcAnadolu, DistanceZone.DifferentRegion)]
    public void ResolveZone_IlVeBolgeyeGore(int c1, Region r1, int c2, Region r2, DistanceZone expected)
        => Assert.Equal(expected, CargoPriceCalculator.ResolveZone(c1, r1, c2, r2));

    [Theory]
    [InlineData(0.01, 140)]
    [InlineData(2.00, 140)]    // üst sınır DAHİL → ilk bant
    [InlineData(2.01, 185)]    // alt sınır HARİÇ → ikinci bant
    [InlineData(30.00, 450)]
    public void FindBasePrice_BantSinirlari(decimal weight, decimal expected)
        => Assert.Equal(expected, CargoPriceCalculator.FindBasePrice(Bands, weight));

    [Fact]
    public void FindBasePrice_EnBuyukBandinUstu_HataVerir()
        => Assert.Throws<BusinessException>(() => CargoPriceCalculator.FindBasePrice(Bands, 30.01m));

    [Fact]
    public void FindBasePrice_BantlarArasindaBosluk_HataVerir()
    {
        PriceBand[] gappy = [new(0, 2, 140), new(5, 10, 240)];   // 2–5 bandı pasif yapılmış
        Assert.Throws<BusinessException>(() => CargoPriceCalculator.FindBasePrice(gappy, 3m));
    }

    [Fact]
    public void FindBasePrice_HicBantYok_HataVerir()
        => Assert.Throws<BusinessException>(() => CargoPriceCalculator.FindBasePrice([], 1m));

    [Fact]
    public void CalculateExtraServices_FlagsBirlesimi_HerBitIcinUcretEkler()
    {
        var lines = CargoPriceCalculator.CalculateExtraServices(
            ExtraService.Insurance | ExtraService.SignatureRequired, Fees);   // 1 | 8 = 9

        Assert.Equal(2, lines.Count);
        Assert.Equal(35m, lines.Sum(l => l.Fee));
    }

    [Fact]
    public void CalculateExtraServices_UcretiTanimsizHizmet_SessizceBedavaOlmaz()
    {
        var withoutSms = new Dictionary<ExtraService, decimal>(Fees);
        withoutSms.Remove(ExtraService.SmsNotification);   // admin SMS hizmetini pasif yaptı

        Assert.Throws<BusinessException>(() =>
            CargoPriceCalculator.CalculateExtraServices(ExtraService.SmsNotification, withoutSms));
    }

    [Fact]
    public void Calculate_UctanUca_DokumVeToplamDogru()
    {
        var request = new PriceQuoteRequestDto
        {
            Weight = 3, Width = 30, Length = 40, Height = 50,   // desi 20 > 3 kg → 20
            DeliveryType = DeliveryType.Standard,
            ExtraServices = ExtraService.Fragile | ExtraService.SmsNotification   // 15 + 5
        };

        var quote = CargoPriceCalculator.Calculate(request, DistanceZone.DifferentRegion, Bands, Fees);

        Assert.Equal(20m, quote.Desi);
        Assert.Equal(20m, quote.ChargeableWeight);
        Assert.Equal(340m, quote.BasePrice);           // (10–20] bandı
        Assert.Equal(20m, quote.ExtraServicesTotal);
        Assert.Equal(360m, quote.TotalPrice);
    }
}
