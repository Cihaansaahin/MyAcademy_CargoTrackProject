using CargoTrack.Business.StateMachine;
using CargoTrack.Entity.Enums;
using static CargoTrack.Entity.Enums.CargoStatus;

namespace CargoTrack.Business.Tests.StateMachine;

public class CargoStateMachineTests
{
    [Theory]
    // Ana akış ve alternatif akışlar: hepsi geçerli olmalı (farklı il)
    [InlineData(Created, AtOriginBranch)]
    [InlineData(AtOriginBranch, AtTransferCenter)]
    [InlineData(AtTransferCenter, AtTransferCenter)]      // TM → TM aktarma
    [InlineData(AtTransferCenter, AtDestinationBranch)]
    [InlineData(AtDestinationBranch, OutForDelivery)]
    [InlineData(OutForDelivery, Delivered)]
    [InlineData(OutForDelivery, DeliveryFailed)]
    [InlineData(DeliveryFailed, OutForDelivery)]          // yeniden dağıtım
    [InlineData(DeliveryFailed, ReturnInProcess)]
    [InlineData(ReturnInProcess, ReturnedToSender)]
    public void CanTransition_IzinliGecisler(CargoStatus from, CargoStatus to)
        => Assert.True(CargoStateMachine.CanTransition(from, to, isSameCity: false));

    [Theory]
    [InlineData(Created, Delivered)]                      // ışınlanma yok
    [InlineData(Created, OutForDelivery)]
    [InlineData(AtOriginBranch, Created)]                 // geri gitme yok
    [InlineData(AtDestinationBranch, AtTransferCenter)]
    [InlineData(AtDestinationBranch, Delivered)]          // dağıtıma çıkmadan teslim yok
    [InlineData(OutForDelivery, ReturnInProcess)]         // önce "teslim edilemedi" olmalı
    [InlineData(Delivered, DeliveryFailed)]               // son durumdan çıkış yok
    [InlineData(ReturnedToSender, AtOriginBranch)]
    public void CanTransition_YasakGecisler(CargoStatus from, CargoStatus to)
    {
        Assert.False(CargoStateMachine.CanTransition(from, to, isSameCity: false));
        Assert.False(CargoStateMachine.CanTransition(from, to, isSameCity: true));
    }

    [Fact]
    public void TransferMerkezi_SadeceAyniIldeAtlanabilir()
    {
        Assert.True(CargoStateMachine.CanTransition(AtOriginBranch, AtDestinationBranch, isSameCity: true));
        Assert.False(CargoStateMachine.CanTransition(AtOriginBranch, AtDestinationBranch, isSameCity: false));
    }

    [Fact]
    public void KendineGecis_SadeceTransferMerkezindeVar()
    {
        foreach (var status in Enum.GetValues<CargoStatus>())
        {
            var expected = status == AtTransferCenter;
            Assert.Equal(expected, CargoStateMachine.CanTransition(status, status, isSameCity: true));
        }
    }

    [Theory]
    [InlineData(Delivered)]
    [InlineData(ReturnedToSender)]
    public void SonDurumlardan_HicbirYereGidilemez(CargoStatus terminal)
    {
        Assert.True(CargoStateMachine.IsTerminal(terminal));
        Assert.Empty(CargoStateMachine.GetNextStatuses(terminal, isSameCity: true, includeSpecialGates: true));
    }

    [Fact]
    public void GenelEkranSecenekleri_OzelKapilariIcermez()
    {
        // Dağıtımdaki kargo için genel ekranda seçenek yok: teslim (Faz 9) ve başarısız deneme (Faz 10) kendi kapılarından
        Assert.Empty(CargoStateMachine.GetNextStatuses(OutForDelivery, isSameCity: false));

        Assert.Equal(new[] { Delivered, DeliveryFailed },
            CargoStateMachine.GetNextStatuses(OutForDelivery, isSameCity: false, includeSpecialGates: true));

        // Teslim edilemeyen kargo genel ekrandan sadece yeniden dağıtıma çıkarılabilir
        Assert.Equal(new[] { OutForDelivery }, CargoStateMachine.GetNextStatuses(DeliveryFailed, isSameCity: false));
    }

    [Fact]
    public void GetNextStatuses_TmAtlamaSecenegi_IleGoreDegisir()
    {
        Assert.Equal(new[] { AtTransferCenter }, CargoStateMachine.GetNextStatuses(AtOriginBranch, isSameCity: false));
        Assert.Equal(new[] { AtTransferCenter, AtDestinationBranch }, CargoStateMachine.GetNextStatuses(AtOriginBranch, isSameCity: true));
    }

    [Fact]
    public void HerDurum_TablodaTanimli()
    {
        // Enum'a yeni durum eklenip tabloya eklenmeyi unutulursa bu test kırılır (unutmanın gürültülü hali)
        foreach (var status in Enum.GetValues<CargoStatus>())
            _ = CargoStateMachine.GetNextStatuses(status, isSameCity: true, includeSpecialGates: true);
    }

    [Fact]
    public void TanimsizDurum_SessizKalmaz()
        => Assert.Throws<ArgumentOutOfRangeException>(() =>
            CargoStateMachine.CanTransition((CargoStatus)99, Delivered, isSameCity: false));
}
