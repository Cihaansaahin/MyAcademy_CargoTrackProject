using CargoTrack.Business.Exceptions;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace CargoTrack.WebUI.Extensions;

public static class ModelStateExtensions
{
    // Servisten gelen iş hatasını formun üstündeki özet alanına taşı (form verisi kaybolmaz)
    public static void AddBusinessError(this ModelStateDictionary modelState, BusinessException ex)
    {
        if (ex is ValidationFailedException validation)
        {
            foreach (var error in validation.Errors)
                modelState.AddModelError(string.Empty, error);
        }
        else
        {
            modelState.AddModelError(string.Empty, ex.Message);
        }
    }

    // PRG ile geri dönülen küçük formlar (detay sayfasındaki hareket/düzeltme) hatayı TempData'ya tek satır yazar.
    // [StringLength] gibi model doğrulama hataları servise hiç gitmeden buradan döner.
    // (Servis hatası için ex.Message yeterli: ValidationFailedException mesajı zaten tüm hataları birleştirir.)
    public static string ToErrorSummary(this ModelStateDictionary modelState)
        => string.Join(" ", modelState.Values
            .SelectMany(v => v.Errors)
            .Select(e => string.IsNullOrEmpty(e.ErrorMessage) ? "Geçersiz değer." : e.ErrorMessage)
            .Distinct());
}
