using CargoTrack.DTO.Cargos;
using FluentValidation;

namespace CargoTrack.Business.Validators.Cargos;

// Sadece biçim kuralları. "Bu geçiş izinli mi, kim yapabilir?" → CargoStateMachine + CargoService (veriye bakar).
public class CargoStatusChangeDtoValidator : AbstractValidator<CargoStatusChangeDto>
{
    public CargoStatusChangeDtoValidator()
    {
        RuleFor(x => x.CargoId).GreaterThan(0).WithMessage("Kargo seçilmedi.");
        RuleFor(x => x.ExpectedStatus).IsInEnum().WithMessage("Geçersiz mevcut durum.");
        RuleFor(x => x.NewStatus).IsInEnum().WithMessage("Geçersiz yeni durum.");
        RuleFor(x => x.TransferCenterId).GreaterThan(0).When(x => x.TransferCenterId.HasValue)
            .WithMessage("Geçersiz transfer merkezi.");
        RuleFor(x => x.Description).MaximumLength(500).WithMessage("Açıklama en fazla 500 karakter olabilir.");
    }
}
