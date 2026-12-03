using CargoTrack.DTO.Reports;

namespace CargoTrack.Business.Reports;

// Faz 13.2: raporların SAF hesapları (aralık, oran, ortalama, süre metni). DB'ye ve saate dokunmaz:
// "bugün" parametreyle gelir → birim testle kilitlenir.
public static class ReportMath
{
    public const int DefaultDayCount = 30;
    public const int MaxDayCount = 366;   // artık yıl dahil tam bir yıl

    // Formdan gelen aralığı rapor aralığına çevirir:
    // - To boş → bugün; To gelecekte → bugüne KIRPILIR (henüz yaşanmamış gün ortalamayı düşürmesin)
    // - From boş → To'dan geriye 30 gün (To dahil)
    // - Saat kısmı atılır (gün bazında çalışırız)
    // Aralığın geçerliliğini (From ≤ To, en fazla 366 gün) validator kontrol eder; burası sadece normalleştirir.
    public static ReportPeriodDto Normalize(DateTime? from, DateTime? to, DateTime today)
    {
        today = today.Date;
        var end = to?.Date ?? today;
        if (end > today)
            end = today;

        var start = from?.Date ?? end.AddDays(-(DefaultDayCount - 1));

        return new ReportPeriodDto
        {
            From = start,
            To = end,
            DayCount = DayCount(start, end)
        };
    }

    // İki uç da dahil gün sayısı: 1–1 Aralık = 1 gün, 1–30 Kasım = 30 gün.
    public static int DayCount(DateTime from, DateTime to) => (to.Date - from.Date).Days + 1;

    // Oran (0–1): pay / payda. Payda 0 → null: "ölçülecek bir şey yok" ile "%0" aynı şey değil.
    // 4 basamak: ekranda P1 ile %87,5 gibi görünür.
    public static decimal? Ratio(int numerator, int denominator)
        => denominator <= 0 ? null : Math.Round((decimal)numerator / denominator, 4);

    // Günlük ortalama (2 basamak). Gün sayısı 0 olamaz ama savunmacı: 0 → 0.
    public static decimal DailyAverage(int count, int dayCount)
        => dayCount <= 0 ? 0 : Math.Round((decimal)count / dayCount, 2);

    // Ortalama teslimat süresi metni: 53,6 saat → "2 gün 6 saat". En yakın saate yuvarlanır.
    public static string FormatDuration(double? hours)
    {
        if (hours is null)
            return "-";

        var total = (int)Math.Round(hours.Value, MidpointRounding.AwayFromZero);
        if (total <= 0)
            return "1 saatten az";

        var days = total / 24;
        var rest = total % 24;
        return (days, rest) switch
        {
            (0, _) => $"{rest} saat",
            (_, 0) => $"{days} gün",
            _ => $"{days} gün {rest} saat"
        };
    }
}
