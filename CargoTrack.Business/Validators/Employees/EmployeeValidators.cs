using CargoTrack.DTO.Employees;
using FluentValidation;

namespace CargoTrack.Business.Validators.Employees;

public class EmployeeFormDtoValidator : AbstractValidator<EmployeeFormDto>
{
    public EmployeeFormDtoValidator()
    {
        RuleFor(x => x.Phone)
            .Matches(ValidationPatterns.MobilePhone)
            .WithMessage(ValidationPatterns.MobilePhoneMessage);

        // Formdaki select elle değiştirilip Position=42 gönderilirse
        RuleFor(x => x.Position)
            .IsInEnum()
            .WithMessage("Geçersiz görev.");
    }
}

// Şifrenin uzunluk/rakam/büyük harf kurallarını Identity zaten uyguluyor (4.1b ayarları);
// burada sadece Identity'nin bilmediği kural var.
public class EmployeeAccountDtoValidator : AbstractValidator<EmployeeAccountDto>
{
    public EmployeeAccountDtoValidator()
    {
        RuleFor(x => x.Password)
            .Must((dto, password) => !password.Contains(dto.Email.Split('@')[0], StringComparison.OrdinalIgnoreCase))
            .When(x => !string.IsNullOrWhiteSpace(x.Email) && x.Email.Contains('@') && x.Email.Split('@')[0].Length >= 3)
            .WithMessage("Şifre e-posta adresinin kullanıcı adı kısmını içeremez.");
    }
}
