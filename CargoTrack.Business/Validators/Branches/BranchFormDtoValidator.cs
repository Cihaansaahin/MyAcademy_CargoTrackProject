using CargoTrack.DTO.Branches;
using FluentValidation;

namespace CargoTrack.Business.Validators.Branches;

// Veritabanına bakan kurallar (kod benzersiz mi, TM aktif mi) burada DEĞİL, serviste:
// validator "biçim doğru mu", servis "bu iş yapılabilir mi" sorusunu cevaplar.
public class BranchFormDtoValidator : AbstractValidator<BranchFormDto>
{
    public BranchFormDtoValidator()
    {
        // Türkçe karakter yok: kod URL'de, raporda, barkodda kullanılabilir (IST-KAD)
        RuleFor(x => x.Code)
            .Matches(@"^[A-Za-z0-9-]+$")
            .WithMessage("Şube kodu sadece İngilizce harf, rakam ve tire (-) içerebilir.");

        // Sabit hat da olabilir: "0216 555 10 10" → boşluksuz 11 hane, 0 ile başlar
        RuleFor(x => x.Phone)
            .Must(BeValidPhone)
            .WithMessage("Telefon 0 ile başlayan 11 haneli olmalıdır (ör. 0216 555 10 10).");
    }

    internal static bool BeValidPhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return false;
        var digits = phone.Replace(" ", "");
        return digits.Length == 11 && digits[0] == '0' && digits.All(char.IsDigit);
    }
}
