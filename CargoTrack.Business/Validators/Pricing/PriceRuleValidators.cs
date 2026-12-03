using CargoTrack.Business.Pricing;
using CargoTrack.DTO.Pricing;
using FluentValidation;

namespace CargoTrack.Business.Validators.Pricing;

// Biçim kuralları (tek değere bakan). "Ekspres ≥ standart" veritabanındaki diğer satıra baktığı için serviste.
public class CargoPriceEditDtoValidator : AbstractValidator<CargoPriceEditDto>
{
    public CargoPriceEditDtoValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0).WithMessage("Tarife satırı seçiniz.");

        RuleFor(x => x.Price)
            .GreaterThan(0).WithMessage("Fiyat 0'dan büyük olmalıdır.")
            .LessThanOrEqualTo(PriceRules.MaxPrice).WithMessage($"Fiyat en fazla {PriceRules.MaxPrice:N0} TL olabilir.")
            .Must(PriceRules.HasAtMostTwoDecimals).WithMessage("Fiyat en fazla 2 ondalık basamak içerebilir.");
    }
}

public class ExtraServiceFeeEditDtoValidator : AbstractValidator<ExtraServiceFeeEditDto>
{
    public ExtraServiceFeeEditDtoValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0).WithMessage("Ek hizmet seçiniz.");

        // 0 TL = bedava hizmet. Bir hizmet verilmeyecekse ücreti 0 yapmak değil, pasif yapmak doğru yol.
        RuleFor(x => x.Fee)
            .GreaterThan(0).WithMessage("Ücret 0'dan büyük olmalıdır.")
            .LessThanOrEqualTo(PriceRules.MaxFee).WithMessage($"Ücret en fazla {PriceRules.MaxFee:N0} TL olabilir.")
            .Must(PriceRules.HasAtMostTwoDecimals).WithMessage("Ücret en fazla 2 ondalık basamak içerebilir.");
    }
}
