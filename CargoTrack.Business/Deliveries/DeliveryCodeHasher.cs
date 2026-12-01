using System.Security.Cryptography;
using System.Text;

namespace CargoTrack.Business.Deliveries;

// Teslim kodunu DB'de korumak için ANAHTARLI hash (HMAC-SHA256).
//
// Neden düz SHA-256 değil? 6 haneli kodun sadece 1 milyon ihtimali var: DB'yi çalan biri hepsini
// hash'leyip karşılaştırır, bir saniye bile sürmez. HMAC'te hash'i üretmek için GİZLİ ANAHTAR gerekir;
// anahtar DB'de değil User Secrets'ta (Production'da ortam değişkeni / Key Vault). DB tek başına yetmez.
//
// Neden PasswordHasher (PBKDF2) değil? Yavaş hash bile 1 milyon denemede dayanmaz (tuzsuz alan çok küçük);
// burada korumayı yavaşlık değil, saldırganın elinde olmayan anahtar sağlıyor.
public sealed class DeliveryCodeHasher
{
    public const int MinKeyBytes = 32; // HMAC-SHA256 için önerilen: hash boyu kadar (256 bit)

    private readonly byte[] _key;

    public DeliveryCodeHasher(string base64Key)
    {
        if (string.IsNullOrWhiteSpace(base64Key))
            throw new InvalidOperationException("Teslim kodu anahtarı (DeliveryCode:HmacKey) boş.");

        byte[] key;
        try
        {
            key = Convert.FromBase64String(base64Key);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException("Teslim kodu anahtarı (DeliveryCode:HmacKey) Base64 biçiminde olmalı.");
        }

        // Kısa anahtar = tahmin edilebilir anahtar → sessizce zayıf çalışmak yerine açılışta patla.
        if (key.Length < MinKeyBytes)
            throw new InvalidOperationException($"Teslim kodu anahtarı en az {MinKeyBytes} bayt olmalı.");

        _key = key;
    }

    // Sonuç: 64 hex karakter (32 bayt). Aynı kod + aynı anahtar → hep aynı sonuç (doğrulama bu sayede yapılır).
    public string Hash(string code)
    {
        if (!DeliveryCode.IsValidFormat(code))
            throw new ArgumentException("Teslim kodu 6 haneli rakam olmalı.", nameof(code));

        return Convert.ToHexString(HMACSHA256.HashData(_key, Encoding.ASCII.GetBytes(code)));
    }

    // Girilen kodu hash'leyip saklananla karşılaştırır. Biçimi bozuk girdi / saklı hash yok → false (patlamaz).
    public bool Verify(string? code, string? storedHash)
    {
        if (!DeliveryCode.IsValidFormat(code) || string.IsNullOrEmpty(storedHash))
            return false;

        byte[] stored;
        try
        {
            stored = Convert.FromHexString(storedHash);
        }
        catch (FormatException)
        {
            return false;
        }

        var computed = HMACSHA256.HashData(_key, Encoding.ASCII.GetBytes(code!));

        // FixedTimeEquals: "==" ilk farklı baytta durur; cevap süresinden kaç baytın tuttuğu ölçülebilir
        // (timing attack). Sabit süreli karşılaştırma bu ipucunu vermez. Gizli değer karşılaştırmasında alışkanlık.
        return CryptographicOperations.FixedTimeEquals(computed, stored);
    }
}
