using CargoTrack.Entity.Enums;
using static CargoTrack.Entity.Enums.CargoStatus;

namespace CargoTrack.Business.StateMachine;

// KARGO DURUM MAKİNESİNİN KALBİ — SAF FONKSİYONLAR.
// Sadece "hangi durumdan hangisine gidilebilir?" sorusunu cevaplar.
// Veritabanı, kullanıcı, şube bilgisi YOK → birim testle her geçiş denenebilir (CargoTrack.Business.Tests).
// "Kim yapabilir, kargo şu an nerede?" gibi bağlam kuralları CargoService.ChangeStatusAsync'te.
public static class CargoStateMachine
{
    // Metro hattı: her istasyondan sadece komşu istasyonlara gidilir.
    // Listede olmayan her geçiş YASAK (beyaz liste). Kara liste olsaydı yeni bir durum eklendiğinde
    // her yere serbestçe gidilebilirdi; beyaz listede unutulan geçiş sadece "yapılamaz" olur (gürültülü).
    private static readonly IReadOnlyDictionary<CargoStatus, CargoStatus[]> Transitions =
        new Dictionary<CargoStatus, CargoStatus[]>
        {
            [Created]             = [AtOriginBranch],
            [AtOriginBranch]      = [AtTransferCenter, AtDestinationBranch], // ikincisi: TM atlama, sadece aynı il
            [AtTransferCenter]    = [AtTransferCenter, AtDestinationBranch], // TM → TM aktarma veya varış şubesine
            [AtDestinationBranch] = [OutForDelivery],
            [OutForDelivery]      = [Delivered, DeliveryFailed],
            [DeliveryFailed]      = [OutForDelivery, ReturnInProcess],       // yeniden dağıtım veya iade
            [ReturnInProcess]     = [ReturnedToSender],
            [Delivered]           = [],                                      // son durum
            [ReturnedToSender]    = []                                       // son durum
        };

    // ÖZEL KAPILAR: bu hedeflere genel hareket ekranından gidilemez, her birinin kendi iş kuralı var.
    // Teslim edildi → teslim kodu doğrulanmadan olmaz (Faz 9). Teslim edilemedi → neden zorunlu (Faz 10).
    // İade → deneme sayısı kuralı (Faz 10). Kuralın TEK kapısı olsun diye genel yol bunları reddeder.
    private static readonly HashSet<CargoStatus> SpecialGateTargets =
        [Delivered, DeliveryFailed, ReturnInProcess, ReturnedToSender];

    // Tabloya göre geçiş mümkün mü? (Kimin yaptığına bakmaz.)
    // isSameCity: çıkış ve varış şubesi aynı ilde mi → sadece o zaman TM atlanabilir (Faz 8 kararı).
    public static bool CanTransition(CargoStatus from, CargoStatus to, bool isSameCity)
    {
        if (!GetTargets(from).Contains(to))
            return false;

        if (from == AtOriginBranch && to == AtDestinationBranch)
            return isSameCity;

        return true;
    }

    // Ekrandaki "sonraki durum" seçenekleri. includeSpecialGates = false → sadece genel hareket ekranının seçenekleri.
    public static IReadOnlyList<CargoStatus> GetNextStatuses(CargoStatus from, bool isSameCity, bool includeSpecialGates = false)
        => GetTargets(from)
            .Where(to => CanTransition(from, to, isSameCity))
            .Where(to => includeSpecialGates || !RequiresSpecialGate(to))
            .ToList();

    public static bool RequiresSpecialGate(CargoStatus to) => SpecialGateTargets.Contains(to);

    public static bool IsTerminal(CargoStatus status) => GetTargets(status).Length == 0;

    // Tabloda olmayan durum (ör. veritabanında elle yazılmış 99) → sessizce "geçilemez" demek yerine patla.
    private static CargoStatus[] GetTargets(CargoStatus from)
        => Transitions.TryGetValue(from, out var targets)
            ? targets
            : throw new ArgumentOutOfRangeException(nameof(from), from, "Durum makinesinde tanımsız kargo durumu.");
}
