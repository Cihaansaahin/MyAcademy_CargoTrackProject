using CargoTrack.Business.Exceptions;
using CargoTrack.Business.Extensions;
using CargoTrack.Business.Services.Abstract;
using CargoTrack.DataAccess.Repositories.Abstract;
using CargoTrack.DTO.Common;
using CargoTrack.DTO.MyCargos;
using CargoTrack.DTO.Tracking;
using CargoTrack.Entity.Entities;
using CargoTrack.Entity.Enums;
using Microsoft.EntityFrameworkCore;

namespace CargoTrack.Business.Services.Concrete;

// Faz 12: MÜŞTERİ PANELİ. Tek kural: müşteri SADECE tarafı olduğu (gönderici ya da alıcı) kargoları görür.
// Kural tek yerde: MyCargos(). Bu sınıftaki HER sorgu oradan başlar; _cargoRepository'ye doğrudan gidilmez.
public sealed class CustomerCargoService : ICustomerCargoService
{
    private readonly IRepository<Cargo> _cargoRepository;
    private readonly IRepository<CargoMovement> _movementRepository;
    private readonly ICurrentUserService _currentUser;
    private readonly TimeProvider _timeProvider;

    public CustomerCargoService(
        IRepository<Cargo> cargoRepository,
        IRepository<CargoMovement> movementRepository,
        ICurrentUserService currentUser,
        TimeProvider timeProvider)
    {
        _cargoRepository = cargoRepository;
        _movementRepository = movementRepository;
        _currentUser = currentUser;
        _timeProvider = timeProvider;
    }

    public async Task<PagedResult<MyCargoListItemDto>> GetMyCargosAsync(MyCargoFilterDto filter)
    {
        var customerId = RequireCustomerId();
        var today = Today();

        var query = MyCargos(customerId);

        // Aktif / tamamlanan sekmesi. "Tamamlandı" = son durum (teslim edildi ya da göndericiye iade edildi).
        query = filter.Completed
            ? query.Where(c => c.Status == CargoStatus.Delivered || c.Status == CargoStatus.ReturnedToSender)
            : query.Where(c => c.Status != CargoStatus.Delivered && c.Status != CargoStatus.ReturnedToSender);

        return await query
            .OrderByDescending(c => c.CreatedDate).ThenByDescending(c => c.Id)
            .Select(c => new MyCargoListItemDto
            {
                Id = c.Id,
                TrackingNumber = c.TrackingNumber,
                Status = c.Status,
                // SQL'de CASE WHEN. Kuralın C# hali ve testi: ResolveRole
                Role = c.SenderCustomerId == customerId
                    ? (c.ReceiverCustomerId == customerId ? CargoPartyRole.Both : CargoPartyRole.Sender)
                    : CargoPartyRole.Receiver,
                // Ben gönderdiysem karşı taraf alıcı; bana geliyorsa gönderen
                CounterpartName = c.SenderCustomerId == customerId
                    ? c.ReceiverCustomer.FirstName + " " + c.ReceiverCustomer.LastName
                    : c.SenderCustomer.FirstName + " " + c.SenderCustomer.LastName,
                OriginCity = c.OriginBranch.City.Name,
                DestinationCity = c.DestinationBranch.City.Name,
                CreatedDate = c.CreatedDate,
                EstimatedDeliveryDate = c.EstimatedDeliveryDate,
                // Kural: CargoService.IsDelayed ile aynı (burada SQL'e çevrilsin diye satır içi)
                IsDelayed = c.EstimatedDeliveryDate < today
                            && c.Status != CargoStatus.Delivered
                            && c.Status != CargoStatus.ReturnedToSender
            })
            .ToPagedResultAsync(filter.Page);
    }

