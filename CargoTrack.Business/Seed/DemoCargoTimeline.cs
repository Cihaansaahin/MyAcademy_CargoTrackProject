using CargoTrack.Business.Deliveries;
using CargoTrack.Business.Sla;
using CargoTrack.Business.StateMachine;
using CargoTrack.Entity.Enums;

namespace CargoTrack.Business.Seed;

// Demo kargonun "bugün nerede duruyor" senaryosu. Gecikme ayrı senaryo DEĞİL:
// aktif bir kargo, kabul tarihi yeterince eskiyse (tahmini teslim < bugün) kendiliğinden gecikmiş olur.
public enum DemoScenario
{
    AcceptedToday,              // Oluşturuldu
    WaitingAtOriginBranch,      // Gönderici şubesinde
    InTransferCenter,           // Transfer merkezinde (rotanın son TM'si)
    AtDestinationBranch,        // Varış şubesinde
    OutForDelivery,             // Dağıtımda
    WaitingRedispatch,          // 1 başarısız deneme, yeniden dağıtım bekliyor
    ReturnInProcess,            // 3 başarısız deneme → otomatik iade, iade sürecinde
    ReturnedToSender,           // iade tamamlandı
    DeliveredOnTime,
    DeliveredLate,
    DeliveredAfterOneFailure,
    DeliveredAfterTwoFailures
}

// Kargonun izlediği yol. Aynı il → TM atlanabilir (durum makinesinin isSameCity kuralı).
public enum DemoRoute
{
    SameCityDirect,             // çıkış şubesi → varış şubesi
    ViaOneTransferCenter,       // iki şube aynı TM'ye bağlı
    ViaTwoTransferCenters       // çıkış TM → varış TM aktarması (Admin işi)
}

// Bir adımın yeri: seeder bunu gerçek şube / TM / personel Id'sine çevirir.
public enum DemoLocation
{
    OriginBranch,
    OriginTransferCenter,
    DestinationTransferCenter,
    DestinationBranch
}

public sealed record DemoStep(
    CargoStatus Status,
    DateTime At,
    DemoLocation Location,
    int? AttemptNumber = null,
    DeliveryFailureReason? FailureReason = null);

public sealed record DemoCargoPlan(DateTime AcceptedAt, DateTime EstimatedDeliveryDate, IReadOnlyList<DemoStep> Steps)
{
    public CargoStatus FinalStatus => Steps[^1].Status;
    public int FailedAttempts => Steps.Count(s => s.Status == CargoStatus.DeliveryFailed);
    public DateTime? DeliveredAt => Steps.LastOrDefault(s => s.Status == CargoStatus.Delivered)?.At;
    public DateTime LastStepAt => Steps[^1].At;
}

// DEMO KARGONUN ZAMAN ÇİZELGESİ — SAF FONKSİYONLAR (DB yok, saat yok: "şimdi" parametre).
// Neden ayrı ve saf? Demo verisi "gerçek kurallarla" üretilsin: tahmini teslim DeliverySlaCalculator'dan,
// her geçiş CargoStateMachine'den, iade eşiği DeliveryAttempts'ten. Kural değişirse demo da değişir
// (ya da planlayıcı patlar), sessizce kurala aykırı veri üretmez. Ve haftanın her günü için birim testli.
public static class DemoCargoTimeline
{
    // Sahadaki sabit saatler (şube rutini)
    private static readonly TimeSpan DispatchTime = new(9, 0, 0);
    private static readonly TimeSpan DeliveredTime = new(14, 0, 0);
    private static readonly TimeSpan FailedTime = new(16, 30, 0);
    private static readonly TimeSpan BranchArrivalTime = new(7, 30, 0);
    private static readonly TimeSpan CenterTransferTime = new(3, 0, 0);
    private static readonly TimeSpan ReturnHandOverTime = new(11, 0, 0);

    private static readonly DeliveryFailureReason[] DefaultFailureReasons =
        [DeliveryFailureReason.RecipientNotFound, DeliveryFailureReason.WrongAddress, DeliveryFailureReason.RecipientNotFound];

    // "N gün önce saat HH:mm". Bugün için saat henüz gelmediyse (sabah açılış) kabulü 2 saat öncesine çeker:
    // gelecekte kabul edilmiş kargo olmaz.
    public static DateTime ResolveAcceptedAt(DateTime now, int daysAgo, TimeSpan timeOfDay)
    {
        if (daysAgo < 0)
            throw new ArgumentOutOfRangeException(nameof(daysAgo));

        var candidate = now.Date.AddDays(-daysAgo).Add(timeOfDay);
        return candidate > now.AddMinutes(-30) ? now.AddHours(-2) : candidate;
    }

