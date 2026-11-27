using CargoTrack.Entity.Enums;

namespace CargoTrack.DTO.Pricing;

// Fiyat hesabının GİRDİSİ. Hem "fiyat önizle" butonu hem kargo oluşturma (Faz 7.3) bunu kullanır:
// aynı girdi → aynı servis → aynı fiyat. Formdan FİYAT gelmez, sadece fiyatı belirleyen bilgiler gelir.
public class PriceQuoteRequestDto
{
    public int OriginBranchId { get; set; }
    public int DestinationBranchId { get; set; }

    public decimal Weight { get; set; }   // kg
    public decimal Width { get; set; }    // cm
    public decimal Length { get; set; }   // cm
    public decimal Height { get; set; }   // cm

    public DeliveryType DeliveryType { get; set; } = DeliveryType.Standard;
    public ExtraService ExtraServices { get; set; } = ExtraService.None;
}

// Fiyat hesabının ÇIKTISI: sadece toplam değil, dökümü de (müşteriye "neden bu kadar?" sorusunun cevabı).
public class PriceQuoteDto
{
    public decimal Desi { get; init; }
    public decimal ChargeableWeight { get; init; }   // ücrete esas ağırlık = max(kg, desi)
    public DistanceZone Zone { get; init; }
    public DeliveryType DeliveryType { get; init; }

    public decimal BasePrice { get; init; }          // ağırlık bandı + bölge + teslimat tipi
    public IReadOnlyList<ExtraServiceLineDto> ExtraServiceLines { get; init; } = [];
    public decimal ExtraServicesTotal { get; init; }
    public decimal TotalPrice { get; init; }
}

public record ExtraServiceLineDto(ExtraService Service, decimal Fee);
