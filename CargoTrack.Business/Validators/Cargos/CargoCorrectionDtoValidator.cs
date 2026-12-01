using CargoTrack.DTO.Cargos;
using FluentValidation;

namespace CargoTrack.Business.Validators.Cargos;

// Düzeltmede açıklama ZORUNLU: "neden düzeltildi?" sorusunun cevabı olmayan düzeltme, iz bırakmayan değişiklik demek.
public class CargoCorrectionDtoValidator : AbstractValidator<CargoCorrectionDto>
{
    public CargoCorrectionDtoValidator()
    {
        RuleFor(x => x.CargoId).GreaterThan(0).WithMessage("Kargo seçilmedi.");
        RuleFor(x => x.ExpectedStatus).IsInEnum().WithMessage("Geçersiz mevcut durum.");
        RuleFor(x => x.Description)
            .Cascade(CascadeMode.Stop)
            .Must(d => !string.IsNullOrWhiteSpace(d)).WithMessage("Düzeltme açıklaması zorunludur.")
            .Must(d => d.Trim().Length is >= 10 and <= 490)
            .WithMessage("Düzeltme açıklaması en az 10, en fazla 490 karakter olmalıdır.");
    }
}
