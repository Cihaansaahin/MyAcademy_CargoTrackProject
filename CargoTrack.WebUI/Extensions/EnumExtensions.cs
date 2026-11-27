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
}