    public static bool IsTerminal(DemoScenario scenario) => scenario is
        DemoScenario.ReturnedToSender or DemoScenario.DeliveredOnTime or DemoScenario.DeliveredLate
        or DemoScenario.DeliveredAfterOneFailure or DemoScenario.DeliveredAfterTwoFailures;

    public static DemoCargoPlan Build(
        DemoScenario scenario, DemoRoute route, DistanceZone zone, DeliveryType deliveryType,
        DateTime acceptedAt, DateTime now, IReadOnlyList<DeliveryFailureReason>? failureReasons = null)
    {
        if (acceptedAt > now)
            throw new InvalidOperationException("Demo kargo gelecekte kabul edilemez.");

        var isSameCity = zone == DistanceZone.SameCity;
        if (route == DemoRoute.SameCityDirect && !isSameCity)
            throw new InvalidOperationException("Transfer merkezi sadece aynı ilde atlanabilir.");

        // Müşteriye verilen söz, kargo kabulündeki gerçek kuraldan
        var eta = DeliverySlaCalculator.CalculateEstimatedDeliveryDate(acceptedAt, zone, deliveryType);
        var reasons = failureReasons is { Count: > 0 } ? failureReasons : DefaultFailureReasons;

        var steps = new List<DemoStep>
        {
            new(CargoStatus.Created, acceptedAt, DemoLocation.OriginBranch),
            new(CargoStatus.AtOriginBranch, acceptedAt.AddMinutes(45), DemoLocation.OriginBranch)
        };

        if (route != DemoRoute.SameCityDirect)
        {
            steps.Add(new(CargoStatus.AtTransferCenter, acceptedAt.AddHours(5), DemoLocation.OriginTransferCenter));
            if (route == DemoRoute.ViaTwoTransferCenters)
                steps.Add(new(CargoStatus.AtTransferCenter, acceptedAt.Date.AddDays(1).Add(CenterTransferTime), DemoLocation.DestinationTransferCenter));
        }

        // Varış şubesine ulaşma ve ilk dağıtım günü.
        // Geç teslim: kargo TM'de bekletilmiş gibi, tahmini teslimden 2 gün sonra şubeye ulaşır.
        var arrivalAt = route == DemoRoute.SameCityDirect
            ? acceptedAt.AddHours(4)
            : acceptedAt.Date.AddDays(1).Add(BranchArrivalTime);

        DateTime dispatchDay;
        if (scenario == DemoScenario.DeliveredLate)
        {
            dispatchDay = BusinessDayOnOrAfter(eta.AddDays(2));
            arrivalAt = dispatchDay.Add(BranchArrivalTime);
        }
        else
        {
            dispatchDay = BusinessDayOnOrAfter(arrivalAt.Date);
            if (dispatchDay.Add(DispatchTime) <= arrivalAt)
                dispatchDay = NextBusinessDay(dispatchDay);
        }

        steps.Add(new(CargoStatus.AtDestinationBranch, arrivalAt, DemoLocation.DestinationBranch));

        var failures = scenario switch
        {
            DemoScenario.WaitingRedispatch or DemoScenario.DeliveredAfterOneFailure => 1,
            DemoScenario.DeliveredAfterTwoFailures => 2,
            DemoScenario.ReturnInProcess or DemoScenario.ReturnedToSender => DeliveryAttempts.MaxFailedAttempts,
            _ => 0
        };

        var day = dispatchDay;
        for (var attempt = 1; attempt <= failures; attempt++)
        {
            steps.Add(new(CargoStatus.OutForDelivery, day.Add(DispatchTime), DemoLocation.DestinationBranch));
            steps.Add(new(CargoStatus.DeliveryFailed, day.Add(FailedTime), DemoLocation.DestinationBranch,
                attempt, reasons[(attempt - 1) % reasons.Count]));

            // CargoService ile aynı kural: sınıra ulaşan deneme AYNI anda iadeyi başlatır
            if (DeliveryAttempts.IsExhausted(attempt))
                steps.Add(new(CargoStatus.ReturnInProcess, day.Add(FailedTime), DemoLocation.DestinationBranch));
            else
                day = NextBusinessDay(day);
        }

        if (failures < DeliveryAttempts.MaxFailedAttempts)
        {
            steps.Add(new(CargoStatus.OutForDelivery, day.Add(DispatchTime), DemoLocation.DestinationBranch));
            steps.Add(new(CargoStatus.Delivered, day.Add(DeliveredTime), DemoLocation.DestinationBranch));
        }
        else
        {
            // İade yolculuğu ara hareketle izlenmiyor (CargoService'teki bilinen sınır): 2 iş günü sonra çıkış şubesinde teslim
            steps.Add(new(CargoStatus.ReturnedToSender, NextBusinessDay(NextBusinessDay(day)).Add(ReturnHandOverTime), DemoLocation.OriginBranch));
        }

        var result = Truncate(steps, scenario);
        result = FitIntoPast(result, scenario, now);
        Validate(result, isSameCity);

        return new DemoCargoPlan(acceptedAt, eta, result);
    }

