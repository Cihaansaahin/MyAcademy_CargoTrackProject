using CargoTrack.Entity.Enums;
using System.ComponentModel.DataAnnotations;

namespace CargoTrack.DTO.Pricing;

// FAZ 14.5a — Admin "Fiyat Kuralları" ekranının modelleri.

// Liste ekranı: tarife satırları + ek hizmet ücretleri
public class PriceRuleOverviewDto
{
    public IReadOnlyList<CargoPriceRowDto> Prices { get; init; } = [];
    public IReadOnlyList<ExtraServiceFeeRowDto> Fees { get; init; } = [];
}

// Tarifenin bir hücresi: bölge × teslimat tipi × ağırlık bandı → fiyat
public class CargoPriceRowDto
{
    public int Id { get; init; }
    public DistanceZone Zone { get; init; }
    public DeliveryType DeliveryType { get; init; }
    public decimal MinWeight { get; init; }
    public decimal MaxWeight { get; init; }
    public decimal Price { get; init; }
    public bool IsActive { get; init; }
}

public class ExtraServiceFeeRowDto
{
    public int Id { get; init; }
    public ExtraService Service { get; init; }
    public decimal Fee { get; init; }
    public bool IsActive { get; init; }
}

// Düzenleme formu. Formdan SADECE Id ve Price gelir; diğer alanlar ekranda bilgi içindir,
// serviste veritabanından yeniden okunur (formdan gelen bölge/bant bilgisine güvenilmez).
public class CargoPriceEditDto
{
    public int Id { get; set; }

    [Display(Name = "Fiyat")]
    public decimal Price { get; set; }

    public DistanceZone Zone { get; set; }
    public DeliveryType DeliveryType { get; set; }
    public decimal MinWeight { get; set; }
    public decimal MaxWeight { get; set; }
    public decimal CurrentPrice { get; set; }

    // Aynı bölge + bandın diğer teslimat tipindeki fiyatı (ekspres ↔ standart kuralını ekranda göstermek için)
    public decimal? CounterpartPrice { get; set; }
}

public class ExtraServiceFeeEditDto
{
    public int Id { get; set; }

    [Display(Name = "Ücret")]
    public decimal Fee { get; set; }

    public ExtraService Service { get; set; }
    public decimal CurrentFee { get; set; }
}
