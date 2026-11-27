using CargoTrack.DTO.Auth;
using FluentValidation;

namespace CargoTrack.Business.Validators.Auth;

// DataAnnotations (DTO'da) = formun basit kuralları: zorunlu, uzunluk, e-posta biçimi.
// FluentValidation (Business'ta) = iş kuralları: koşullu, birbirine bağlı, veriye bakan kurallar.
// Bu kural sunucuda her durumda çalışır; form atlanıp istek elle gönderilse bile.
public class RegisterDtoValidator : AbstractValidator<RegisterDto>
{
    public RegisterDtoValidator()
    {
        // Teslimat kodu SMS'le gidecek (Faz 9): numara gerçekten cep telefonu olmalı
        RuleFor(x => x.Phone)
            .Matches(@"^05\d{9}$")
            .WithMessage("Telefon 05XXXXXXXXX biçiminde, 11 haneli cep telefonu olmalıdır.");

        RuleFor(x => x.Password)
            .Must((dto, password) => !password.Contains(dto.FirstName.Trim(), StringComparison.OrdinalIgnoreCase))
            .When(x => !string.IsNullOrWhiteSpace(x.FirstName))
            .WithMessage("Şifre adınızı içeremez.");
    }
}
