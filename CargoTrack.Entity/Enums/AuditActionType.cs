using System;
using System.ComponentModel.DataAnnotations;
using System.Collections.Generic;
using System.Text;

namespace CargoTrack.Entity.Enums
{
   // [Display] = İşlem Kayıtları ekranındaki Türkçe ad (Faz 13.3). DB'de sayı olarak durur.
   public enum AuditActionType
    {
        [Display(Name = "Oluşturma")]
        Create = 1,
        [Display(Name = "Güncelleme")]
        Update = 2,
        [Display(Name = "Silme")]
        Delete = 3,
        [Display(Name = "Durum değişikliği")]
        StatusChange = 4
    }
}
