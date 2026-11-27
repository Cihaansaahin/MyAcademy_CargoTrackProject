using Microsoft.AspNetCore.Mvc.ModelBinding;
using System.Globalization;

namespace CargoTrack.WebUI.ModelBinding;

// KÜLTÜR TUZAĞI: Sunucu tr-TR çalışıyor. tr-TR'de "." binlik ayracıdır, "," ondalık.
// <input type="number"> tarayıcıdan HER ZAMAN "2.5" gönderir → varsayılan binder bunu 25 okur!
// Hata vermez, sessizce 10 kat ağır kargo = 10 kat yanlış fiyat (sessiz felaket).
// Bu binder hem "2.5" hem "2,5" kabul eder; binlik ayracı kabul etmez (1.000 → geçersiz).
public class InvariantDecimalModelBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        var valueResult = bindingContext.ValueProvider.GetValue(bindingContext.ModelName);
        if (valueResult == ValueProviderResult.None)
            return Task.CompletedTask;

        bindingContext.ModelState.SetModelValue(bindingContext.ModelName, valueResult);

        var raw = valueResult.FirstValue?.Trim();
        if (string.IsNullOrEmpty(raw))
        {
            // decimal? ise boş = null; decimal ise "zorunlu" hatasını [Range]/validator verir
            if (bindingContext.ModelMetadata.IsReferenceOrNullableType)
                bindingContext.Result = ModelBindingResult.Success(null);
            return Task.CompletedTask;
        }

        if (decimal.TryParse(raw.Replace(',', '.'),
                NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out var value))
        {
            bindingContext.Result = ModelBindingResult.Success(value);
        }
        else
        {
            bindingContext.ModelState.TryAddModelError(bindingContext.ModelName,
                $"{bindingContext.ModelMetadata.DisplayName ?? bindingContext.ModelName} sayı olmalıdır.");
        }

        return Task.CompletedTask;
    }
}

public class InvariantDecimalModelBinderProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext context)
        => context.Metadata.UnderlyingOrModelType == typeof(decimal) ? new InvariantDecimalModelBinder() : null;
}
