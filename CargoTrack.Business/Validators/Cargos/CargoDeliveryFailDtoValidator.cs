using CargoTrack.DTO.Cargos;
using CargoTrack.Entity.Enums;
using FluentValidation;

namespace CargoTrack.Business.Validators.Cargos;

// Biçim kuralları. "Bu kargo şu an teslim edilemedi olarak işaretlenebilir mi?" sorusu serviste.
public class CargoDeliveryFailDtoValidator : AbstractValidator<CargoDeliveryFailDto>
{
    public const int OtherDescriptionMinLength = 10;

    public CargoDeliveryFailDtoValidator()
    {
        RuleFor(x => x.CargoId).GreaterThan(0).WithMessage("Kargo seçilmedi.");
        RuleFor(x => x.ExpectedStatus).IsInEnum().WithMessage("Geçersiz mevcut durum.");

        // Neden ZORUNLU: neden olmadan "teslim edilemedi" yine bir beyan olur; raporda "neden iade oluyoruz?"
        // sorusunun cevabı kalmaz. IsInEnum: formu elle değiştirip Reason=42 gönderen yakalanır.
        RuleFor(x => x.Reason)
            .NotNull().WithMessage("Teslim edilememe nedenini seçiniz.")
            .IsInEnum().WithMessage("Geçersiz teslim edilememe nedeni.");

        RuleFor(x => x.Description).MaximumLength(500).WithMessage("Açıklama en fazla 500 karakter olabilir.");

        // "Diğer" boş bırakılırsa hiçbir bilgi taşımaz → açıklama şart.
        RuleFor(x => x.Description)
            .Must(d => !string.IsNullOrWhiteSpace(d) && d.Trim().Length >= OtherDescriptionMinLength)
            .When(x => x.Reason == DeliveryFailureReason.Other)
            .WithMessage($"\"Diğer\" seçildiğinde en az {OtherDescriptionMinLength} karakterlik açıklama zorunludur.");
    }
}
