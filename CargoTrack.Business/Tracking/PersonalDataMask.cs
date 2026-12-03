using System.Globalization;

namespace CargoTrack.Business.Tracking;

// Herkese açık takip ekranı (Faz 11) için kişisel veri maskeleme.
// SAF sınıf: DB yok, saat yok → birim testli. Maskeleme kuralı TEK yerde.
public static class PersonalDataMask
{
    // Yıldız sayısı SABİT: "M*****" gibi uzunluğu koruyan maske adın kaç harf olduğunu sızdırır
    // (takip no'yu bilen, "Mehmet mi Mert mi?" sorusunu daraltabilir).
    public const string Hidden = "***";

    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");

    // "Murat", "Yücedağ"   → "M*** Y***"
    // "Ayşe Nur", "Kaya"   → "A*** N*** K***"
    // "ismail", "çelik"    → "İ*** Ç***"   (Türkçe büyük harf: i → İ)
    // boş / null           → "***"
    public static string MaskName(string? firstName, string? lastName)
    {
        var words = $"{firstName} {lastName}"
            .Split(default(char[]), StringSplitOptions.RemoveEmptyEntries);

        if (words.Length == 0)
            return Hidden;

        return string.Join(' ', words.Select(w => char.ToUpper(w[0], Turkish) + Hidden));
    }
}
