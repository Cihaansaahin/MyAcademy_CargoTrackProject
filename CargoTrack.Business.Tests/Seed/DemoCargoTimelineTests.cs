using CargoTrack.Business.Pricing;
using CargoTrack.Business.Seed;
using CargoTrack.Business.StateMachine;
using CargoTrack.Entity.Enums;

namespace CargoTrack.Business.Tests.Seed;

// Ocak 2026: 5 Pzt, 6 Sal, 7 Çar, 8 Per, 9 Cum, 10 Cmt, 11 Paz
public class DemoCargoTimelineTests
{
    private static readonly DateTime Monday = new(2026, 1, 5);

    // Uygulama haftanın her günü, sabah erken / öğlen / akşam açılabilir: demo planı hepsinde kurulmalı
    public static TheoryData<DateTime> Nows()
    {
        var data = new TheoryData<DateTime>();
        for (var day = 0; day < 7; day++)
            foreach (var time in new[] { new TimeSpan(0, 30, 0), new TimeSpan(8, 0, 0), new TimeSpan(13, 0, 0), new TimeSpan(18, 0, 0) })
                data.Add(Monday.AddDays(day).Add(time));
        return data;
    }

    // DbSeeder'daki demo şubeleri: her ilin kendi TM'si var, iller farklı coğrafi bölgede
    private static (DemoRoute Route, DistanceZone Zone) RouteOf(DemoCargoSpec spec)
    {
        var origin = DemoDataCatalog.Customer(spec.SenderKey).HomeBranchCode;
        var destination = DemoDataCatalog.Customer(spec.ReceiverKey).Addresses[spec.ReceiverAddressIndex].BranchCode;
        return origin[..3] == destination[..3]
            ? (DemoRoute.SameCityDirect, DistanceZone.SameCity)
            : (DemoRoute.ViaTwoTransferCenters, DistanceZone.DifferentRegion);
    }

    private static DemoCargoPlan BuildFromCatalog(DemoCargoSpec spec, DateTime now)
    {
        var (route, zone) = RouteOf(spec);
        var acceptedAt = DemoCargoTimeline.ResolveAcceptedAt(now, spec.DaysAgo, spec.Time);
        return DemoCargoTimeline.Build(spec.Scenario, route, zone, spec.DeliveryType, acceptedAt, now);
    }

    private static CargoStatus ExpectedFinalStatus(DemoScenario scenario) => scenario switch
    {
        DemoScenario.AcceptedToday => CargoStatus.Created,
        DemoScenario.WaitingAtOriginBranch => CargoStatus.AtOriginBranch,
        DemoScenario.InTransferCenter => CargoStatus.AtTransferCenter,
        DemoScenario.AtDestinationBranch => CargoStatus.AtDestinationBranch,
        DemoScenario.OutForDelivery => CargoStatus.OutForDelivery,
        DemoScenario.WaitingRedispatch => CargoStatus.DeliveryFailed,
        DemoScenario.ReturnInProcess => CargoStatus.ReturnInProcess,
        DemoScenario.ReturnedToSender => CargoStatus.ReturnedToSender,
        _ => CargoStatus.Delivered
    };

    [Theory]
    [MemberData(nameof(Nows))]
    public void Katalog_HerGunVeSaatte_KurallaraUygunPlanUretir(DateTime now)
    {
        foreach (var spec in DemoDataCatalog.Cargos)
        {
            var plan = BuildFromCatalog(spec, now);   // durum makinesi + zaman sırası Build içinde doğrulanır

            Assert.Equal(ExpectedFinalStatus(spec.Scenario), plan.FinalStatus);
            Assert.All(plan.Steps, s => Assert.True(s.At <= now, $"{spec.Scenario}: {s.Status} gelecekte ({s.At:g})"));

            if (spec.Scenario == DemoScenario.DeliveredOnTime)
                Assert.True(plan.DeliveredAt!.Value.Date <= plan.EstimatedDeliveryDate, $"{spec.Scenario} geç kaldı");

            if (spec.Scenario == DemoScenario.DeliveredLate)
                Assert.True(plan.DeliveredAt!.Value.Date > plan.EstimatedDeliveryDate, $"{spec.Scenario} zamanında kaldı");
        }
    }

    [Theory]
    [MemberData(nameof(Nows))]
    public void Katalog_HerZaman_GecikenAktifKargoIcerir(DateTime now)
    {
        // R3 raporu / "geciken" kartları boş kalmasın: aktif (teslim/iade edilmemiş) ve tahmini teslimi geçmiş
        var delayed = DemoDataCatalog.Cargos
            .Where(spec => !DemoCargoTimeline.IsTerminal(spec.Scenario))
            .Select(spec => BuildFromCatalog(spec, now))
            .Count(plan => plan.EstimatedDeliveryDate < now.Date);

        Assert.True(delayed >= 3, $"Geciken aktif kargo sayısı: {delayed}");
    }

