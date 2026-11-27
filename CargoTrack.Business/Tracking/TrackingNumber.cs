using System.Text.RegularExpressions;

namespace CargoTrack.Business.Tracking;

// Takip numarası biçimi: MYC-2026-849251 (case'teki örnek). Biçim kuralları TEK yerde.
public static partial class TrackingNumber
{
    public const string Prefix = "MYC";
    public const int MinSequence = 100_000;   // 6 hane, başta 0 yok (telefonda okurken karışmasın)
    public const int MaxSequence = 999_999;

    public static string Create(int year, int sequence)
    {
        if (sequence is < MinSequence or > MaxSequence)
            throw new ArgumentOutOfRangeException(nameof(sequence));

        return $"{Prefix}-{year:0000}-{sequence}";
    }

    // Herkese açık takip ekranı (Faz 11) bunu kullanacak: biçimi bozuk girdi DB'ye hiç gitmez.
    public static bool IsValid(string? value)
        => value is not null && Pattern().IsMatch(value);

    // Kullanıcı " myc-2026-849251 " yazabilir → kırp + büyük harf
    public static string Normalize(string value) => value.Trim().ToUpperInvariant();

    [GeneratedRegex(@"^MYC-\d{4}-[1-9]\d{5}$")]
    private static partial Regex Pattern();
}
