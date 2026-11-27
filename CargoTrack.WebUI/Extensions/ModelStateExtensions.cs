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
}
