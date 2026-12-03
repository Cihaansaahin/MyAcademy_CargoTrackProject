using CargoTrack.Business.Services.Concrete;
using CargoTrack.DTO.MyCargos;

namespace CargoTrack.Business.Tests.Customers;

// Faz 12: "Bu kargoda ben kimim?" (müşteri paneli). Ücreti sadece gönderen görür → rol doğru olmalı.
public class CustomerCargoRoleTests
{
    [Fact]
    public void Sender_IsSender()
        => Assert.Equal(CargoPartyRole.Sender, CustomerCargoService.ResolveRole(senderCustomerId: 7, receiverCustomerId: 9, customerId: 7));

    [Fact]
    public void Receiver_IsReceiver()
        => Assert.Equal(CargoPartyRole.Receiver, CustomerCargoService.ResolveRole(7, 9, customerId: 9));

    [Fact]
    public void SameCustomerOnBothSides_IsBoth()
        => Assert.Equal(CargoPartyRole.Both, CustomerCargoService.ResolveRole(7, 7, customerId: 7));

    [Fact]
    public void Stranger_Throws()
        // Filtre atlanmışsa sessizce "alıcı" demek yerine gürültülü hata
        => Assert.Throws<InvalidOperationException>(() => CustomerCargoService.ResolveRole(7, 9, customerId: 42));
}

