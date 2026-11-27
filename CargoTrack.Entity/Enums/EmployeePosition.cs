using System.ComponentModel.DataAnnotations;

namespace CargoTrack.Entity.Enums
{
    // [Display] = ekranda görünen Türkçe ad (dropdown ve listeler). DB'de sayı olarak durur.
    public enum EmployeePosition
    {
        [Display(Name = "Şube Müdürü")]
        BranchManager = 1,

        [Display(Name = "Şube Görevlisi")]
        Officer = 2,

        [Display(Name = "Kurye")]
        Courier = 3
    }
}
