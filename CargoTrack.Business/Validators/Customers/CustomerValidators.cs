using CargoTrack.DTO.Customers;
using FluentValidation;

namespace CargoTrack.Business.Validators.Customers;

public class CustomerFormDtoValidator : AbstractValidator<CustomerFormDto>
{
    public CustomerFormDtoValidator()
    {
        RuleFor(x => x.Phone)
            .Matches(ValidationPatterns.MobilePhone)
            .WithMessage(ValidationPatterns.MobilePhoneMessage);
    }
}

public class AddressFormDtoValidator : AbstractValidator<AddressFormDto>
{
    public AddressFormDtoValidator()
    {
        RuleFor(x => x.PostalCode)
            .Matches(@"^\d{5}$")
            .When(x => !string.IsNullOrWhiteSpace(x.PostalCode))
            .WithMessage("Posta kodu 5 haneli olmalıdır.");
    }
}