    public async Task<MyCargoDetailDto> GetMyCargoDetailAsync(int id)
    {
        var customerId = RequireCustomerId();

        // 1) YETKİ KAPISI: Id + "benim mi?" AYNI WHERE'de. Başkasının kargosu "yok" görünür → 404.
        //    Önce kargoyu bulup sonra "senin mi?" diye bakmıyoruz: o zaman "var ama senin değil" (403) ile
        //    "yok" (404) ayrışır ve URL'de Id deneyen biri hangi Id'lerin dolu olduğunu öğrenirdi.
        var cargo = await MyCargos(customerId)
            .Where(c => c.Id == id)
            .Select(c => new
            {
                c.Id,
                c.TrackingNumber,
                c.Status,
                c.SenderCustomerId,
                c.ReceiverCustomerId,
                c.CreatedDate,
                c.EstimatedDeliveryDate,
                c.DeliveryType,
                c.ExtraServices,
                c.Weight,
                c.Content,
                c.Price,
                SenderName = c.SenderCustomer.FirstName + " " + c.SenderCustomer.LastName,
                ReceiverName = c.ReceiverCustomer.FirstName + " " + c.ReceiverCustomer.LastName,
                DeliveryAddress = c.ReceiverAddress.AddressLine + ", " + c.ReceiverAddress.District + " / " + c.ReceiverAddress.City.Name,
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
                DeliveredDate = c.Delivery != null ? (DateTime?)c.Delivery.DeliveredDate : null,
                ReceivedByName = c.Delivery != null ? c.Delivery.ReceivedByName : null,
                FailedAttempts = c.DeliveryExceptions.Count(),
                LastFailureReason = c.DeliveryExceptions
                    .OrderByDescending(e => e.AttemptDate)
                    .Select(e => (DeliveryFailureReason?)e.Reason)
                    .FirstOrDefault()
            })
            .FirstOrDefaultAsync()
            ?? throw new NotFoundException("Kargo bulunamadı.");

        // 2) Hareketler: Id artık kapıdan geçmiş (benim kargom). Açıklama yok, düzeltmeler yok
        //    (kural: CargoService.IsCorrectionMovement; herkese açık takiple aynı).
        var events = await _movementRepository.GetQueryable()
            .Where(m => m.CargoId == cargo.Id
                        && !(m.FromStatus == m.ToStatus && m.EmployeeId != null))
            .OrderBy(m => m.MovementDate).ThenBy(m => m.Id)
            .Select(m => new MyCargoEventDto
            {
                Status = m.ToStatus,
                Date = m.MovementDate,
                Location = m.Branch != null ? m.Branch.Name + " (" + m.Branch.City.Name + ")"
                         : m.TransferCenter != null ? m.TransferCenter.Name
                         : null
            })
            .ToListAsync();

        var role = ResolveRole(cargo.SenderCustomerId, cargo.ReceiverCustomerId, customerId);

        // 3) DTO ELLE kuruluyor: hangi alanın müşteriye çıktığı tek bakışta görünsün.
        return new MyCargoDetailDto
        {
            Id = cargo.Id,
            TrackingNumber = cargo.TrackingNumber,
            Status = cargo.Status,
            Role = role,
            AcceptedDate = cargo.CreatedDate,
            EstimatedDeliveryDate = cargo.EstimatedDeliveryDate,
            IsDelayed = CargoService.IsDelayed(cargo.EstimatedDeliveryDate, cargo.Status, Today()),
            DeliveryType = cargo.DeliveryType,
            ExtraServices = cargo.ExtraServices,
            Weight = cargo.Weight,
            Content = cargo.Content,
            // Aynı kargo, iki bakış: ücreti sadece gönderen (ödeyen) görür
            Price = role == CargoPartyRole.Receiver ? null : cargo.Price,
            SenderName = cargo.SenderName,
            ReceiverName = cargo.ReceiverName,
            DeliveryAddress = cargo.DeliveryAddress,
            Origin = cargo.Origin,
            Destination = cargo.Destination,
            CurrentLocation = cargo.CurrentLocation,
            DeliveredDate = cargo.DeliveredDate,
            ReceivedByName = cargo.ReceivedByName,
            FailedAttempts = cargo.FailedAttempts,
            LastFailureReason = cargo.LastFailureReason,
            Events = events
        };
    }

    // Saf kural (birim testli): bu kargoda ben kimim?
    // İkisi de değilse filtre bir yerde kaçmış demektir → sessizce "alıcı" demek yerine GÜRÜLTÜLÜ hata.
    public static CargoPartyRole ResolveRole(int senderCustomerId, int receiverCustomerId, int customerId)
        => (senderCustomerId == customerId, receiverCustomerId == customerId) switch
        {
            (true, true) => CargoPartyRole.Both,
            (true, false) => CargoPartyRole.Sender,
            (false, true) => CargoPartyRole.Receiver,
            _ => throw new InvalidOperationException("Müşteri bu kargonun tarafı değil; müşteri filtresi atlanmış olabilir.")
        };

    // ================= KURALIN TEK YERİ =================
    // Filtre SORGUDA (WHERE). Menüde gizlemek ya da view'da "if" ile saklamak güvenlik değil:
    // /User/Cargo/Detail/42 elle yazılır. Başkasının kargosu bu sorguda hiç yoktur.
    private IQueryable<Cargo> MyCargos(int customerId)
        => _cargoRepository.GetQueryable()
            .Where(c => c.SenderCustomerId == customerId || c.ReceiverCustomerId == customerId);

    // FAIL CLOSED: claim yoksa "her şeyi" değil "hiçbir şeyi" göster. Admin ya da personel bu servisi çağırırsa da buraya düşer.
    // Not: kimlik cookie'deki claim'den gelir, FORMDAN/URL'DEN ASLA (?customerId=7 diye bir parametre yok).
    private int RequireCustomerId()
        => _currentUser.CustomerId
           ?? throw new BusinessException("Hesabınız bir müşteri kaydına bağlı değil. Lütfen müşteri hizmetleriyle iletişime geçin.");

    private DateTime Today() => _timeProvider.GetLocalNow().DateTime.Date;
}
