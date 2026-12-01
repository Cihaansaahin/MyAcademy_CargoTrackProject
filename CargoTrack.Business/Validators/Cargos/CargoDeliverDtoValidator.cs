using CargoTrack.Business.Deliveries;
using CargoTrack.DTO.Cargos;
using FluentValidation;

namespace CargoTrack.Business.Validators.Cargos;

// Biçim kuralları. Kodun DOĞRU olup olmadığı burada değil, serviste (HMAC + deneme sayacı) kontrol edilir:
// biçimi bozuk girdi ("12a") deneme hakkı yemez, hiç DB'ye gitmeden reddedilir.
public class CargoDeliverDtoValidator : AbstractValidator<CargoDeliverDto>
{
    public CargoDeliverDtoValidator()
    {
        RuleFor(x => x.CargoId).GreaterThan(0).WithMessage("Kargo seçilmedi.");
        RuleFor(x => x.ExpectedStatus).IsInEnum().WithMessage("Geçersiz mevcut durum.");

        RuleFor(x => x.DeliveryCode)
            .Must(DeliveryCode.IsValidFormat)
            .WithMessage($"Teslim kodu {DeliveryCode.Length} haneli rakam olmalıdır.");

        RuleFor(x => x.ReceivedByName)
            .Must(n => !string.IsNullOrWhiteSpace(n) && n.Trim().Length is >= 2 and <= 100)
            .WithMessage("Teslim alanın adı en az 2, en fazla 100 karakter olmalıdır.");

        RuleFor(x => x.ReceiverRelation).MaximumLength(50).WithMessage("Yakınlık en fazla 50 karakter olabilir.");
        RuleFor(x => x.Note).MaximumLength(500).WithMessage("Not en fazla 500 karakter olabilir.");
    }
}
