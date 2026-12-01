using CargoTrack.Business.Services.Concrete;
using static CargoTrack.Entity.Enums.CargoStatus;

namespace CargoTrack.Business.Tests.Cargos;

public class CargoMovementRulesTests
{
    [Fact]
    public void Correction_SameStatus_ByEmployee_IsCorrection()
        => Assert.True(CargoService.IsCorrectionMovement(AtOriginBranch, AtOriginBranch, employeeId: 5));

    [Fact]
    public void TransferBetweenCenters_ByAdmin_IsNotCorrection()
        // TM → TM aktarma da From == To ama Admin yapar (EmployeeId null)
        => Assert.False(CargoService.IsCorrectionMovement(AtTransferCenter, AtTransferCenter, employeeId: null));

    [Fact]
    public void FirstMovement_IsNotCorrection()
        => Assert.False(CargoService.IsCorrectionMovement(null, Created, employeeId: 5));

    [Fact]
    public void NormalTransition_IsNotCorrection()
        => Assert.False(CargoService.IsCorrectionMovement(AtOriginBranch, AtTransferCenter, employeeId: 5));

    [Theory]
    [InlineData(AtTransferCenter, true)]
    [InlineData(OutForDelivery, true)]
    [InlineData(Delivered, false)]          // teslim edilmiş kargo gecikmiş sayılmaz
    [InlineData(ReturnedToSender, false)]
    public void IsDelayed_PastEstimatedDate_DependsOnStatus(Entity.Enums.CargoStatus status, bool expected)
        => Assert.Equal(expected, CargoService.IsDelayed(new DateTime(2026, 12, 1), status, today: new DateTime(2026, 12, 2)));

    [Fact]
    public void IsDelayed_EstimatedDateIsToday_IsNotDelayed()
        => Assert.False(CargoService.IsDelayed(new DateTime(2026, 12, 2), OutForDelivery, today: new DateTime(2026, 12, 2)));
}
