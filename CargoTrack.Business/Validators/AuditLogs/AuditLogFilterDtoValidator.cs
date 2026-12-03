using CargoTrack.Business.Reports;
using CargoTrack.DTO.AuditLogs;
using FluentValidation;

namespace CargoTrack.Business.Validators.AuditLogs;

// İşlem Kayıtları filtresi. Tarih kuralları rapor filtresiyle aynı (aynı mesajlar, aynı normalizasyon).
// EntityId tek başına verilemez: "5 numaralı kayıt" hangi tablonun 5'i? (Kargo 5 mi, şube 5 mi)
// Ayrıca index (EntityName, EntityId) bileşik: sadece EntityId ile arama index'i kullanamaz, tabloyu tarar.
public class AuditLogFilterDtoValidator : AbstractValidator<AuditLogFilterDto>
{
    public AuditLogFilterDtoValidator(TimeProvider timeProvider)
    {
        DateTime Today() => timeProvider.GetLocalNow().DateTime.Date;

        RuleFor(x => x.From)
            .Must(from => from!.Value.Date <= Today())
            .When(x => x.From.HasValue)
            .WithMessage("Başlangıç tarihi bugünden sonra olamaz.");

        RuleFor(x => x)
            .Must(x => x.From!.Value.Date <= x.To!.Value.Date)
            .When(x => x.From.HasValue && x.To.HasValue)
            .WithMessage("Başlangıç tarihi bitiş tarihinden sonra olamaz.")
            .WithName("Tarih aralığı");

        RuleFor(x => x)
            .Must(x => ReportMath.Normalize(x.From, x.To, Today()).DayCount <= ReportMath.MaxDayCount)
            .When(x => !(x.From.HasValue && x.To.HasValue && x.From.Value.Date > x.To.Value.Date))
            .WithMessage($"Tarih aralığı en fazla {ReportMath.MaxDayCount} gün olabilir.")
            .WithName("Tarih aralığı");

        RuleFor(x => x.ActionType).IsInEnum().When(x => x.ActionType.HasValue).WithMessage("Geçersiz işlem türü.");

        RuleFor(x => x.UserName).MaximumLength(256).WithMessage("Kullanıcı araması en fazla 256 karakter olabilir.");
        RuleFor(x => x.EntityName).MaximumLength(100).WithMessage("Kayıt türü en fazla 100 karakter olabilir.");

        RuleFor(x => x.EntityId)
            .GreaterThan(0).When(x => x.EntityId.HasValue).WithMessage("Kayıt numarası pozitif olmalıdır.");
        RuleFor(x => x.EntityName)
            .NotEmpty().When(x => x.EntityId.HasValue)
            .WithMessage("Kayıt numarasıyla aramak için kayıt türünü de seçin.");
    }
}
