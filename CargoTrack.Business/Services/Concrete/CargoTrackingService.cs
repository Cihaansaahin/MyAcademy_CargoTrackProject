using CargoTrack.Business.Services.Abstract;
using CargoTrack.Business.Tracking;
using CargoTrack.DataAccess.Repositories.Abstract;
using CargoTrack.DTO.Tracking;
using CargoTrack.Entity.Entities;
using Microsoft.EntityFrameworkCore;

namespace CargoTrack.Business.Services.Concrete;

// Dikkat: constructor'da ICurrentUserService YOK. Bu servis giriş yapmış kullanıcıya özel hiçbir şey yapamaz.
public sealed class CargoTrackingService : ICargoTrackingService
{
    private readonly IRepository<Cargo> _cargoRepository;
    private readonly IRepository<CargoMovement> _movementRepository;
    private readonly TimeProvider _timeProvider;

    public CargoTrackingService(
        IRepository<Cargo> cargoRepository,
        IRepository<CargoMovement> movementRepository,
        TimeProvider timeProvider)
    {
        _cargoRepository = cargoRepository;
        _movementRepository = movementRepository;
        _timeProvider = timeProvider;
    }

    public async Task<PublicTrackingDto?> TrackAsync(string? trackingNumber)
    {
        // 1) Biçim: " myc-2026-849251 " → "MYC-2026-849251". Bozuk girdi DB'ye HİÇ gitmez.
        if (string.IsNullOrWhiteSpace(trackingNumber))
            return null;

        var number = TrackingNumber.Normalize(trackingNumber);
        if (!TrackingNumber.IsValid(number))
            return null;

        // 2) Kargo: TAM EŞİTLİK. Personel listesindeki gibi Contains (LIKE) YOK:
        //    yoksa biri "MYC-2026" yazıp herkesin kargosunu listelerdi.
        //    Ad/soyad bu anonim nesnede SADECE maskelenmek için var; DTO'ya ham hali girmez.
        var cargo = await _cargoRepository.GetQueryable()
            .Where(c => c.TrackingNumber == number)
            .Select(c => new
            {
                c.Id,
                c.TrackingNumber,
                c.Status,
                c.CreatedDate,
                c.EstimatedDeliveryDate,
                c.DeliveryType,
                c.Weight,
                SenderFirstName = c.SenderCustomer.FirstName,
                SenderLastName = c.SenderCustomer.LastName,
                ReceiverFirstName = c.ReceiverCustomer.FirstName,
                ReceiverLastName = c.ReceiverCustomer.LastName,
                Origin = new PublicLocationDto
                {
                    BranchName = c.OriginBranch.Name,
                    District = c.OriginBranch.District,
                    City = c.OriginBranch.City.Name
                },
                Destination = new PublicLocationDto
                {
                    BranchName = c.DestinationBranch.Name,
                    District = c.DestinationBranch.District,
                    City = c.DestinationBranch.City.Name
                },
                CurrentLocation = c.CurrentBranch != null ? c.CurrentBranch.Name + " (" + c.CurrentBranch.City.Name + ")"
                                : c.CurrentTransferCenter != null ? c.CurrentTransferCenter.Name
                                : null,
                DeliveredDate = c.Delivery != null ? (DateTime?)c.Delivery.DeliveredDate : null
            })
            .FirstOrDefaultAsync();

        if (cargo is null)
            return null;

        // 3) Zaman çizelgesi: durum + yer + zaman. AÇIKLAMA YOK: genel hareket formundaki açıklamayı
        //    personel serbest yazıyor ("Ahmet Bey'in komşusuna bırakıldı" olabilir).
        //    Düzeltme hareketleri de yok (iç kayıt; kural: CargoService.IsCorrectionMovement).
        var events = await _movementRepository.GetQueryable()
            .Where(m => m.CargoId == cargo.Id
                        && !(m.FromStatus == m.ToStatus && m.EmployeeId != null))
            .OrderBy(m => m.MovementDate).ThenBy(m => m.Id)
            .Select(m => new PublicTrackingEventDto
            {
                Status = m.ToStatus,
                Date = m.MovementDate,
                Location = m.Branch != null ? m.Branch.Name + " (" + m.Branch.City.Name + ")"
                         : m.TransferCenter != null ? m.TransferCenter.Name
                         : null
            })
            .ToListAsync();

        var today = _timeProvider.GetLocalNow().DateTime.Date;

        // 4) DTO'yu ELLE kuruyoruz (Mapster yok): hangi alanın dışarı çıktığı tek bakışta görünsün.
        return new PublicTrackingDto
        {
            TrackingNumber = cargo.TrackingNumber,
            Status = cargo.Status,
            AcceptedDate = cargo.CreatedDate,
            EstimatedDeliveryDate = cargo.EstimatedDeliveryDate,
            IsDelayed = CargoService.IsDelayed(cargo.EstimatedDeliveryDate, cargo.Status, today),
            DeliveredDate = cargo.DeliveredDate,
            DeliveryType = cargo.DeliveryType,
            Weight = cargo.Weight,
            SenderMaskedName = PersonalDataMask.MaskName(cargo.SenderFirstName, cargo.SenderLastName),
            ReceiverMaskedName = PersonalDataMask.MaskName(cargo.ReceiverFirstName, cargo.ReceiverLastName),
            Origin = cargo.Origin,
            Destination = cargo.Destination,
            CurrentLocation = cargo.CurrentLocation,
            Events = events
        };
    }
}
