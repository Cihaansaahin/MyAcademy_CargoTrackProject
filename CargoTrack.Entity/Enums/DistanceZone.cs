using System.ComponentModel.DataAnnotations;

namespace CargoTrack.Entity.Enums
{
    public enum DistanceZone
    {
        [Display(Name = "Şehir içi")]
        SameCity = 1,        // Aynı il

        [Display(Name = "Bölge içi")]
        SameRegion = 2,      // Aynı bölge, farklı il

        [Display(Name = "Bölgeler arası")]
        DifferentRegion = 3  // Farklı bölge
    }
}
