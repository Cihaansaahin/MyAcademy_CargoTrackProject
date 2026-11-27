using CargoTrack.DTO.Pricing;
using CargoTrack.Entity.Enums;
using FluentValidation;

namespace CargoTrack.Business.Validators.Pricing;

// Biçim kuralları. "Şube var mı / aktif mi / bu ağırlığa bant var mı" gibi veriye bakan kurallar serviste.
public class PriceQuoteRequestDtoValidator : AbstractValidator<PriceQuoteRequestDto>
{
    // Tanımlı bütün hizmet bitleri: 1|2|4|8 = 15
    private static readonly ExtraService AllExtraServices =
        Enum.GetValues<ExtraService>().Aggregate(ExtraService.None, (all, s) => all | s);

    public PriceQuoteRequestDtoValidator()
    {
        RuleFor(x => x.OriginBranchId).GreaterThan(0).WithMessage("Çıkış şubesi seçiniz.");
        RuleFor(x => x.DestinationBranchId).GreaterThan(0).WithMessage("Varış şubesi seçiniz.");

        // 0 veya negatif ölçü desiyi 0 yapar → en ucuz bant (fiyatı düşürme açığı)
        RuleFor(x => x.Weight).InclusiveBetween(0.01m, 1000m).WithMessage("Ağırlık 0,01 ile 1000 kg arasında olmalıdır.");
        RuleFor(x => x.Width).InclusiveBetween(1m, 300m).WithMessage("En 1 ile 300 cm arasında olmalıdır.");
        RuleFor(x => x.Length).InclusiveBetween(1m, 300m).WithMessage("Boy 1 ile 300 cm arasında olmalıdır.");
        RuleFor(x => x.Height).InclusiveBetween(1m, 300m).WithMessage("Yükseklik 1 ile 300 cm arasında olmalıdır.");

        RuleFor(x => x.DeliveryType).IsInEnum().WithMessage("Geçersiz teslimat tipi.");

        // [Flags] için IsInEnum yetmez: 3 (Sigorta|Kırılacak) geçerli ama enum'da adı yok.
        // Doğru kontrol: tanımlı bitlerin DIŞINDA bit var mı? (ör. elle gönderilmiş 16 veya -1)
        RuleFor(x => x.ExtraServices)
            .Must(s => (s & ~AllExtraServices) == 0)
            .WithMessage("Geçersiz ek hizmet seçimi.");
    }
}
