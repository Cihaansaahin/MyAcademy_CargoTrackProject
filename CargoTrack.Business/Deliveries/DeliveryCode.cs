using System.Globalization;
using System.Security.Cryptography;

namespace CargoTrack.Business.Deliveries;

// Teslim kodu kuralları TEK yerde (TrackingNumber ile aynı fikir). SAF: DB yok, saat yok → birim testli.
// Klasör adı "Deliveries": "Delivery" olsaydı CargoTrack.Business.Delivery namespace'i
// Delivery entity'sinin adını gölgelerdi (CargoService'te "new Delivery" derleme hatası).
public static class DeliveryCode
{
    public const int Length = 6;

    // 6 hane = 1.000.000 ihtimal. 5 yanlışta kilit → tahminle geçme şansı 5 / 1.000.000.
    public const int MaxFailedAttempts = 5;

    // Kilit kuralı tek yerde: hem teslim metodu hem ekran (kalan hak, "kilitli" uyarısı) bunu kullanır.
    public static bool IsLocked(int failedAttempts) => failedAttempts >= MaxFailedAttempts;

    public static int RemainingAttempts(int failedAttempts) => Math.Max(0, MaxFailedAttempts - failedAttempts);

    // NEDEN RandomNumberGenerator? Kod bir tür tek kullanımlık şifre. System.Random tahmin edilebilir;
    // kriptografik kaynak edilemez. 0 dahil: "004512" geçerli (takip no'nun aksine baş sıfır sorun değil,
    // çünkü D6 ile her zaman 6 hane yazılır ve kullanıcı kodu metin olarak okur).
    public static string Generate()
        => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);

    // Tam 6 ASCII rakam. char.IsDigit DEĞİL: o Arapça "١٢٣" gibi rakamları da kabul eder.
    public static bool IsValidFormat(string? code)
        => code is not null && code.Length == Length && code.All(char.IsAsciiDigit);
}
