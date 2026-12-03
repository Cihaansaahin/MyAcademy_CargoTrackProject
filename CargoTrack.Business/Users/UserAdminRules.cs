namespace CargoTrack.Business.Users;

// FAZ 14.5b — hesap yönetiminin koruma kuralları. SAF: DB yok → birim testli. Servis bunları çağırır.
public static class UserAdminRules
{
    public const string SelfDeactivationMessage = "Kendi hesabınızı pasifleştiremezsiniz.";
    public const string LastAdminMessage = "Sistemde aktif başka yönetici yok: son yönetici pasifleştirilemez.";

    // Pasifleştirme serbest mi? Dönüş: hata mesajı ya da null.
    // - Kendi hesabı: yönetici yanlışlıkla kendini dışarıda bırakmasın.
    // - Son yönetici: hedef Admin ise, ONUN DIŞINDA en az bir aktif Admin kalmalı. Yoksa sistemi yönetecek kimse kalmaz
    //   (yeni Admin ancak veritabanına elle müdahaleyle açılabilir).
    //   Not: işlemi yapan aktif bir Admin olduğu için normalde bu sayı ≥ 1'dir; kural, işlemi yapanın hesabı
    //   tam o anda pasif yapılmışsa (cookie'si henüz düşmemişse) devreye giren ikinci kilittir.
    public static string? CheckDeactivate(int actorUserId, int targetUserId, bool targetIsAdmin, int otherActiveAdminCount)
    {
        if (actorUserId == targetUserId)
            return SelfDeactivationMessage;

        if (targetIsAdmin && otherActiveAdminCount < 1)
            return LastAdminMessage;

        return null;
    }

    // Kilitli mi? Identity'de kilit = LockoutEnd gelecekte. Geçmişte kalan LockoutEnd kilit değildir.
    public static bool IsLocked(DateTimeOffset? lockoutEnd, DateTimeOffset now) => lockoutEnd is { } end && end > now;
}