    [Fact]
    public void Katalog_HerSenaryoyuVeIdorDurumunuIcerir()
    {
        Assert.All(Enum.GetValues<DemoScenario>(),
            scenario => Assert.Contains(DemoDataCatalog.Cargos, c => c.Scenario == scenario));

        // Ayşe (1) → Zeynep (3) var VE Ayşe'nin başka birine kargosu var: Zeynep o kargoyu açamamalı (IDOR testi)
        Assert.Contains(DemoDataCatalog.Cargos, c => c.SenderKey == 1 && c.ReceiverKey == 3);
        Assert.Contains(DemoDataCatalog.Cargos, c => c.SenderKey == 1 && c.ReceiverKey != 3);
        Assert.True(DemoDataCatalog.Customer(1).HasAccount && DemoDataCatalog.Customer(3).HasAccount);

        // Her şubede kargoyu taşıyacak görevli + kurye var
        Assert.All(DemoDataCatalog.RequiredBranchCodes, code =>
        {
            Assert.Contains(DemoDataCatalog.Employees, e => e.BranchCode == code && e.Position == EmployeePosition.Officer);
            Assert.Contains(DemoDataCatalog.Employees, e => e.BranchCode == code && e.Position == EmployeePosition.Courier);
        });

        Assert.All(DemoDataCatalog.Customers.Select(c => c.Email),
            email => Assert.EndsWith(DemoDataCatalog.DemoEmailDomain, email));
    }

    [Fact]
    public void Katalog_TumKargolarTarifeSinirindaKalir()
    {
        // Tarife 30 kg/desi'ye kadar (DbSeeder). Aşan satır seed'i açılışta patlatır (gerçek fiyat kuralı).
        Assert.All(DemoDataCatalog.Cargos, c =>
        {
            var desi = CargoPriceCalculator.CalculateDesi(c.Width, c.Length, c.Height);
            Assert.True(CargoPriceCalculator.CalculateChargeableWeight(c.Weight, desi) <= 30m, $"{c.Content}: {desi} desi");
        });
    }

    [Fact]
    public void Iade_UcuncuDenemedeAyniAndaBaslar_CikisSubesindeBiter()
    {
        var now = new DateTime(2026, 1, 23, 12, 0, 0);
        var plan = DemoCargoTimeline.Build(DemoScenario.ReturnedToSender, DemoRoute.ViaTwoTransferCenters,
            DistanceZone.DifferentRegion, DeliveryType.Standard, Monday.AddHours(10), now);

        Assert.Equal(3, plan.FailedAttempts);
        var third = plan.Steps.Single(s => s.AttemptNumber == 3);
        var returnStart = plan.Steps.Single(s => s.Status == CargoStatus.ReturnInProcess);
        Assert.Equal(third.At, returnStart.At);
        Assert.Equal(CargoStatus.ReturnedToSender, plan.FinalStatus);
        Assert.Equal(DemoLocation.OriginBranch, plan.Steps[^1].Location);
    }

    [Fact]
    public void Plan_GercekDurumMakinesindenGecer()
    {
        var plan = DemoCargoTimeline.Build(DemoScenario.DeliveredAfterTwoFailures, DemoRoute.ViaTwoTransferCenters,
            DistanceZone.DifferentRegion, DeliveryType.Express, Monday.AddHours(10), Monday.AddDays(14));

        for (var i = 1; i < plan.Steps.Count; i++)
            Assert.True(CargoStateMachine.CanTransition(plan.Steps[i - 1].Status, plan.Steps[i].Status, isSameCity: false));

        Assert.Equal(2, plan.FailedAttempts);
        Assert.Equal(3, plan.Steps.Count(s => s.Status == CargoStatus.OutForDelivery));
    }

    [Fact]
    public void SonDurumdakiKargo_GelecegeTasarsa_Patlar()
        => Assert.Throws<InvalidOperationException>(() =>
            DemoCargoTimeline.Build(DemoScenario.DeliveredOnTime, DemoRoute.ViaTwoTransferCenters,
                DistanceZone.DifferentRegion, DeliveryType.Standard, Monday.AddHours(10), Monday.AddHours(11)));

    [Fact]
    public void AktifKargo_GelecegeTasanAdimlari_SimdiyeSikistirilir()
    {
        var now = Monday.AddHours(13);
        var plan = DemoCargoTimeline.Build(DemoScenario.OutForDelivery, DemoRoute.ViaTwoTransferCenters,
            DistanceZone.DifferentRegion, DeliveryType.Standard, Monday.AddHours(10), now);

        Assert.Equal(CargoStatus.OutForDelivery, plan.FinalStatus);
        Assert.All(plan.Steps, s => Assert.True(s.At <= now));
        Assert.True(plan.Steps.Zip(plan.Steps.Skip(1)).All(p => p.First.At <= p.Second.At));
    }

    [Fact]
    public void FarkliIlde_TransferMerkeziAtlanamaz()
        => Assert.Throws<InvalidOperationException>(() =>
            DemoCargoTimeline.Build(DemoScenario.DeliveredOnTime, DemoRoute.SameCityDirect,
                DistanceZone.DifferentRegion, DeliveryType.Standard, Monday.AddHours(10), Monday.AddDays(10)));

    [Theory]
    [InlineData("2026-01-05 08:00", 0, "10:00", "2026-01-05 06:00")]   // saat henüz gelmedi → 2 saat önce
    [InlineData("2026-01-05 18:00", 0, "10:00", "2026-01-05 10:00")]
    [InlineData("2026-01-05 08:00", 3, "10:00", "2026-01-02 10:00")]
    public void ResolveAcceptedAt_AslaGelecekteDegil(string now, int daysAgo, string time, string expected)
        => Assert.Equal(DateTime.Parse(expected),
            DemoCargoTimeline.ResolveAcceptedAt(DateTime.Parse(now), daysAgo, TimeSpan.Parse(time)));
}
