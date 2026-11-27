using CargoTrack.Business.Exceptions;
using CargoTrack.DTO.Pricing;
using CargoTrack.Entity.Enums;

namespace CargoTrack.Business.Pricing;

// Bir ağırlık bandının fiyatı: (MinWeight, MaxWeight] aralığı → Price
public sealed record PriceBand(decimal MinWeight, decimal MaxWeight, decimal Price);

// FİYAT HESABININ KALBİ — SAF FONKSİYONLAR.
// Veritabanı, HttpContext, saat (DateTime.Now) yok: aynı girdi her zaman aynı çıktıyı verir.
// Bu yüzden birim testle her köşesi denenebilir (CargoTrack.Business.Tests).
// Veriyi (tarife satırları, ek hizmet ücretleri) CargoPricingService DB'den getirip buraya verir.
public static class CargoPriceCalculator
{
    public const decimal DesiDivisor = 3000m;

    // Desi = En × Boy × Yükseklik / 3000 (cm). Büyük ama hafif paketin "kapladığı yerin" ağırlık karşılığı.
    public static decimal CalculateDesi(decimal width, decimal length, decimal height)
        => RoundUp(width * length * height / DesiDivisor);

    // Ücrete esas ağırlık: kg ile desiden BÜYÜK olanı. 1 kg'lık yastık kocaman yer kaplar → desisinden ücretlenir.
    public static decimal CalculateChargeableWeight(decimal weight, decimal desi)
        => Math.Max(RoundUp(weight), desi);

    // Mesafe bölgesi: önce il, sonra coğrafi bölge karşılaştırılır.
    public static DistanceZone ResolveZone(int originCityId, Region originRegion,
                                           int destinationCityId, Region destinationRegion)
    {
        if (originCityId == destinationCityId) return DistanceZone.SameCity;
        if (originRegion == destinationRegion) return DistanceZone.SameRegion;
        return DistanceZone.DifferentRegion;
    }

    // Band seçimi: alt sınır HARİÇ, üst sınır DAHİL → 2,00 kg birinci bantta (0–2], 2,01 kg ikinci bantta (2–5].
    // İki bant da sınırı "dahil" sayarsa 2,00 kg iki banda birden düşer; hangisinin seçileceği şansa kalır.
    public static decimal FindBasePrice(IReadOnlyCollection<PriceBand> bands, decimal chargeableWeight)
    {
        if (bands.Count == 0)
            throw new BusinessException("Bu bölge ve teslimat tipi için tanımlı aktif fiyat yok. Lütfen yöneticiye bildirin.");

        var band = bands
            .OrderBy(b => b.MinWeight)
            .FirstOrDefault(b => chargeableWeight > b.MinWeight && chargeableWeight <= b.MaxWeight);

        if (band is not null)
            return band.Price;

        var maxWeight = bands.Max(b => b.MaxWeight);
        if (chargeableWeight > maxWeight)
            throw new BusinessException(
                $"Ücrete esas ağırlık {chargeableWeight:0.##} kg. Tek parça gönderide en fazla {maxWeight:0.##} kg/desi kabul edilir.");

        // Bantlar arasında boşluk var (ör. 5–10 bandı pasif yapılmış): sessizce ucuz/pahalı bant seçmek yerine dur.
        throw new BusinessException(
            $"{chargeableWeight:0.##} kg için tanımlı fiyat bandı yok. Lütfen yöneticiye bildirin.");
    }

    // [Flags] ExtraService: seçilen her bit için ücret eklenir (Sigorta|Kırılacak = 1|2 = 3).
    // Seçilmiş ama ücreti tanımlı olmayan hizmet → hata. Sessizce 0 TL saymak = bedava hizmet (sessiz felaket).
    public static IReadOnlyList<ExtraServiceLineDto> CalculateExtraServices(
        ExtraService selected, IReadOnlyDictionary<ExtraService, decimal> fees)
    {
        var lines = new List<ExtraServiceLineDto>();

        foreach (var service in Enum.GetValues<ExtraService>())
        {
            if (service == ExtraService.None || !selected.HasFlag(service))
                continue;

            if (!fees.TryGetValue(service, out var fee))
                throw new BusinessException("Seçilen ek hizmetlerden biri şu anda verilmiyor. Lütfen seçiminizi güncelleyin.");

            lines.Add(new ExtraServiceLineDto(service, fee));
        }

        return lines;
    }

    // Hepsini birleştirir. Bölge, bantlar ve ücretler dışarıdan gelir (servis DB'den okur).
    public static PriceQuoteDto Calculate(
        PriceQuoteRequestDto request,
        DistanceZone zone,
        IReadOnlyCollection<PriceBand> bands,
        IReadOnlyDictionary<ExtraService, decimal> extraServiceFees)
    {
        var desi = CalculateDesi(request.Width, request.Length, request.Height);
        var chargeableWeight = CalculateChargeableWeight(request.Weight, desi);
        var basePrice = FindBasePrice(bands, chargeableWeight);
        var extraLines = CalculateExtraServices(request.ExtraServices, extraServiceFees);
        var extrasTotal = extraLines.Sum(l => l.Fee);

        return new PriceQuoteDto
        {
            Desi = desi,
            ChargeableWeight = chargeableWeight,
            Zone = zone,
            DeliveryType = request.DeliveryType,
            BasePrice = basePrice,
            ExtraServiceLines = extraLines,
            ExtraServicesTotal = extrasTotal,
            TotalPrice = basePrice + extrasTotal
        };
    }

    // 2 haneye YUKARI yuvarlama (DB'de decimal(10,2)).
    // Neden yukarı: 2,0001 kg'ı 2,00'a yuvarlarsak bir alt banda düşer, şirket zarar eder.
    // Neden şimdi: Kargo'ya kaydedilen Desi/ChargeableWeight ile fiyatı hesaplanan değer AYNI olmalı;
    // yuvarlamayı DB'ye bıraksaydık ekranda/raporda görünen ağırlık, fiyatın dayandığı ağırlıktan farklı olabilirdi.
    private static decimal RoundUp(decimal value) => Math.Ceiling(value * 100m) / 100m;
}
