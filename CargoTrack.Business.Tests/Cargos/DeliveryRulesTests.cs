using CargoTrack.Business.Deliveries;
using CargoTrack.Business.Services.Concrete;
using static CargoTrack.Entity.Enums.CargoStatus;

namespace CargoTrack.Business.Tests.Cargos;

// Faz 9: deneme sınırı + "kullanıcıya hangi hareket seçeneği gösterilir?" (CanOfferTransition)
public class DeliveryRulesTests
{
    // Senaryo şubeleri: 1 = çıkış (IST-KAD), 2 = varış (IZM-KON), 3 = ilgisiz. TM'ler: 10 = İstanbul, 20 = İzmir.
    private const int Origin = 1, Destination = 2, Other = 3, TmIst = 10, TmIzm = 20;

    [Theory]
    [InlineData(0, false, 5)]
    [InlineData(4, false, 1)]
    [InlineData(5, true, 0)]
    [InlineData(7, true, 0)]   // sınırın üstü de kilitli, kalan hak eksiye düşmez
    public void DenemeSiniri(int failed, bool locked, int remaining)
    {
        Assert.Equal(locked, DeliveryCode.IsLocked(failed));
        Assert.Equal(remaining, DeliveryCode.RemainingAttempts(failed));
    }

    [Fact]
    public void KargoCikistayken_VarisSubesineGondericiSubesindeGosterilmez()
    {
        Assert.False(CargoService.CanOfferTransition(Created, AtOriginBranch, Destination, Origin, Destination, null, TmIzm));
        Assert.True(CargoService.CanOfferTransition(Created, AtOriginBranch, Origin, Origin, Destination, null, TmIzm));
    }

    [Fact]
    public void DagitimaCikis_SadeceKargonunBulunduguSube()
    {
        Assert.True(CargoService.CanOfferTransition(AtDestinationBranch, OutForDelivery, Destination, Destination, Destination, null, TmIzm));
        Assert.False(CargoService.CanOfferTransition(AtDestinationBranch, OutForDelivery, Origin, Destination, Destination, null, TmIzm));
    }

    [Fact]
    public void TmdenTeslimAlma_KargoVarisTmsindeDegilse_KimseyeGosterilmez()
    {
        // Kargo hâlâ İstanbul TM'sinde: varış şubesi de Admin de "Varış şubesinde" seçemez (önce TM → TM aktarma)
        Assert.False(CargoService.CanOfferTransition(AtTransferCenter, AtDestinationBranch, Destination, null, Destination, TmIst, TmIzm));
        Assert.False(CargoService.CanOfferTransition(AtTransferCenter, AtDestinationBranch, null, null, Destination, TmIst, TmIzm));
    }

    [Fact]
    public void TmdenTeslimAlma_VarisTmsindeyse_SadeceVarisSubesiVeAdmin()
    {
        Assert.True(CargoService.CanOfferTransition(AtTransferCenter, AtDestinationBranch, Destination, null, Destination, TmIzm, TmIzm));
        Assert.True(CargoService.CanOfferTransition(AtTransferCenter, AtDestinationBranch, null, null, Destination, TmIzm, TmIzm));
        Assert.False(CargoService.CanOfferTransition(AtTransferCenter, AtDestinationBranch, Other, null, Destination, TmIzm, TmIzm));
    }

    [Fact]
    public void OzelKapilar_HicGosterilmez()
    {
        Assert.False(CargoService.CanOfferTransition(OutForDelivery, Delivered, Destination, Destination, Destination, null, TmIzm));
        Assert.False(CargoService.CanOfferTransition(OutForDelivery, DeliveryFailed, null, Destination, Destination, null, TmIzm));
    }
}
