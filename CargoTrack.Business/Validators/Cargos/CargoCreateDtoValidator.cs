using CargoTrack.DTO.Cargos;
using CargoTrack.Entity.Enums;
using FluentValidation;

namespace CargoTrack.Business.Validators.Cargos;

// Koşullu kurallar: "yeni müşteri ise ad zorunlu", "yeni adres ise il zorunlu".
// Ölçü/ağırlık kuralları burada TEKRAR edilmez: fiyat servisi kendi validator'ını çalıştırır (tek kaynak).
// Veriye bakan kurallar (müşteri var mı, adres bu alıcının mı, şube aktif mi) serviste.
public class CargoCreateDtoValidator : AbstractValidator<CargoCreateDto>
{
    public CargoCreateDtoValidator()
    {
        When(x => x.SenderCustomerId == 0, () =>
        {
            RuleFor(x => x.SenderFirstName).NotEmpty().WithMessage("Gönderici adı zorunludur.");
            RuleFor(x => x.SenderLastName).NotEmpty().WithMessage("Gönderici soyadı zorunludur.");
            RuleFor(x => x.SenderPhone).NotEmpty().WithMessage("Gönderici telefonu zorunludur.")
                .Matches(ValidationPatterns.MobilePhone).WithMessage("Gönderici: " + ValidationPatterns.MobilePhoneMessage);
        });

        When(x => x.ReceiverCustomerId == 0, () =>
        {
            RuleFor(x => x.ReceiverFirstName).NotEmpty().WithMessage("Alıcı adı zorunludur.");
            RuleFor(x => x.ReceiverLastName).NotEmpty().WithMessage("Alıcı soyadı zorunludur.");
            RuleFor(x => x.ReceiverPhone).NotEmpty().WithMessage("Alıcı telefonu zorunludur.")
                .Matches(ValidationPatterns.MobilePhone).WithMessage("Alıcı: " + ValidationPatterns.MobilePhoneMessage);

            // Yeni alıcının kayıtlı adresi olamaz: formda başka müşterinin adres Id'si gönderilirse yakalanır
            RuleFor(x => x.ReceiverAddressId).Equal(0).WithMessage("Yeni alıcı için yeni adres girilmelidir.");
        });

        When(x => x.ReceiverAddressId == 0, () =>
        {
            RuleFor(x => x.AddressCityId).NotNull().GreaterThan(0).WithMessage("Alıcı adresinin ilini seçiniz.");
            RuleFor(x => x.AddressDistrict).NotEmpty().WithMessage("Alıcı adresinin ilçesi zorunludur.");
            RuleFor(x => x.AddressLine).NotEmpty().WithMessage("Alıcı açık adresi zorunludur.");
        });

        RuleForEach(x => x.ExtraServices)
            .Must(s => s != ExtraService.None && Enum.IsDefined(s))
            .WithMessage("Geçersiz ek hizmet seçimi.");
    }
}