    // Senaryonun durduğu adıma kadar kes.
    private static List<DemoStep> Truncate(List<DemoStep> steps, DemoScenario scenario)
    {
        int StopAfterFirst(CargoStatus status) => steps.FindIndex(s => s.Status == status);
        int StopAfterLast(CargoStatus status) => steps.FindLastIndex(s => s.Status == status);

        var stop = scenario switch
        {
            DemoScenario.AcceptedToday => StopAfterFirst(CargoStatus.Created),
            DemoScenario.WaitingAtOriginBranch => StopAfterFirst(CargoStatus.AtOriginBranch),
            DemoScenario.InTransferCenter => StopAfterLast(CargoStatus.AtTransferCenter),
            DemoScenario.AtDestinationBranch => StopAfterFirst(CargoStatus.AtDestinationBranch),
            DemoScenario.OutForDelivery => StopAfterFirst(CargoStatus.OutForDelivery),
            DemoScenario.WaitingRedispatch => StopAfterFirst(CargoStatus.DeliveryFailed),
            DemoScenario.ReturnInProcess => StopAfterFirst(CargoStatus.ReturnInProcess),
            _ => steps.Count - 1
        };

        if (stop < 0)
            throw new InvalidOperationException($"{scenario} senaryosu bu rotada kurulamaz (ör. aynı ilde TM'de bekleyen kargo).");

        return steps.Take(stop + 1).ToList();
    }

    // Hiçbir adım gelecekte olamaz.
    // - Son durumdaki (teslim/iade) kargo: katalog hatası → patla (sessizce "geç teslim"i "zamanında"ya çevirmesin).
    // - Aktif kargo (yolda): gelecekte kalan adımlar son geçmiş adım ile "şimdi" arasına eşit aralıkla sıkıştırılır.
    //   Örn. Pazartesi 08:00'de açılışta "bugün 09:00 dağıtıma çıktı" yerine "07:40 dağıtıma çıktı".
    private static List<DemoStep> FitIntoPast(List<DemoStep> steps, DemoScenario scenario, DateTime now)
    {
        var firstFuture = steps.FindIndex(s => s.At > now);
        if (firstFuture < 0)
            return steps;

        if (IsTerminal(scenario))
            throw new InvalidOperationException($"{scenario} senaryosu için kabul tarihi çok yakın: adımlar geleceğe taşıyor.");

        var from = steps[firstFuture - 1].At;   // index 0 = kabul ≤ now (Build başında kontrol edildi)
        var to = now.AddMinutes(-10) > from ? now.AddMinutes(-10) : now;
        var count = steps.Count - firstFuture;
        var slice = (to - from) / count;

        return steps
            .Select((s, i) => i < firstFuture ? s : s with { At = from + slice * (i - firstFuture + 1) })
            .ToList();
    }

    // Plan gerçek durum makinesinden geçmeli; zaman geriye akmamalı.
    private static void Validate(IReadOnlyList<DemoStep> steps, bool isSameCity)
    {
        if (steps[0].Status != CargoStatus.Created)
            throw new InvalidOperationException("Demo kargo 'Oluşturuldu' ile başlamalı.");

        for (var i = 1; i < steps.Count; i++)
        {
            var (prev, next) = (steps[i - 1], steps[i]);

            if (!CargoStateMachine.CanTransition(prev.Status, next.Status, isSameCity))
                throw new InvalidOperationException($"Demo planı durum makinesine aykırı: {prev.Status} → {next.Status}");

            if (next.At < prev.At)
                throw new InvalidOperationException($"Demo planında zaman geriye akıyor: {prev.Status} → {next.Status}");
        }
    }

    private static DateTime BusinessDayOnOrAfter(DateTime date)
        => DeliverySlaCalculator.IsBusinessDay(date.Date) ? date.Date : NextBusinessDay(date.Date);

    private static DateTime NextBusinessDay(DateTime date)
    {
        var day = date.Date;
        do { day = day.AddDays(1); } while (!DeliverySlaCalculator.IsBusinessDay(day));
        return day;
    }
}
