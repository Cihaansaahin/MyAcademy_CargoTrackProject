using CargoTrack.Business.Exceptions;
using FluentValidation;

namespace CargoTrack.Business.Extensions;

public static class ValidationExtensions
{
    // Servislerin ilk satırı: kural ihlali varsa iş hiç başlamaz.
    public static async Task ValidateOrThrowAsync<T>(this IValidator<T> validator, T instance)
    {
        var result = await validator.ValidateAsync(instance);
        if (!result.IsValid)
            throw new ValidationFailedException(
                result.Errors.Select(e => e.ErrorMessage).Distinct().ToList());
    }
}
