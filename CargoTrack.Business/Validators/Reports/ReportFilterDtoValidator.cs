using CargoTrack.Business.Reports;
using CargoTrack.DTO.Reports;
using FluentValidation;

namespace CargoTrack.Business.Validators.Reports;

// Rapor aralığı kuralları. "Bugün" TimeProvider'dan (testte sabit saat verilebilir).
// Bitiş tarihinin gelecekte olması HATA değil: ReportMath.Normalize bugüne kırpar.
// Personel raporunun filtresi (EmployeeReportFilterDto) bundan türediği için aynı validator onu da doğrular.
public class ReportFilterDtoValidator : AbstractValidator<ReportFilterDto>
{
    public ReportFilterDtoValidator(TimeProvider timeProvider)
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
            .WithMessage($"Rapor aralığı en fazla {ReportMath.MaxDayCount} gün olabilir.")
            .WithName("Tarih aralığı");
    }
}
