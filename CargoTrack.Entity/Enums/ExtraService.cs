using System.ComponentModel.DataAnnotations;

namespace CargoTrack.Entity.Enums
{
    // [Flags]: değerler 2'nin kuvvetleri → birden fazla hizmet tek sayıda tutulur.
    // Sigorta + İmzalı teslim = 1 | 8 = 9. DB'de tek int kolon, ara tablo gerekmez.
    [Flags]
    public enum ExtraService
    {
        None = 0,

        [Display(Name = "Sigorta")]
        Insurance = 1,

        [Display(Name = "Kırılacak eşya")]
        Fragile = 2,

        [Display(Name = "SMS bilgilendirme")]
        SmsNotification = 4,

        [Display(Name = "İmzalı teslim")]
        SignatureRequired = 8
    }
}
