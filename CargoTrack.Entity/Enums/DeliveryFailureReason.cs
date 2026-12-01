using System.ComponentModel.DataAnnotations;

namespace CargoTrack.Entity.Enums
{
    // Teslim edilememe nedeni (Faz 10). DB'de sayı olarak durur; [Display] ekranda ve hareket açıklamasında görünen ad.
    // Faz 10: "WrongAdress" yazım hatası "WrongAddress" yapıldı (sayı aynı → DB etkilenmez, migration gerekmez).
    public enum DeliveryFailureReason
    {
        [Display(Name = "Adres hatalı / bulunamadı")]
        WrongAddress = 1,

        [Display(Name = "Alıcı adreste yok")]
        RecipientNotFound = 2,

        [Display(Name = "Kargo hasarlı")]
        Damaged = 3,

        [Display(Name = "Alıcı teslim almayı reddetti")]
        Refused = 4,

        [Display(Name = "Diğer")]
        Other = 99
    }
}
