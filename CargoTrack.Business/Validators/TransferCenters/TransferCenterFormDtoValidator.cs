using CargoTrack.DTO.TransferCenters;
using FluentValidation;

namespace CargoTrack.Business.Validators.TransferCenters;

public class TransferCenterFormDtoValidator : AbstractValidator<TransferCenterFormDto>
{
    public TransferCenterFormDtoValidator()
    {
        RuleFor(x => x.Code)
            .Matches(ValidationPatterns.Code)
            .WithMessage(ValidationPatterns.CodeMessage);
    }
}
