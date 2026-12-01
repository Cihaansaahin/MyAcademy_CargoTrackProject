namespace CargoTrack.Business.Deliveries;

// BAŞARISIZ TESLİM DENEMESİ kuralları TEK yerde (Faz 10). SAF: DB yok, saat yok → birim testli.
//
// DİKKAT, iki ayrı sayaç var, karıştırma:
//   - DeliveryCode.MaxFailedAttempts (5): AYNI kapıda yanlış KOD girme hakkı (kaba kuvvet engeli).
//   - DeliveryAttempts.MaxFailedAttempts (3): kuryenin kapıya kaç kez gidip TESLİM EDEMEDİĞİ (iş kuralı, iade sebebi).
// Biri güvenlik, biri operasyon kuralı. Aynı sabiti kullansaydık birini değiştirmek diğerini sessizce bozardı.
public static class DeliveryAttempts
{
    // Case: "Belirlenen başarısız deneme sayısı sonunda iade akışı başlatılır." Bizde 3.
    public const int MaxFailedAttempts = 3;

    // Bu kadar başarısız deneme olduysa kargo bir daha dağıtıma çıkmaz, iade yoluna girer (Faz 10.2).
    public static bool IsExhausted(int failedAttempts) => failedAttempts >= MaxFailedAttempts;

    public static int Remaining(int failedAttempts) => Math.Max(0, MaxFailedAttempts - failedAttempts);
}
