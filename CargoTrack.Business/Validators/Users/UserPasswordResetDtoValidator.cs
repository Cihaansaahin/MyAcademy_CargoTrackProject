using CargoTrack.DTO.Users;
using FluentValidation;

namespace CargoTrack.Business.Validators.Users;

// Uzunluk / büyük-küçük harf / rakam kurallarını Identity uygular (tek kaynak: DataAccessServiceRegistration).
// Burada Identity'nin bilmediği kurallar: hedef kullanıcı ve iki alanın eşleşmesi (form [Compare]'ı atlatılırsa diye).
public class UserPasswordResetDtoValidator : AbstractValidator<UserPasswordResetDto>
{
    public UserPasswordResetDtoValidator()
    {
        RuleFor(x => x.UserId).GreaterThan(0).WithMessage("Kullanıcı seçiniz.");
        RuleFor(x => x.NewPassword).NotEmpty().WithMessage("Yeni şifre zorunludur.");
        RuleFor(x => x.ConfirmPassword)
            .Equal(x => x.NewPassword).WithMessage("Şifreler eşleşmiyor.");
    }
}
