using CargoTrack.Business.Reports;
using CargoTrack.DTO.Cargos;

namespace CargoTrack.Business.Dashboards;

// Faz 13.1: Admin Genel Bakış'ın SAF hesapları. DB'ye, saate, kullanıcıya dokunmaz → birim testle kilitlenir.
// Servis sadece SQL'den sayıları çeker, sonucu buradaki kurallarla şekillendirir.
public static class AdminDashboardMath
{
    public const int TrafficDayCount = 7;

    // Teslimat oranı: teslim / (teslim + iade). Payda 0 → null ("henüz sonuçlanmış kargo yok", %0 DEĞİL:
    // %0 "hepsi iade oldu" demektir, yanıltır). 4 basamağa yuvarlanır (0,8750 → ekranda %87,5).
    // Oran kuralı tek yerde: ReportMath.Ratio (Faz 13.2'de ortak hale getirildi).
    public static decimal? DeliveryRate(int delivered, int returned)
        => ReportMath.Ratio(delivered, delivered + returned);

    // Son N günün ilk günü (bugün dahil): 7 gün için bugün - 6.
    public static DateTime FirstDay(DateTime today, int dayCount = TrafficDayCount)
        => today.Date.AddDays(-(dayCount - 1));

    // SQL sadece hareket OLAN günleri döndürür (GROUP BY boş grup üretmez). Gün listesini C#'ta kurup
    // eksikleri 0 ile dolduruyoruz: grafikte "hiç kargo gelmeyen pazar" kaybolmasın, eksen kaymasın.
    // Aralık dışındaki tarihler yok sayılır; saat kısmı önemsiz (gün bazında eşleşir).
    public static List<DailyTrafficDto> BuildDailyTraffic(
        DateTime today,
        IEnumerable<KeyValuePair<DateTime, int>> accepted,
        IEnumerable<KeyValuePair<DateTime, int>> delivered,
        int dayCount = TrafficDayCount)
    {
        var acceptedByDay = SumByDay(accepted);
        var deliveredByDay = SumByDay(delivered);
        var first = FirstDay(today, dayCount);

        return Enumerable.Range(0, dayCount)
            .Select(i => first.AddDays(i))
            .Select(day => new DailyTrafficDto
            {
                Date = day,
                AcceptedCount = acceptedByDay.GetValueOrDefault(day),
                DeliveredCount = deliveredByDay.GetValueOrDefault(day)
            })
            .ToList();
    }

    private static Dictionary<DateTime, int> SumByDay(IEnumerable<KeyValuePair<DateTime, int>> rows)
        => rows.GroupBy(r => r.Key.Date)
               .ToDictionary(g => g.Key, g => g.Sum(r => r.Value));
}
