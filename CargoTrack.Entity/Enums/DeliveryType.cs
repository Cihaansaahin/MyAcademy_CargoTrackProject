using System.ComponentModel.DataAnnotations;

namespace CargoTrack.Entity.Enums
{
    public enum DeliveryType
    {
        [Display(Name = "Standart")]
        Standard = 1,

        [Display(Name = "Ekspres")]
        Express = 2
    }
}
