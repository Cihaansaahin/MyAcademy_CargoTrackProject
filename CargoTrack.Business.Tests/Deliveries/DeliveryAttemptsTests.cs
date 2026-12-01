using CargoTrack.Business.Deliveries;
using CargoTrack.Business.StateMachine;
using CargoTrack.Business.Validators.Cargos;
using CargoTrack.DTO.Cargos;
using CargoTrack.Entity.Enums;

namespace CargoTrack.Business.Tests.Deliveries;

// Faz 10.1: başarısız teslim denemesi kuralları + "teslim edilemedi" formunun biçim kuralları
public class DeliveryAttemptsTests
{
    [Theory]
    [InlineData(0, false, 3)]
    [InlineData(2, false, 1)]
    [InlineData(3, true, 0)]
    [InlineData(4, true, 0)]   // sınırın üstü de tükenmiş, kalan eksiye düşmez
    public void DenemeSiniri(int failed, bool exhausted, int remaining)
    {
        Assert.Equal(exhausted, DeliveryAttempts.IsExhausted(failed));
        Assert.Equal(remaining, DeliveryAttempts.Remaining(failed));
    }

    [Fact]
    public void IkiSayacKarismaz_KodDenemesiIleKapiDenemesiFarkli()
    {
        // Kod: aynı kapıda 5 yanlış giriş. Kapı: 3 başarısız ziyaret. Biri değişirse diğeri etkilenmemeli.
        Assert.NotEqual(DeliveryCode.MaxFailedAttempts, DeliveryAttempts.MaxFailedAttempts);
    }

    [Fact]
    public void TeslimEdilemedi_SadeceDagitimdakiKargo_VeOzelKapi()
    {
        Assert.True(CargoStateMachine.CanTransition(CargoStatus.OutForDelivery, CargoStatus.DeliveryFailed, false));
        Assert.False(CargoStateMachine.CanTransition(CargoStatus.AtDestinationBranch, CargoStatus.DeliveryFailed, false));
        Assert.False(CargoStateMachine.CanTransition(CargoStatus.Delivered, CargoStatus.DeliveryFailed, false));
        Assert.True(CargoStateMachine.RequiresSpecialGate(CargoStatus.DeliveryFailed));
    }

    private static readonly CargoDeliveryFailDtoValidator Validator = new();

    private static CargoDeliveryFailDto Dto(DeliveryFailureReason? reason, string? description = null) => new()
    {
        CargoId = 1,
        ExpectedStatus = CargoStatus.OutForDelivery,
        Reason = reason,
        Description = description
    };

    [Fact]
    public void NedenSecilmezse_Gecersiz()
        => Assert.False(Validator.Validate(Dto(null)).IsValid);

    [Fact]
    public void TanimsizNeden_Gecersiz()   // formu elle değiştirip Reason=42 gönderen
        => Assert.False(Validator.Validate(Dto((DeliveryFailureReason)42)).IsValid);

    [Fact]
    public void BelirliNeden_AciklamasizGecerli()
        => Assert.True(Validator.Validate(Dto(DeliveryFailureReason.RecipientNotFound)).IsValid);

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("kısa")]
    public void Diger_AciklamaZorunlu(string? description)
        => Assert.False(Validator.Validate(Dto(DeliveryFailureReason.Other, description)).IsValid);

    [Fact]
    public void Diger_YeterliAciklamaIleGecerli()
        => Assert.True(Validator.Validate(Dto(DeliveryFailureReason.Other, "Site girişinde güvenlik kabul etmedi.")).IsValid);
}
