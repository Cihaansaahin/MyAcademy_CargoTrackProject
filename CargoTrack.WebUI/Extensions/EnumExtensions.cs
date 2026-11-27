using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace CargoTrack.WebUI.Extensions;

public static class EnumExtensions
{
    // [Display(Name = "Kurye")] varsa onu, yoksa enum adını döndürür (listelerde Türkçe görünsün)
    public static string GetDisplayName(this Enum value)
        => value.GetType()
                .GetMember(value.ToString())
                .FirstOrDefault()?
                .GetCustomAttribute<DisplayAttribute>()?
                .GetName()
           ?? value.ToString();

    // [Flags] değer (Sigorta | İmzalı teslim = 9) için: "Sigorta, İmzalı teslim"
    public static string GetFlagsDisplayName<TEnum>(this TEnum value, string none = "-") where TEnum : struct, Enum
    {
        var names = Enum.GetValues<TEnum>()
            .Where(f => Convert.ToInt64(f) != 0 && value.HasFlag(f))
            .Select(f => f.GetDisplayName())
            .ToList();
        return names.Count == 0 ? none : string.Join(", ", names);
    }
}
