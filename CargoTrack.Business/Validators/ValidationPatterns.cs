namespace CargoTrack.Business.Validators;

// Birden fazla validator'da kullanılan desenler tek yerde (kural değişirse her yerde birlikte değişsin)
public static class ValidationPatterns
{
    // Teslimat kodu SMS'le gidecek (Faz 9): cep telefonu, 05XXXXXXXXX
    public const string MobilePhone = @"^05\d{9}$";
    public const string MobilePhoneMessage = "Telefon 05XXXXXXXXX biçiminde, 11 haneli cep telefonu olmalıdır.";

    // Şube / TM kodu: URL, rapor, barkod dostu (IST-KAD, TM-ANK)
    public const string Code = @"^[A-Za-z0-9-]+$";
    public const string CodeMessage = "Kod sadece İngilizce harf, rakam ve tire (-) içerebilir.";
}
