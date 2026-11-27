using System.ComponentModel.DataAnnotations;

namespace CargoTrack.Entity.Enums
{
    // DB'de sayı olarak durur; [Display] ekranda görünen Türkçe ad.
    public enum CargoStatus
    {
        [Display(Name = "Oluşturuldu")]
        Created = 1,

        [Display(Name = "Gönderici şubesinde")]
        AtOriginBranch = 2,

        [Display(Name = "Transfer merkezinde")]
        AtTransferCenter = 3,

        [Display(Name = "Varış şubesinde")]
        AtDestinationBranch = 4,

        [Display(Name = "Dağıtıma çıktı")]
        OutForDelivery = 5,

        [Display(Name = "Teslim edildi")]
        Delivered = 6,   // Faz 7.3: "Delivery" → "Delivered" (sayı aynı, DB etkilenmez)

        [Display(Name = "Teslim edilemedi")]
        DeliveryFailed = 7,

        [Display(Name = "İade sürecinde")]
        ReturnInProcess = 8,

        [Display(Name = "Göndericiye iade edildi")]
        ReturnedToSender = 9
    }
}
