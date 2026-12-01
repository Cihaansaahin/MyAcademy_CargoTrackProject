using CargoTrack.Business.Deliveries;
using CargoTrack.Business.Exceptions;
using CargoTrack.Business.Extensions;
using CargoTrack.Business.Services.Abstract;
using CargoTrack.Business.Sla;
using CargoTrack.Business.StateMachine;
using CargoTrack.Business.Tracking;
using CargoTrack.DataAccess.Extensions;
using CargoTrack.DataAccess.Repositories.Abstract;
using CargoTrack.DTO.Cargos;
using CargoTrack.DTO.Common;
using CargoTrack.DTO.Pricing;
using CargoTrack.Entity.Common;
using CargoTrack.Entity.Entities;
using CargoTrack.Entity.Enums;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using System.Reflection;

namespace CargoTrack.Business.Services.Concrete;

public class CargoService : ICargoService
{
    private const string TrackingNumberIndex = "IX_Cargos_TrackingNumber";
    private const int MaxSaveAttempts = 3;

    // Düzeltme hareketlerinin açıklama öneki: zaman çizelgesinde insan gözü için işaret.
    // (Düzeltme olup olmadığına karar veren kural bu metin DEĞİL → IsCorrectionMovement)
    public const string CorrectionPrefix = "DÜZELTME: ";

    private readonly IRepository<Cargo> _cargoRepository;
    private readonly IRepository<CargoMovement> _movementRepository;
    private readonly IRepository<Customer> _customerRepository;
    private readonly IRepository<Address> _addressRepository;
    private readonly IRepository<Branch> _branchRepository;
    private readonly IRepository<City> _cityRepository;
    private readonly IRepository<Employee> _employeeRepository;
    private readonly IRepository<TransferCenter> _transferCenterRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICargoPricingService _pricingService;
    private readonly ITrackingNumberGenerator _trackingNumberGenerator;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditLogService _auditLog;
    private readonly TimeProvider _timeProvider;
    private readonly IValidator<CargoCreateDto> _validator;
    private readonly IValidator<CargoStatusChangeDto> _statusChangeValidator;
    private readonly IValidator<CargoCorrectionDto> _correctionValidator;
    private readonly IRepository<Delivery> _deliveryRepository;
    private readonly IValidator<CargoDeliverDto> _deliverValidator;
    private readonly DeliveryCodeHasher _deliveryCodeHasher;
    private readonly ISmsSender _smsSender;
    private readonly ILogger<CargoService> _logger;
    private readonly IRepository<DeliveryException> _deliveryExceptionRepository;
    private readonly IValidator<CargoDeliveryFailDto> _deliveryFailValidator;

    public CargoService(
        IRepository<Cargo> cargoRepository,
        IRepository<CargoMovement> movementRepository,
        IRepository<Customer> customerRepository,
        IRepository<Address> addressRepository,
        IRepository<Branch> branchRepository,
        IRepository<City> cityRepository,
        IRepository<Employee> employeeRepository,
        IRepository<TransferCenter> transferCenterRepository,
        IUnitOfWork unitOfWork,
        ICargoPricingService pricingService,
        ITrackingNumberGenerator trackingNumberGenerator,
        ICurrentUserService currentUser,
        IAuditLogService auditLog,
        TimeProvider timeProvider,
        IValidator<CargoCreateDto> validator,
        IValidator<CargoStatusChangeDto> statusChangeValidator,
        IValidator<CargoCorrectionDto> correctionValidator,
        IRepository<Delivery> deliveryRepository,
        IValidator<CargoDeliverDto> deliverValidator,
        DeliveryCodeHasher deliveryCodeHasher,
        ISmsSender smsSender,
        ILogger<CargoService> logger,
        IRepository<DeliveryException> deliveryExceptionRepository,
        IValidator<CargoDeliveryFailDto> deliveryFailValidator)
    {
        _cargoRepository = cargoRepository;
        _movementRepository = movementRepository;
        _customerRepository = customerRepository;
        _addressRepository = addressRepository;
        _branchRepository = branchRepository;
        _cityRepository = cityRepository;
        _employeeRepository = employeeRepository;
        _transferCenterRepository = transferCenterRepository;
        _unitOfWork = unitOfWork;
        _pricingService = pricingService;
        _trackingNumberGenerator = trackingNumberGenerator;
        _currentUser = currentUser;
        _auditLog = auditLog;
        _timeProvider = timeProvider;
        _validator = validator;
        _statusChangeValidator = statusChangeValidator;
        _correctionValidator = correctionValidator;
        _deliveryRepository = deliveryRepository;
        _deliverValidator = deliverValidator;
        _deliveryCodeHasher = deliveryCodeHasher;
        _smsSender = smsSender;
        _logger = logger;
        _deliveryExceptionRepository = deliveryExceptionRepository;
        _deliveryFailValidator = deliveryFailValidator;
    }

    public async Task<CargoQuoteResultDto> QuoteAsync(CargoCreateDto dto)
    {
        var actor = await GetActingEmployeeAsync();
        return await CalculateQuoteAsync(actor.BranchId, dto, Now());
    }

    public async Task<int> CreateAsync(CargoCreateDto dto)
    {
        await _validator.ValidateOrThrowAsync(dto);
        Normalize(dto);

        // 1) KİM, HANGİ ŞUBEDE? Çıkış şubesi formdan DEĞİL, işlemi yapan personelden gelir.
        var actor = await GetActingEmployeeAsync();

        // 2) Gönderici, alıcı, adres: kayıtlı olan seçildiyse doğrula; yeni ise sepete ekle (henüz kayıt yok)
        var sender = await ResolveCustomerAsync(dto.SenderCustomerId, dto.SenderFirstName, dto.SenderLastName, dto.SenderPhone, "Gönderici");
        var receiver = await ResolveCustomerAsync(dto.ReceiverCustomerId, dto.ReceiverFirstName, dto.ReceiverLastName, dto.ReceiverPhone, "Alıcı");
        var address = await ResolveAddressAsync(dto, receiver);

        // 3) Varış şubesi, alıcı adresinin ilinde olmalı.
        // Olmasaydı: Van'daki adrese giden kargo için "aynı il" şubesi seçilip şehir içi fiyat ödenebilirdi.
        var destinationCityId = await _branchRepository.GetQueryable()
            .Where(b => b.Id == dto.DestinationBranchId)
            .Select(b => (int?)b.CityId)
            .FirstOrDefaultAsync()
            ?? throw new BusinessException("Varış şubesi bulunamadı.");

        if (destinationCityId != address.CityId)
            throw new BusinessException("Varış şubesi, alıcı adresinin bulunduğu ilde olmalıdır.");

        // 4) Fiyat + SLA: önizlemeyle AYNI metot. Formdan fiyat gelmez, burada yeniden hesaplanır.
        var now = Now();
        var quote = await CalculateQuoteAsync(actor.BranchId, dto, now);

        // 5) Anın fotoğrafı: fiyat, desi, tahmini teslim kayda yazılır; tarife yarın değişse de bu kargo değişmez.
        var cargo = new Cargo
        {
            TrackingNumber = await _trackingNumberGenerator.GenerateAsync(),
            Status = CargoStatus.Created,
            Content = dto.Content,

            Weight = dto.Weight,
            Width = dto.Width,
            Length = dto.Length,
            Height = dto.Height,
            Desi = quote.Price.Desi,
            ChargeableWeight = quote.Price.ChargeableWeight,

            DeliveryType = dto.DeliveryType,
            ExtraServices = CombineExtraServices(dto.ExtraServices),
            Price = quote.Price.TotalPrice,
            EstimatedDeliveryDate = quote.EstimatedDeliveryDate,

            SenderCustomer = sender,
            ReceiverCustomer = receiver,
            ReceiverAddress = address,

            OriginBranchId = actor.BranchId,
            DestinationBranchId = dto.DestinationBranchId,
            // Kargo fiziksel olarak gişede, yani çıkış şubesinde. (Sonraki her değişiklik Faz 8'de ChangeStatusAsync'ten.)
            CurrentBranchId = actor.BranchId
        };

        // 6) İlk hareket: geçmişin ilk satırı. FromStatus = null → "öncesi yok".
        var movement = new CargoMovement
        {
            Cargo = cargo,
            FromStatus = null,
            ToStatus = CargoStatus.Created,
            MovementDate = now,
            BranchId = actor.BranchId,
            EmployeeId = actor.EmployeeId,
            Description = "Kargo şubede kabul edildi."
        };

        await _cargoRepository.AddAsync(cargo);
        await _movementRepository.AddAsync(movement);

        // 7) İKİ SaveChanges, TEK TRANSACTION.
        // Neden iki? AuditLog.EntityId = cargo.Id ister; yeni kargonun Id'sini SQL Server ancak INSERT'te verir.
        // (AuditLog'da Cargo'ya FK yok — bilerek — o yüzden EF Id'yi kendisi bağlayamaz.)
        // Neden transaction? Kargo yazılıp log yazılamazsa "kaydı olmayan kargo" kalırdı: ya ikisi ya hiçbiri.
        await _unitOfWork.BeginTransactionAsync();
        try
        {
            // a) Müşteriler + adres + kargo + hareket. EF ekleme sırasını ilişkilerden kendisi çıkarır.
            //    Takip no çakışırsa yeniden dener: dış transaction varken EF her SaveChanges'tan önce
            //    savepoint koyar, başarısız deneme sadece o noktaya geri sarılır, transaction yaşamaya devam eder.
            await SaveWithTrackingNumberRetryAsync(cargo);

            // b) Artık Id belli → log. VERİ MİNİMİZASYONU: gönderici/alıcı adı, telefon, adres YAZILMAZ.
            //    Log silinmeyen, geniş kitlenin okuduğu bir tablo; kişisel veri zaten kendi tablosunda (KVKK).
            await _auditLog.AddAsync(AuditActionType.Create, nameof(Cargo), cargo.Id,
                oldValues: null,
                newValues: new
                {
                    cargo.TrackingNumber,
                    cargo.Status,
                    cargo.Price,
                    cargo.OriginBranchId,
                    cargo.DestinationBranchId,
                    cargo.DeliveryType,
                    cargo.EstimatedDeliveryDate
                },
                description: $"Kargo kabul edildi: {cargo.TrackingNumber}");
            await _unitOfWork.SaveChangesAsync();

            await _unitOfWork.CommitTransactionAsync();
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync();
            throw;   // "throw ex;" değil: orijinal stack trace korunur
        }

        return cargo.Id;
    }

    public async Task<CargoSummaryDto> GetSummaryAsync(int id)
        // Filtre SORGUDA: başka şubenin kargo Id'si elle yazılırsa "bulunamadı" (varlığı da sızmaz)
        => await ScopedCargos(GetBranchScope())
               .Where(c => c.Id == id)
               .Select(SummaryProjection)
               .FirstOrDefaultAsync()
           ?? throw new NotFoundException("Kargo bulunamadı.");

    // Kabul fişi ve detay ekranı AYNI alanları gösterir → projeksiyon tek yerde.
    // Expression olduğu için EF bunu SQL'e çevirir (sadece bu kolonlar SELECT edilir, entity belleğe gelmez).
    private static readonly Expression<Func<Cargo, CargoSummaryDto>> SummaryProjection = c => new CargoSummaryDto
    {
        Id = c.Id,
        TrackingNumber = c.TrackingNumber,
        Status = c.Status,
        CreatedDate = c.CreatedDate,
        Content = c.Content,
        SenderName = c.SenderCustomer.FirstName + " " + c.SenderCustomer.LastName,
        SenderPhone = c.SenderCustomer.Phone,
        ReceiverName = c.ReceiverCustomer.FirstName + " " + c.ReceiverCustomer.LastName,
        ReceiverPhone = c.ReceiverCustomer.Phone,
        ReceiverAddress = c.ReceiverAddress.AddressLine + ", " + c.ReceiverAddress.District + " / " + c.ReceiverAddress.City.Name,
        OriginBranch = c.OriginBranch.Code + " - " + c.OriginBranch.Name,
        DestinationBranch = c.DestinationBranch.Code + " - " + c.DestinationBranch.Name,
        Weight = c.Weight,
        Desi = c.Desi,
        ChargeableWeight = c.ChargeableWeight,
        DeliveryType = c.DeliveryType,
        ExtraServices = c.ExtraServices,
        Price = c.Price,
        EstimatedDeliveryDate = c.EstimatedDeliveryDate
    };

    // ================= FAZ 8.3: LİSTE, DETAY, DÜZELTME =================

    public async Task<PagedResult<CargoListDto>> GetListAsync(CargoListFilterDto filter)
    {
        var query = ScopedCargos(GetBranchScope());

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            // " myc-2026-849251 " → "MYC-2026-849251". Tam numara → eşitlik (unique index'te arama, tek satır).
            // Parça ("849251" ya da "MYC-2026") → LIKE '%...%' (index'i tarar ama gişede numaranın sonunu yazmak pratik).
            var term = TrackingNumber.Normalize(filter.Search);
            query = TrackingNumber.IsValid(term)
                ? query.Where(c => c.TrackingNumber == term)
                : query.Where(c => c.TrackingNumber.Contains(term));
        }

        if (filter.Status is CargoStatus status)
            query = query.Where(c => c.Status == status);

        // "Bugün" C#'ta hesaplanıp parametre olarak SQL'e gider (DB sunucusunun saatine değil TimeProvider'a güveniriz)
        var today = Now().Date;

        return await query
            .OrderByDescending(c => c.CreatedDate).ThenByDescending(c => c.Id)
            .Select(c => new CargoListDto
            {
                Id = c.Id,
                TrackingNumber = c.TrackingNumber,
                Status = c.Status,
                OriginBranchCode = c.OriginBranch.Code,
                DestinationBranchCode = c.DestinationBranch.Code,
                CurrentLocation = c.CurrentBranch != null ? c.CurrentBranch.Code
                                : c.CurrentTransferCenter != null ? c.CurrentTransferCenter.Code
                                : null,
                IsAtTransferCenter = c.CurrentTransferCenterId != null,
                EstimatedDeliveryDate = c.EstimatedDeliveryDate,
                CreatedDate = c.CreatedDate,
                // Saklanmaz, her sorguda hesaplanır (SQL'de CASE WHEN). Kural: IsDelayed(...) ile aynı.
                IsDelayed = c.EstimatedDeliveryDate < today
                            && c.Status != CargoStatus.Delivered
                            && c.Status != CargoStatus.ReturnedToSender
            })
            .ToPagedResultAsync(filter.Page);
    }

    public async Task<CargoDetailDto> GetDetailAsync(int id)
    {
        var branchId = GetBranchScope();

        // 1) Özet + YETKİ: şube filtresi burada. Sonraki sorgular bu kapıdan geçmiş Id ile çalışır.
        var summary = await ScopedCargos(branchId)
                          .Where(c => c.Id == id)
                          .Select(SummaryProjection)
                          .FirstOrDefaultAsync()
                      ?? throw new NotFoundException("Kargo bulunamadı.");

        // 2) Konum + "aynı il mi?" (sonraki durum seçenekleri buna bağlı: TM atlama sadece aynı ilde)
        var state = await _cargoRepository.GetQueryable()
            .Where(c => c.Id == id)
            .Select(c => new
            {
                c.CurrentTransferCenterId,
                c.CurrentBranchId,
                c.OriginBranchId,
                c.DestinationBranchId,
                DestinationTransferCenterId = (int?)c.DestinationBranch.TransferCenterId,
                HasDeliveryCode = c.DeliveryCodeHash != null,   // sadece "var mı" — hash'in kendisi ekrana gelmez
                c.DeliveryCodeFailedAttempts,
                CurrentLocation = c.CurrentBranch != null ? c.CurrentBranch.Code + " - " + c.CurrentBranch.Name
                                : c.CurrentTransferCenter != null ? c.CurrentTransferCenter.Code + " - " + c.CurrentTransferCenter.Name
                                : null,
                IsSameCity = c.OriginBranch.CityId == c.DestinationBranch.CityId
            })
            .FirstAsync();

        // 3) Hareket geçmişi: eskiden yeniye. Aynı saniyedeki iki hareket için Id ikinci anahtar (sıra sabit kalsın).
        var movements = await _movementRepository.GetQueryable()
            .Where(m => m.CargoId == id)
            .OrderBy(m => m.MovementDate).ThenBy(m => m.Id)
            .Select(m => new CargoMovementDto
            {
                FromStatus = m.FromStatus,
                ToStatus = m.ToStatus,
                MovementDate = m.MovementDate,
                Location = m.Branch != null ? m.Branch.Code + " - " + m.Branch.Name
                         : m.TransferCenter != null ? m.TransferCenter.Code + " - " + m.TransferCenter.Name
                         : null,
                IsTransferCenter = m.TransferCenterId != null,
                PerformedBy = m.EmployeeId == null
                    ? "Merkez operasyon"
                    : m.Employee!.FirstName + " " + m.Employee.LastName,
                Description = m.Description,
                IsCorrection = m.FromStatus == m.ToStatus && m.EmployeeId != null   // → IsCorrectionMovement
            })
            .ToListAsync();

        // 3b) Faz 10: başarısız teslim denemeleri (eskiden yeniye). Açıklama serbest metin → sadece personel ekranında.
        var attempts = await _deliveryExceptionRepository.GetQueryable()
            .Where(x => x.CargoId == id)
            .OrderBy(x => x.AttemptDate).ThenBy(x => x.Id)
            .Select(x => new DeliveryAttemptDto
            {
                AttemptDate = x.AttemptDate,
                Reason = x.Reason,
                Description = x.Description,
                ReportedBy = x.Employee.FirstName + " " + x.Employee.LastName
            })
            .ToListAsync();

        var isAdmin = _currentUser.IsInRole(RoleNames.Admin);

        // 4) Genel formun seçenekleri: durum makinesinden (özel kapılar hariç).
        // TM → TM aktarma listeden çıkarılır: hedef TM seçimi isteyen ayrı bir form (sadece Admin).
        // Faz 9 (iyileştirme 1): kullanıcının YAPAMAYACAĞI seçenekler de listeden çıkar (ör. kargo İstanbul'dayken
        // varış şubesine "Gönderici şubesinde"). Asıl kilit hâlâ serviste (ResolveTransitionAsync); bu sadece kolaylık.
        var nextStatuses = CargoStateMachine.GetNextStatuses(summary.Status, state.IsSameCity)
            .Where(s => !(summary.Status == CargoStatus.AtTransferCenter && s == CargoStatus.AtTransferCenter))
            .Where(s => CanOfferTransition(summary.Status, s, branchId, state.CurrentBranchId,
                                           state.DestinationBranchId, state.CurrentTransferCenterId, state.DestinationTransferCenterId))
            // Faz 10.2: deneme hakkı bitmişse "yeniden dağıtım" seçeneği gösterilmez (asıl kilit ChangeStatusAsync 5b)
            .Where(s => !(s == CargoStatus.OutForDelivery && DeliveryAttempts.IsExhausted(attempts.Count)))
            .ToList();

        // 5) Teslim bilgisi (sadece teslim edilmiş kargoda). Teslim alanın adı burada, harekette/audit'te değil.
        var delivery = summary.Status != CargoStatus.Delivered ? null
            : await _deliveryRepository.GetQueryable()
                .Where(d => d.CargoId == id)
                .Select(d => new CargoDeliveryInfoDto
                {
                    DeliveredDate = d.DeliveredDate,
                    ReceivedByName = d.ReceivedByName,
                    ReceiverRelation = d.ReceiverRelation,
                    Note = d.Note,
                    DeliveredBy = d.Employee.FirstName + " " + d.Employee.LastName
                })
                .FirstOrDefaultAsync();

        return new CargoDetailDto
        {
            Summary = summary,
            CurrentLocation = state.CurrentLocation,
            IsAtTransferCenter = state.CurrentTransferCenterId.HasValue,
            CurrentTransferCenterId = state.CurrentTransferCenterId,
            IsDelayed = IsDelayed(summary.EstimatedDeliveryDate, summary.Status, Now().Date),
            Movements = movements,
            NextStatuses = nextStatuses,
            CanTransferBetweenCenters = isAdmin && summary.Status == CargoStatus.AtTransferCenter,
            CanAddCorrection = !isAdmin,
            // Teslimatı kargoyu dağıtıma çıkaran (şu an bulunduğu) şubenin personeli girer.
            CanDeliver = !isAdmin && summary.Status == CargoStatus.OutForDelivery && state.CurrentBranchId == branchId,
            HasDeliveryCode = state.HasDeliveryCode,
            DeliveryCodeFailedAttempts = state.DeliveryCodeFailedAttempts,
            DeliveryCodeMaxAttempts = DeliveryCode.MaxFailedAttempts,
            Delivery = delivery,
            DeliveryAttempts = attempts,
            MaxDeliveryAttempts = DeliveryAttempts.MaxFailedAttempts,
            CanCompleteReturn = CanCompleteReturn(summary.Status, branchId, state.OriginBranchId)
        };
    }

    // "Bu kullanıcıya bu seçeneği gösterelim mi?" — ResolveTransitionAsync'teki konum/yetki kurallarının ekran hali.
    // SAF (DB yok) → birim testli. actorBranchId null = Admin (şube kontrolünden muaf, konum kuralından değil).
    public static bool CanOfferTransition(CargoStatus from, CargoStatus to, int? actorBranchId,
        int? currentBranchId, int destinationBranchId, int? currentTransferCenterId, int? destinationTransferCenterId)
    {
        switch (to)
        {
            case CargoStatus.AtOriginBranch:
            case CargoStatus.AtTransferCenter:
            case CargoStatus.OutForDelivery:
                // Şubeden yapılan işlemler: kargo şu an bu şubede olmalı
                return actorBranchId is null || actorBranchId == currentBranchId;

            case CargoStatus.AtDestinationBranch:
                // Teslim alan varış şubesi; TM'den alınıyorsa kargo varış şubesinin TM'sinde olmalı
                if (from == CargoStatus.AtTransferCenter && currentTransferCenterId != destinationTransferCenterId)
                    return false;
                return actorBranchId is null || actorBranchId == destinationBranchId;

            default:
                return false;
        }
    }

    // DÜZELTME HAREKETİ — geçmiş SİLİNMEZ ve DEĞİŞTİRİLMEZ (append-only).
    // Yanlış girilmiş bir hareketi UPDATE/DELETE ile düzeltseydik: "kargo 14:00'te TM'deydi" bilgisi iz bırakmadan
    // kaybolur, kim neyi neden değiştirdi sorusunun cevabı kalmazdı. Bunun yerine açıklamalı YENİ bir satır eklenir.
    // Düzeltme kargonun durumunu/konumunu DEĞİŞTİRMEZ: yanlış bir durum ilerlemesinin telafisi durum makinesinde
    // geri dönüş açmak değil, notla kayda geçirip operasyonu doğru yoldan sürdürmektir.
    public async Task AddCorrectionAsync(CargoCorrectionDto dto)
    {
        await _correctionValidator.ValidateOrThrowAsync(dto);
        var description = dto.Description.Trim();

        // 1) KİM? Sadece şube personeli. Admin'in personel kaydı yok → hareketin EmployeeId'si boş kalırdı ve
        //    düzeltmeyi TM aktarmasından ayıran kural (IsCorrectionMovement) bozulurdu.
        if (_currentUser.IsInRole(RoleNames.Admin))
            throw new BusinessException("Düzeltme hareketini sadece şube personeli girebilir.");

        var actor = await GetActingEmployeeAsync();   // yazma işlemi → DB'deki güncel şube

        // 2) Sadece şubesini ilgilendiren kargo (IDOR → 404). Kargo güncellenmeyecek → takipsiz, sadece gereken kolonlar.
        var cargo = await ScopedCargos(actor.BranchId)
                        .Where(c => c.Id == dto.CargoId)
                        .Select(c => new { c.Id, c.Status, c.CurrentBranchId, c.CurrentTransferCenterId })
                        .FirstOrDefaultAsync()
                    ?? throw new NotFoundException("Kargo bulunamadı.");

        if (cargo.Status != dto.ExpectedStatus)
            throw new BusinessException("Kargonun durumu siz bu ekrandayken değişmiş. Sayfayı yenileyip tekrar deneyin.");

        // 3) Yeni satır: From = To = mevcut durum, yer = mevcut konum, yapan = personel.
        await _movementRepository.AddAsync(new CargoMovement
        {
            CargoId = cargo.Id,
            FromStatus = cargo.Status,
            ToStatus = cargo.Status,
            MovementDate = Now(),
            BranchId = cargo.CurrentBranchId,
            TransferCenterId = cargo.CurrentTransferCenterId,
            EmployeeId = actor.EmployeeId,
            Description = CorrectionPrefix + description
        });

        // 4) Denetim kaydı (Update: kargonun geçmişi güncellendi). Hareket Id'si henüz yok → EntityId = kargo.
        await _auditLog.AddAsync(AuditActionType.Update, nameof(Cargo), cargo.Id,
            oldValues: null,
            newValues: new { cargo.Status, cargo.CurrentBranchId, cargo.CurrentTransferCenterId },
            description: "Düzeltme hareketi: " + description);

        // 5) TEK SaveChanges: hareket + log birlikte.
        await _unitOfWork.SaveChangesAsync();
    }

    // DÜZELTME Mİ? Kural: FromStatus == ToStatus VE işlemi bir personel yaptı (EmployeeId dolu).
    // Neden açıklamadaki "DÜZELTME:" önekine bakmıyoruz? Açıklama serbest metin: Admin TM aktarmasına
    // "DÜZELTME: ..." yazarsa yanlış sınıflanırdı. Yapısal kural ise iki kapıdan geliyor:
    //   - From == To olan hareketler sadece iki yoldan doğar: TM → TM aktarma ve düzeltme
    //     (durum makinesinde başka "kendine geçiş" yok; ilk hareketin FromStatus'u null).
    //   - TM → TM aktarmayı SADECE Admin yapar (EmployeeId null) — ResolveTransitionAsync;
    //     düzeltmeyi SADECE personel yapar (EmployeeId dolu) — AddCorrectionAsync.
    // İleride TM personeli eklenirse bu kural gözden geçirilmeli (o zaman hareket tablosuna IsCorrection kolonu).
    // Not: Projeksiyonda aynı ifade SQL'e çevrilebilsin diye satır içi yazıldı; bu metot kuralın belgesi ve tek C# hali.
    public static bool IsCorrectionMovement(CargoStatus? fromStatus, CargoStatus toStatus, int? employeeId)
        => fromStatus == toStatus && employeeId != null;

    // Gecikme: tahmini teslim günü geçti ve kargo son durumda değil. (Listede aynı kural SQL'de.)
    public static bool IsDelayed(DateTime estimatedDeliveryDate, CargoStatus status, DateTime today)
        => estimatedDeliveryDate < today
           && status != CargoStatus.Delivered
           && status != CargoStatus.ReturnedToSender;

    // ================= FAZ 8: DURUM MAKİNESİ =================
    // Sıra önemli: ucuz ve genel kontroller önce, veriye bakanlar sonra; HİÇBİR şey kontrol bitmeden değişmez.
    public async Task ChangeStatusAsync(CargoStatusChangeDto dto)
    {
        await _statusChangeValidator.ValidateOrThrowAsync(dto);
        dto.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();

        // 1) ÖZEL KAPI: teslim / başarısız deneme / iade buradan verilemez (kuralın tek kapısı).
        // Olmasaydı: Faz 9'daki teslim kodu doğrulaması bu genel yoldan atlatılabilirdi.
        if (CargoStateMachine.RequiresSpecialGate(dto.NewStatus))
            throw new BusinessException($"'{StatusName(dto.NewStatus)}' durumu genel hareket ekranından verilemez; ilgili teslimat/iade ekranını kullanın.");

        // 2) KİM? Admin = merkez operasyon (şubesi yok). Diğerleri: yazma işlemi → personel DB'den (claim ≤1 dk eski olabilir).
        var isAdmin = _currentUser.IsInRole(RoleNames.Admin);
        (int EmployeeId, int BranchId)? actor = isAdmin ? null : await GetActingEmployeeAsync();
        var actorBranchId = actor?.BranchId;

        // 3) Kargoyu TAKİPLİ oku (güncellenecek). Şube filtresi SORGUDA: başka şubenin kargosu → 404 (IDOR).
        var cargo = await ScopedCargos(actorBranchId, asNoTracking: false)
                        .Include(c => c.OriginBranch)
                        .Include(c => c.DestinationBranch)
                        .FirstOrDefaultAsync(c => c.Id == dto.CargoId)
                    ?? throw new NotFoundException("Kargo bulunamadı.");

        // 4) ESKİ EKRAN: kullanıcı "Gönderici şubesinde" görüp karar verdi ama kargo bu arada ilerlemiş olabilir.
        if (cargo.Status != dto.ExpectedStatus)
            throw new BusinessException("Kargonun durumu siz bu ekrandayken değişmiş. Sayfayı yenileyip tekrar deneyin.");

        // 5) GEÇİŞ TABLOSU (saf, birim testli). TM atlama sadece aynı ilde (Faz 8 kararı).
        var fromStatus = cargo.Status;
        var isSameCity = cargo.OriginBranch.CityId == cargo.DestinationBranch.CityId;

        if (!CargoStateMachine.CanTransition(fromStatus, dto.NewStatus, isSameCity))
        {
            var reason = fromStatus == CargoStatus.AtOriginBranch && dto.NewStatus == CargoStatus.AtDestinationBranch
                ? " Farklı illere giden kargo transfer merkezinden geçmek zorundadır."
                : "";
            throw new BusinessException($"'{StatusName(fromStatus)}' durumundaki kargo '{StatusName(dto.NewStatus)}' durumuna geçirilemez.{reason}");
        }

        // 5b) FAZ 10.2: deneme hakkı bitmiş kargo yeniden dağıtıma ÇIKAMAZ. Normalde bu duruma hiç düşülmez
        //     (3. denemede iade otomatik başlar); bu satır ikinci kilit (eski veri, elle DB değişikliği).
        if (fromStatus == CargoStatus.DeliveryFailed && dto.NewStatus == CargoStatus.OutForDelivery
            && DeliveryAttempts.IsExhausted(await _deliveryExceptionRepository.GetQueryable().CountAsync(x => x.CargoId == cargo.Id)))
            throw new BusinessException($"Bu kargo {DeliveryAttempts.MaxFailedAttempts} kez teslim edilemedi; yeniden dağıtıma çıkamaz, iade edilmelidir.");

        // 6) YETKİ + YENİ KONUM: geçişe göre "kim yapabilir" ve "kargo nereye gidiyor".
        var target = await ResolveTransitionAsync(cargo, dto, actorBranchId);

        // 7) Durum ve konum BİRLİKTE değişir; CurrentBranch/TM denormalizasyonu sadece burada güncellenir.
        //    Eski konumu önce sakla: denetim kaydının "önce" fotoğrafı.
        var oldBranchId = cargo.CurrentBranchId;
        var oldTransferCenterId = cargo.CurrentTransferCenterId;
        cargo.Status = dto.NewStatus;
        cargo.CurrentBranchId = target.BranchId;
        cargo.CurrentTransferCenterId = target.TransferCenterId;

        // 7b) FAZ 9 — TESLİM KODU: dağıtıma HER çıkışta (ilk ve yeniden dağıtım) YENİ kod.
        //     Eski kod bu satırda geçersiz olur (hash'in üstüne yazılır), deneme sayacı sıfırlanır.
        //     DB'ye kodun kendisi değil HMAC'i yazılır. Düz kod sadece bu metodun içinde yaşar → SMS'e gider.
        //     Hareket açıklamasına, audit'e, log'a KOD YAZILMAZ: personel görürse kanıt değeri kalmaz.
        IssuedDeliveryCode? issuedCode = null;
        if (dto.NewStatus == CargoStatus.OutForDelivery)
            issuedCode = await IssueDeliveryCodeAsync(cargo);

        // 8) Hareket: geçmiş SİLİNMEZ, sadece eklenir (append-only). Eski/yeni durum, yer, personel, açıklama.
        await _movementRepository.AddAsync(new CargoMovement
        {
            CargoId = cargo.Id,
            FromStatus = fromStatus,
            ToStatus = dto.NewStatus,
            MovementDate = Now(),
            BranchId = target.BranchId,
            TransferCenterId = target.TransferCenterId,
            EmployeeId = actor?.EmployeeId,           // Admin'in personel kaydı yok → null
            Description = dto.Description ?? target.DefaultDescription
        });

        // 9) Denetim kaydı: kargo zaten var (Id belli) → hareketle AYNI SaveChanges'a girer, transaction gerekmez.
        await _auditLog.AddAsync(AuditActionType.StatusChange, nameof(Cargo), cargo.Id,
            oldValues: new { Status = fromStatus, CurrentBranchId = oldBranchId, CurrentTransferCenterId = oldTransferCenterId },
            newValues: new { cargo.Status, cargo.CurrentBranchId, cargo.CurrentTransferCenterId },
            description: $"Durum: {StatusName(fromStatus)} → {StatusName(dto.NewStatus)}");

        // 10) TEK SaveChanges: durum + konum + hareket + log ya hep birlikte yazılır ya hiç.
        try
        {
            await _unitOfWork.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            // Okuma ile yazma arasındaki milisaniyelerde başka biri kargoyu ilerletti:
            // UPDATE ... WHERE Status = @okunan → 0 satır. Hareket ve log da yazılmadı (aynı transaction).
            throw new BusinessException("Kargo bu sırada başka bir kullanıcı tarafından güncellendi. Sayfayı yenileyip tekrar deneyin.");
        }

        // 11) SMS, kayıt BAŞARILI olduktan SONRA gider. SMS dış sistemdir, transaction'a giremez (geri alınamaz).
        //     Önce gönderseydik ve SaveChanges patlasaydı alıcının elinde DB'de olmayan bir kod kalırdı.
        if (issuedCode is not null)
            await SendDeliveryCodeSmsAsync(cargo, issuedCode);
    }

    // Yeni teslim kodu: üret → HMAC'ini kargoya yaz → sayaç sıfır. Eski kod bu anda geçersiz olur.
    // Düz kod sadece dönüş değerinde yaşar (SMS'e gider), hiçbir yere kaydedilmez.
    // Kullanan iki kapı: dağıtıma çıkış (ChangeStatusAsync) ve "yeni kod gönder" (ResendDeliveryCodeAsync).
    private async Task<IssuedDeliveryCode> IssueDeliveryCodeAsync(Cargo cargo)
    {
        var plainCode = DeliveryCode.Generate();
        cargo.DeliveryCodeHash = _deliveryCodeHasher.Hash(plainCode);
        cargo.DeliveryCodeFailedAttempts = 0;

        // Telefonu SaveChanges'tan ÖNCE oku: sadece tek kolon, alıcının diğer bilgileri gelmez.
        var receiverPhone = await _customerRepository.GetQueryable()
            .Where(c => c.Id == cargo.ReceiverCustomerId)
            .Select(c => c.Phone)
            .FirstOrDefaultAsync();

        return new IssuedDeliveryCode(plainCode, receiverPhone);
    }

    private sealed record IssuedDeliveryCode(string PlainCode, string? ReceiverPhone);

    // SMS gitmezse kargo yine dağıtımda kalır (DB doğru). Hatayı yutmuyoruz, LOG'luyoruz ama kullanıcıya 500 de
    // göstermiyoruz: durum değişikliği gerçekten yapıldı, "hata" görürse tekrar basar ve "eski ekran" hatası alır.
    // Çözüm yolu 9.2/9.3: şube "yeni kod gönder" ile yeni kod üretir.
    private async Task SendDeliveryCodeSmsAsync(Cargo cargo, IssuedDeliveryCode issued)
    {
        var (plainDeliveryCode, receiverPhone) = (issued.PlainCode, issued.ReceiverPhone);
        if (string.IsNullOrWhiteSpace(receiverPhone))
        {
            _logger.LogError("Teslim kodu gönderilemedi: alıcı telefonu yok. Kargo {CargoId}", cargo.Id);
            return;
        }

        try
        {
            await _smsSender.SendAsync(receiverPhone,
                $"CargoTrack: {cargo.TrackingNumber} numaralı kargonuz dağıtıma çıktı. " +
                $"Teslim kodunuz: {plainDeliveryCode}. Kodu sadece teslim anında kuryeye söyleyiniz.");
        }
        catch (Exception ex)
        {
            // Log'a KOD yazılmaz, sadece kargo Id'si.
            _logger.LogError(ex, "Teslim kodu SMS'i gönderilemedi. Kargo {CargoId}", cargo.Id);
        }
    }

    // ================= FAZ 9: DAĞITIM LİSTESİ + TESLİMAT =================

    // Şubenin bugünkü dağıtım listesi: şu an bu şubeden dağıtımda olan kargolar. Kurye adres ve telefona ihtiyaç duyar.
    // Sayfalama yok (bir şubenin günlük dağıtımı yüzlerle sınırlı); tahmini teslimi en erken olan önce.
    public async Task<IReadOnlyList<DistributionListItemDto>> GetDistributionListAsync()
    {
        var branchId = RequireBranchId();   // Admin'in şubesi yok → fail closed
        var today = Now().Date;

        return await _cargoRepository.GetQueryable()
            .Where(c => c.Status == CargoStatus.OutForDelivery && c.CurrentBranchId == branchId)
            .OrderBy(c => c.EstimatedDeliveryDate).ThenBy(c => c.TrackingNumber)
            .Select(c => new DistributionListItemDto
            {
                Id = c.Id,
                TrackingNumber = c.TrackingNumber,
                ReceiverName = c.ReceiverCustomer.FirstName + " " + c.ReceiverCustomer.LastName,
                ReceiverPhone = c.ReceiverCustomer.Phone,
                ReceiverAddress = c.ReceiverAddress.AddressLine + ", " + c.ReceiverAddress.District + " / " + c.ReceiverAddress.City.Name,
                DeliveryType = c.DeliveryType,
                EstimatedDeliveryDate = c.EstimatedDeliveryDate,
                IsDelayed = c.EstimatedDeliveryDate < today,   // dağıtımdaki kargo zaten teslim/iade edilmemiş
                DispatchedAt = c.Movements
                    .Where(m => m.ToStatus == CargoStatus.OutForDelivery)
                    .Max(m => (DateTime?)m.MovementDate),
                HasDeliveryCode = c.DeliveryCodeHash != null,
                DeliveryCodeFailedAttempts = c.DeliveryCodeFailedAttempts,
                FailedDeliveryAttempts = c.DeliveryExceptions.Count()
            })
            .ToListAsync();
    }

    // TESLİMİN TEK KAPISI. "Teslim edildi" durumuna başka hiçbir yoldan gidilemez (ChangeStatusAsync özel kapıyı reddeder).
    // Sıra: ucuz kontroller → kim → kargo (şube filtreli) → eski ekran → durum → konum → kod var/kilitli mi → DOĞRULAMA.
    public async Task DeliverAsync(CargoDeliverDto dto)
    {
        // Kurye kodu "123 456" diye yazabilir → boşlukları at. Metinler kırpılır.
        dto.DeliveryCode = (dto.DeliveryCode ?? string.Empty).Replace(" ", "");
        dto.ReceivedByName = (dto.ReceivedByName ?? string.Empty).Trim();
        dto.ReceiverRelation = string.IsNullOrWhiteSpace(dto.ReceiverRelation) ? null : dto.ReceiverRelation.Trim();
        dto.Note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim();
        await _deliverValidator.ValidateOrThrowAsync(dto);

        // 1) KİM? Teslimi sahadaki şube personeli girer (Delivery.EmployeeId zorunlu). Admin'in personel kaydı yok.
        if (_currentUser.IsInRole(RoleNames.Admin))
            throw new BusinessException("Teslimatı sadece şube personeli girebilir.");
        var actor = await GetActingEmployeeAsync();

        // 2) Kargo TAKİPLİ + şube filtreli (başka şubenin kargosu → 404)
        var cargo = await ScopedCargos(actor.BranchId, asNoTracking: false)
                        .FirstOrDefaultAsync(c => c.Id == dto.CargoId)
                    ?? throw new NotFoundException("Kargo bulunamadı.");

        // 3) Eski ekran
        if (cargo.Status != dto.ExpectedStatus)
            throw new BusinessException("Kargonun durumu siz bu ekrandayken değişmiş. Sayfayı yenileyip tekrar deneyin.");

        // 4) Durum makinesi: sadece dağıtımdaki kargo teslim edilir (isSameCity bu geçişi etkilemez)
        if (!CargoStateMachine.CanTransition(cargo.Status, CargoStatus.Delivered, isSameCity: false))
            throw new BusinessException($"'{StatusName(cargo.Status)}' durumundaki kargo teslim edilemez.");

        // 5) Konum: kargoyu dağıtıma çıkaran (şu an bulunduğu) şube
        RequireBranch(actor.BranchId, cargo.CurrentBranchId, "Bu kargo sizin şubenizden dağıtımda değil.");

        // 6) Geçerli kod var mı, kilitli mi? (Kilitliyken doğru kod bile kabul edilmez: yoksa kilit anlamsız olurdu.)
        if (cargo.DeliveryCodeHash is null)
            throw new BusinessException("Bu kargo için geçerli bir teslim kodu yok. \"Yeni kod gönder\" ile alıcıya yeni kod gönderin.");
        if (DeliveryCode.IsLocked(cargo.DeliveryCodeFailedAttempts))
            throw new BusinessException($"Teslim kodu {DeliveryCode.MaxFailedAttempts} kez yanlış girildiği için kilitlendi. Alıcıya yeni kod gönderin.");

        // 7) DOĞRULAMA (HMAC + sabit süreli karşılaştırma)
        if (!_deliveryCodeHasher.Verify(dto.DeliveryCode, cargo.DeliveryCodeHash))
            await RejectDeliveryCodeAsync(cargo);   // sayacı DB'ye yazar ve BusinessException fırlatır

        // 8) TESLİM: Delivery kaydı + durum + konum + kod imhası + hareket + audit → TEK SaveChanges
        var fromStatus = cargo.Status;
        var fromBranchId = cargo.CurrentBranchId;

        await _deliveryRepository.AddAsync(new Delivery
        {
            CargoId = cargo.Id,
            DeliveredDate = Now(),
            ReceivedByName = dto.ReceivedByName,
            ReceiverRelation = dto.ReceiverRelation,
            Note = dto.Note,
            EmployeeId = actor.EmployeeId
        });

        cargo.Status = CargoStatus.Delivered;
        cargo.CurrentBranchId = null;            // kargo artık alıcıda, hiçbir şubede değil
        cargo.CurrentTransferCenterId = null;
        cargo.DeliveryCodeHash = null;           // TEK KULLANIMLIK: kullanılan kod hemen geçersiz
        cargo.DeliveryCodeFailedAttempts = 0;

        // Hareket açıklamasında teslim alanın ADI YOK: hareketler herkese açık takipte de görünecek (Faz 11).
        // Ad, yakınlık ve not sadece Delivery tablosunda.
        await _movementRepository.AddAsync(new CargoMovement
        {
            CargoId = cargo.Id,
            FromStatus = fromStatus,
            ToStatus = CargoStatus.Delivered,
            MovementDate = Now(),
            BranchId = fromBranchId,
            EmployeeId = actor.EmployeeId,
            Description = "Kargo alıcıya teslim edildi (teslim kodu doğrulandı)."
        });

        await _auditLog.AddAsync(AuditActionType.StatusChange, nameof(Cargo), cargo.Id,
            oldValues: new { Status = fromStatus, CurrentBranchId = fromBranchId },
            newValues: new { cargo.Status, cargo.CurrentBranchId },
            description: $"Durum: {StatusName(fromStatus)} → {StatusName(CargoStatus.Delivered)} (teslim kodu doğrulandı)");

        await SaveOrConcurrencyErrorAsync();
    }

    // YANLIŞ KOD: sayaç artar ve DB'ye YAZILIR, sonra hata fırlatılır.
    // Dikkat: "hata var, hiçbir şey kaydetme" refleksi burada YANLIŞ olurdu. Sayaç kaydedilmezse
    // her deneme "ilk deneme" sayılır, 5 hak sınırı sessizce delinir (sessiz felaket).
    private async Task RejectDeliveryCodeAsync(Cargo cargo)
    {
        var before = cargo.DeliveryCodeFailedAttempts;
        cargo.DeliveryCodeFailedAttempts++;
        var locked = DeliveryCode.IsLocked(cargo.DeliveryCodeFailedAttempts);

        // Güvenlik olayı → audit. Girilen kod YAZILMAZ (yanlış kod bile doğruya yakın olabilir).
        await _auditLog.AddAsync(AuditActionType.Update, nameof(Cargo), cargo.Id,
            oldValues: new { DeliveryCodeFailedAttempts = before },
            newValues: new { cargo.DeliveryCodeFailedAttempts },
            description: locked
                ? "Teslim kodu yanlış girildi; kod kilitlendi."
                : $"Teslim kodu yanlış girildi ({cargo.DeliveryCodeFailedAttempts}/{DeliveryCode.MaxFailedAttempts}).");

        // Aynı anda gelen başka bir deneme sayacı değiştirdiyse token yakalar → bu deneme de reddedilir.
        await SaveOrConcurrencyErrorAsync();

        throw new BusinessException(locked
            ? $"Teslim kodu hatalı. {DeliveryCode.MaxFailedAttempts} hatalı deneme yapıldığı için kod kilitlendi; alıcıya yeni kod gönderin."
            : $"Teslim kodu hatalı. Kalan deneme hakkı: {DeliveryCode.RemainingAttempts(cargo.DeliveryCodeFailedAttempts)}.");
    }

    // YENİ KOD GÖNDER: kod kilitlendiğinde, SMS ulaşmadığında ya da kargo kod sisteminden önce dağıtıma çıktığında.
    // Yeni kod eskisini geçersiz kılar ve sayacı sıfırlar; her yenileme audit'e yazılır (kötüye kullanım izlenebilir).
    // Yeni kodla kaba kuvvet yine anlamsız: her turda yeni rastgele kod + 5 hak, ve alıcı her seferinde SMS alır.
    public async Task ResendDeliveryCodeAsync(int cargoId, CargoStatus expectedStatus)
    {
        if (_currentUser.IsInRole(RoleNames.Admin))
            throw new BusinessException("Teslim kodunu sadece şube personeli yenileyebilir.");
        var actor = await GetActingEmployeeAsync();

        var cargo = await ScopedCargos(actor.BranchId, asNoTracking: false)
                        .FirstOrDefaultAsync(c => c.Id == cargoId)
                    ?? throw new NotFoundException("Kargo bulunamadı.");

        if (cargo.Status != expectedStatus)
            throw new BusinessException("Kargonun durumu siz bu ekrandayken değişmiş. Sayfayı yenileyip tekrar deneyin.");
        if (cargo.Status != CargoStatus.OutForDelivery)
            throw new BusinessException("Yeni teslim kodu sadece dağıtımdaki kargo için gönderilebilir.");
        RequireBranch(actor.BranchId, cargo.CurrentBranchId, "Bu kargo sizin şubenizden dağıtımda değil.");

        var before = cargo.DeliveryCodeFailedAttempts;
        var issued = await IssueDeliveryCodeAsync(cargo);

        await _auditLog.AddAsync(AuditActionType.Update, nameof(Cargo), cargo.Id,
            oldValues: new { DeliveryCodeFailedAttempts = before },
            newValues: new { cargo.DeliveryCodeFailedAttempts },
            description: "Teslim kodu yenilendi, alıcıya yeni SMS gönderildi.");

        await SaveOrConcurrencyErrorAsync();
        await SendDeliveryCodeSmsAsync(cargo, issued);   // kayıttan SONRA (bkz. ChangeStatusAsync 11)
    }

    // ================= FAZ 10: BAŞARISIZ TESLİM DENEMESİ =================

    // "TESLİM EDİLEMEDİ"NİN TEK KAPISI. DeliveryFailed durumuna başka yoldan gidilemez (ChangeStatusAsync özel kapıyı reddeder).
    // Neden ayrı kapı? Genel hareket formunda açıklama isteğe bağlı: "Teslim edilemedi" nedensiz girilebilirdi.
    // Nedeni olmayan başarısız deneme bir BEYANDIR ("gittim, yoktu"); neden + kayıt + personel → izlenebilir olay.
    // Sıra Deliver ile aynı kalıp: ucuz kontroller → kim → kargo (şube filtreli) → eski ekran → durum → konum → YAZ.
    // Dönüş: true = bu deneme iadeyi başlattı (ekran mesajı için).
    public async Task<bool> ReportDeliveryFailureAsync(CargoDeliveryFailDto dto)
    {
        dto.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
        await _deliveryFailValidator.ValidateOrThrowAsync(dto);
        var reason = dto.Reason!.Value;   // validator NotNull garanti etti

        // 1) KİM? Sahadaki şube personeli (DeliveryException.EmployeeId zorunlu; Admin'in personel kaydı yok).
        if (_currentUser.IsInRole(RoleNames.Admin))
            throw new BusinessException("Teslim edilemedi bildirimini sadece şube personeli girebilir.");
        var actor = await GetActingEmployeeAsync();

        // 2) Kargo TAKİPLİ + şube filtreli (başka şubenin kargosu → 404)
        var cargo = await ScopedCargos(actor.BranchId, asNoTracking: false)
                        .FirstOrDefaultAsync(c => c.Id == dto.CargoId)
                    ?? throw new NotFoundException("Kargo bulunamadı.");

        // 3) Eski ekran
        if (cargo.Status != dto.ExpectedStatus)
            throw new BusinessException("Kargonun durumu siz bu ekrandayken değişmiş. Sayfayı yenileyip tekrar deneyin.");

        // 4) Durum makinesi: sadece dağıtımdaki kargo "teslim edilemedi" olur
        if (!CargoStateMachine.CanTransition(cargo.Status, CargoStatus.DeliveryFailed, isSameCity: false))
            throw new BusinessException($"'{StatusName(cargo.Status)}' durumundaki kargo için teslim edilemedi bildirimi yapılamaz.");

        // 5) Konum: kargoyu dağıtıma çıkaran (şu an bulunduğu) şube
        RequireBranch(actor.BranchId, cargo.CurrentBranchId, "Bu kargo sizin şubenizden dağıtımda değil.");

        // 6) Bu kaçıncı deneme? AYRI SAYAÇ KOLONU YOK: deneme sayısı = DeliveryException satır sayısı (tek doğru kaynak).
        //    Paralel iki bildirim: ikisi de "1. deneme" sayabilir ama Status concurrency token'ı ikincisini reddeder
        //    (ikisi de OutForDelivery okudu, ilki DeliveryFailed yazdı → ikincinin UPDATE'i 0 satır).
        var attemptNumber = await _deliveryExceptionRepository.GetQueryable()
                                .CountAsync(x => x.CargoId == cargo.Id) + 1;

        var now = Now();
        var fromStatus = cargo.Status;
        var reasonName = ReasonName(reason);

        // 7) Olay kaydı: neden, serbest açıklama, zaman, personel. Serbest açıklama SADECE burada
        //    (kurye "komşuya bırakılamadı, Ahmet Bey'in kızı..." yazabilir → hareket/audit'e girmez).
        await _deliveryExceptionRepository.AddAsync(new DeliveryException
        {
            CargoId = cargo.Id,
            Reason = reason,
            Description = dto.Description,
            AttemptDate = now,
            EmployeeId = actor.EmployeeId
        });

        // 8) Durum değişir, KONUM DEĞİŞMEZ: kargo kuryeyle şubeye geri döner (CurrentBranchId aynı şube).
        //    KOD İMHASI: kapıda kullanılmayan kod artık geçersiz. Kargo şube rafındayken geçerli bir kod ortada
        //    dolaşmasın; yeniden dağıtımda zaten YENİ kod üretilir (ChangeStatusAsync 7b).
        cargo.Status = CargoStatus.DeliveryFailed;
        cargo.DeliveryCodeHash = null;
        cargo.DeliveryCodeFailedAttempts = 0;

        // 9) Hareket: neden adı var (herkese açık takipte "Alıcı adreste yok" görünmesi sorun değil),
        //    serbest açıklama YOK (kişisel veri içerebilir; hareketler Faz 11'de herkese açık).
        await _movementRepository.AddAsync(new CargoMovement
        {
            CargoId = cargo.Id,
            FromStatus = fromStatus,
            ToStatus = CargoStatus.DeliveryFailed,
            MovementDate = now,
            BranchId = cargo.CurrentBranchId,
            EmployeeId = actor.EmployeeId,
            Description = $"Teslim edilemedi: {reasonName} ({attemptNumber}. deneme)."
        });

        // 10) Audit: durum + deneme numarası + neden. Serbest açıklama yok (veri minimizasyonu).
        await _auditLog.AddAsync(AuditActionType.StatusChange, nameof(Cargo), cargo.Id,
            oldValues: new { Status = fromStatus },
            newValues: new { cargo.Status, Reason = reason, AttemptNumber = attemptNumber },
            description: $"Durum: {StatusName(fromStatus)} → {StatusName(CargoStatus.DeliveryFailed)} " +
                         $"({reasonName}, deneme {attemptNumber}/{DeliveryAttempts.MaxFailedAttempts})");

        // 11) FAZ 10.2 — OTOMATİK İADE (Cihan'ın kararı): sınıra ulaşan deneme AYNI işlemde iadeyi başlatır.
        //     Neden otomatik? Case: "deneme sayısı sonunda iade akışı BAŞLATILIR". Şube onayına bıraksaydık
        //     kural birinin hatırlamasına bağlı olurdu; unutulan kargo rafta "Teslim edilemedi"de haftalarca beklerdi.
        //     İki hareket yazılır (DeliveryFailed, sonra ReturnInProcess): geçmiş "ne oldu, sonra ne oldu" diye okunur.
        string? senderPhone = null;
        var startsReturn = DeliveryAttempts.IsExhausted(attemptNumber);
        if (startsReturn)
        {
            // Tablo bu geçişe izin vermiyorsa (biri tabloyu değiştirdi) sessizce geçme, patla.
            if (!CargoStateMachine.CanTransition(CargoStatus.DeliveryFailed, CargoStatus.ReturnInProcess, isSameCity: false))
                throw new InvalidOperationException("Durum makinesi DeliveryFailed → ReturnInProcess geçişine izin vermiyor.");

            cargo.Status = CargoStatus.ReturnInProcess;   // konum aynı: kargo hâlâ bu şubede, çıkış şubesine gönderilecek

            await _movementRepository.AddAsync(new CargoMovement
            {
                CargoId = cargo.Id,
                FromStatus = CargoStatus.DeliveryFailed,
                ToStatus = CargoStatus.ReturnInProcess,
                MovementDate = now,                       // aynı an; sıra Id ile korunur (ThenBy(m => m.Id))
                BranchId = cargo.CurrentBranchId,
                EmployeeId = actor.EmployeeId,            // işlemi tetikleyen personel
                Description = $"{DeliveryAttempts.MaxFailedAttempts} başarısız teslim denemesi: iade süreci otomatik başladı."
            });

            await _auditLog.AddAsync(AuditActionType.StatusChange, nameof(Cargo), cargo.Id,
                oldValues: new { Status = CargoStatus.DeliveryFailed },
                newValues: new { cargo.Status },
                description: $"Durum: {StatusName(CargoStatus.DeliveryFailed)} → {StatusName(CargoStatus.ReturnInProcess)} " +
                             $"(otomatik, {attemptNumber}/{DeliveryAttempts.MaxFailedAttempts} deneme)");

            // Göndericiye bilgi SMS'i: telefon kayıttan ÖNCE okunur, SMS kayıttan SONRA gider (Faz 9 kalıbı).
            senderPhone = await _customerRepository.GetQueryable()
                .Where(c => c.Id == cargo.SenderCustomerId)
                .Select(c => c.Phone)
                .FirstOrDefaultAsync();
        }

        // 12) TEK SaveChanges: olay + durum + kod imhası + hareket(ler) + audit(ler) ya hep ya hiç.
        await SaveOrConcurrencyErrorAsync();

        if (startsReturn)
            await SendSmsSafelyAsync(cargo, senderPhone,
                $"CargoTrack: {cargo.TrackingNumber} numaralı kargonuz {DeliveryAttempts.MaxFailedAttempts} denemede alıcıya " +
                "teslim edilemediği için size iade ediliyor. Kargo çıkış şubesine ulaştığında teslim alabilirsiniz.");

        return startsReturn;
    }

    // ================= FAZ 10.2: İADENİN TESLİMİ =================

    // "GÖNDERİCİYE İADE EDİLDİ"NİN TEK KAPISI. Kargo çıkış şubesine döndü, gönderici gelip teslim aldı.
    // Kim? Sadece çıkış şubesinin personeli (göndericiyle yüz yüze olan şube). Admin değil: kayıtta personel olmalı.
    // Basitleştirme (bilinen sınır): iade yolculuğu (varış şubesi → TM → çıkış şubesi) ara hareketlerle izlenmiyor.
    public async Task CompleteReturnAsync(int cargoId, CargoStatus expectedStatus)
    {
        if (_currentUser.IsInRole(RoleNames.Admin))
            throw new BusinessException("İade teslimini sadece şube personeli girebilir.");
        var actor = await GetActingEmployeeAsync();

        var cargo = await ScopedCargos(actor.BranchId, asNoTracking: false)
                        .FirstOrDefaultAsync(c => c.Id == cargoId)
                    ?? throw new NotFoundException("Kargo bulunamadı.");

        if (cargo.Status != expectedStatus)
            throw new BusinessException("Kargonun durumu siz bu ekrandayken değişmiş. Sayfayı yenileyip tekrar deneyin.");

        if (!CargoStateMachine.CanTransition(cargo.Status, CargoStatus.ReturnedToSender, isSameCity: false))
            throw new BusinessException($"'{StatusName(cargo.Status)}' durumundaki kargo göndericiye iade edilemez.");

        if (!CanCompleteReturn(cargo.Status, actor.BranchId, cargo.OriginBranchId))
            throw new BusinessException("İadeyi sadece kargonun çıkış şubesi göndericiye teslim edebilir.");

        var fromStatus = cargo.Status;
        var fromBranchId = cargo.CurrentBranchId;

        cargo.Status = CargoStatus.ReturnedToSender;   // son durum
        cargo.CurrentBranchId = null;                  // kargo artık göndericide
        cargo.CurrentTransferCenterId = null;

        await _movementRepository.AddAsync(new CargoMovement
        {
            CargoId = cargo.Id,
            FromStatus = fromStatus,
            ToStatus = CargoStatus.ReturnedToSender,
            MovementDate = Now(),
            BranchId = cargo.OriginBranchId,
            EmployeeId = actor.EmployeeId,
            Description = "Kargo göndericiye iade edildi."
        });

        await _auditLog.AddAsync(AuditActionType.StatusChange, nameof(Cargo), cargo.Id,
            oldValues: new { Status = fromStatus, CurrentBranchId = fromBranchId },
            newValues: new { cargo.Status, cargo.CurrentBranchId },
            description: $"Durum: {StatusName(fromStatus)} → {StatusName(CargoStatus.ReturnedToSender)}");

        await SaveOrConcurrencyErrorAsync();
    }

    // ================= FAZ 10.3: SORUNLU KARGOLAR =================

    // Teslim edilemedi + iade sürecindeki kargolar. Şube filtresi her zamanki tek yardımcıdan (ScopedCargos):
    // varış şubesi yeniden dağıtacağı kargoları, çıkış şubesi kendisine dönecek iadeleri görür.
    // Sayfalama yok: sorunlu kargo sayısı küçük ve bu liste "bugün ne yapmalıyım" listesidir.
    public async Task<IReadOnlyList<ProblemCargoListItemDto>> GetProblemCargosAsync()
    {
        var branchId = GetBranchScope();

        return await ScopedCargos(branchId)
            .Where(c => c.Status == CargoStatus.DeliveryFailed || c.Status == CargoStatus.ReturnInProcess)
            .OrderBy(c => c.Status)   // önce teslim edilemedi (hâlâ kurtarılabilir), sonra iade
            .ThenByDescending(c => c.DeliveryExceptions.Max(x => (DateTime?)x.AttemptDate))
            .Select(c => new ProblemCargoListItemDto
            {
                Id = c.Id,
                TrackingNumber = c.TrackingNumber,
                Status = c.Status,
                OriginBranchCode = c.OriginBranch.Code,
                DestinationBranchCode = c.DestinationBranch.Code,
                CurrentLocation = c.CurrentBranch != null ? c.CurrentBranch.Code
                                : c.CurrentTransferCenter != null ? c.CurrentTransferCenter.Code
                                : null,
                FailedAttempts = c.DeliveryExceptions.Count(),
                LastFailureReason = c.DeliveryExceptions
                    .OrderByDescending(x => x.AttemptDate).ThenByDescending(x => x.Id)
                    .Select(x => (DeliveryFailureReason?)x.Reason)
                    .FirstOrDefault(),
                LastFailureDate = c.DeliveryExceptions.Max(x => (DateTime?)x.AttemptDate),
                CanRedispatch = branchId != null && c.Status == CargoStatus.DeliveryFailed && c.CurrentBranchId == branchId,
                CanCompleteReturn = branchId != null && c.Status == CargoStatus.ReturnInProcess && c.OriginBranchId == branchId
            })
            .ToListAsync();
    }

    // İadeyi kim tamamlayabilir? SAF → birim testli. actorBranchId null = Admin → hayır.
    public static bool CanCompleteReturn(CargoStatus status, int? actorBranchId, int originBranchId)
        => status == CargoStatus.ReturnInProcess && actorBranchId.HasValue && actorBranchId == originBranchId;

    // Bilgilendirme SMS'i: gitmezse işlem geri alınmaz (kayıt doğru), hata log'lanır.
    private async Task SendSmsSafelyAsync(Cargo cargo, string? phone, string message)
    {
        if (string.IsNullOrWhiteSpace(phone))
        {
            _logger.LogError("Bilgi SMS'i gönderilemedi: telefon yok. Kargo {CargoId}", cargo.Id);
            return;
        }

        try
        {
            await _smsSender.SendAsync(phone, message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Bilgi SMS'i gönderilemedi. Kargo {CargoId}", cargo.Id);
        }
    }

    private static string ReasonName(DeliveryFailureReason reason)
        => typeof(DeliveryFailureReason).GetField(reason.ToString())?.GetCustomAttribute<DisplayAttribute>()?.Name
           ?? reason.ToString();

    private async Task SaveOrConcurrencyErrorAsync()
    {
        try
        {
            await _unitOfWork.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new BusinessException("Kargo bu sırada başka bir kullanıcı tarafından güncellendi. Sayfayı yenileyip tekrar deneyin.");
        }
    }

    // Geçiş başına: kim yapabilir + kargonun yeni yeri + varsayılan hareket açıklaması.
    // Admin (actorBranchId = null) şube kontrolünden muaf, ama KONUM kurallarından muaf DEĞİL.
    private async Task<TransitionTarget> ResolveTransitionAsync(Cargo cargo, CargoStatusChangeDto dto, int? actorBranchId)
    {
        var isTransferBetweenCenters = cargo.Status == CargoStatus.AtTransferCenter && dto.NewStatus == CargoStatus.AtTransferCenter;

        // Hedef TM sadece TM → TM aktarmada formdan gelir; diğer geçişlerde sunucu bulur.
        if (dto.TransferCenterId.HasValue && !isTransferBetweenCenters)
            throw new BusinessException("Transfer merkezi sadece transfer merkezleri arası aktarmada seçilir.");

        switch (dto.NewStatus)
        {
            case CargoStatus.AtOriginBranch:
                RequireBranch(actorBranchId, cargo.CurrentBranchId, "Kargo şu an sizin şubenizde değil.");
                return new(cargo.OriginBranchId, null, "Kargo çıkış şubesinde sevke hazırlandı.");

            case CargoStatus.AtTransferCenter when !isTransferBetweenCenters:
                // Şubeden çıkış: kargo şubenin bağlı olduğu TM'ye gider (formdan TM seçilmez)
                RequireBranch(actorBranchId, cargo.CurrentBranchId, "Kargo şu an sizin şubenizde değil.");
                return new(null, cargo.OriginBranch.TransferCenterId, "Kargo transfer merkezine sevk edildi.");

            case CargoStatus.AtTransferCenter:
                // TM → TM: sistemde TM personeli yok, aktarmayı merkez operasyon (Admin) girer
                if (actorBranchId.HasValue)
                    throw new BusinessException("Transfer merkezleri arası aktarmayı sadece merkez operasyon (Admin) yapabilir.");

                var targetCenterId = dto.TransferCenterId
                    ?? throw new BusinessException("Hedef transfer merkezini seçiniz.");
                if (targetCenterId == cargo.CurrentTransferCenterId)
                    throw new BusinessException("Kargo zaten bu transfer merkezinde.");
                if (!await _transferCenterRepository.AnyAsync(t => t.Id == targetCenterId && t.IsActive))
                    throw new BusinessException("Hedef transfer merkezi bulunamadı veya pasif.");

                return new(null, targetCenterId, "Kargo başka bir transfer merkezine aktarıldı.");

            case CargoStatus.AtDestinationBranch:
                // Kargoyu TESLİM ALAN varış şubesidir (TM'den ya da aynı ildeki çıkış şubesinden)
                RequireBranch(actorBranchId, cargo.DestinationBranchId, "Kargoyu sadece varış şubesi teslim alabilir.");
                if (cargo.Status == CargoStatus.AtTransferCenter
                    && cargo.CurrentTransferCenterId != cargo.DestinationBranch.TransferCenterId)
                    throw new BusinessException("Kargo henüz varış şubesinin bağlı olduğu transfer merkezinde değil. Önce transfer merkezleri arası aktarma yapılmalı.");

                return new(cargo.DestinationBranchId, null, "Kargo varış şubesine ulaştı.");

            case CargoStatus.OutForDelivery:
                // Teslim kodu ChangeStatusAsync 7b'de üretilir (konum kuralı ile kod üretimi ayrı sorumluluk).
                RequireBranch(actorBranchId, cargo.CurrentBranchId, "Kargo şu an sizin şubenizde değil.");
                return new(cargo.CurrentBranchId, null,
                    cargo.Status == CargoStatus.DeliveryFailed ? "Kargo yeniden dağıtıma çıktı." : "Kargo dağıtıma çıktı.");

            default:
                // Tablo izin verdi ama konum kuralı yazılmamış: sessizce yanlış konum yazmak yerine patla (500).
                throw new InvalidOperationException($"Konum kuralı tanımsız geçiş: {cargo.Status} → {dto.NewStatus}");
        }
    }

    private static void RequireBranch(int? actorBranchId, int? requiredBranchId, string message)
    {
        if (actorBranchId.HasValue && actorBranchId != requiredBranchId)
            throw new BusinessException(message);
    }

    private sealed record TransitionTarget(int? BranchId, int? TransferCenterId, string DefaultDescription);

    // Hata mesajında Türkçe ad: [Display(Name = "...")] (yoksa enum adı)
    private static string StatusName(CargoStatus status)
        => typeof(CargoStatus).GetField(status.ToString())?.GetCustomAttribute<DisplayAttribute>()?.Name
           ?? status.ToString();

    // ---------------- yardımcılar ----------------

    private DateTime Now() => _timeProvider.GetLocalNow().DateTime;

    // Okuma ekranlarının kapsamı. null = filtresiz (Admin = merkez operasyon, tüm kargolar).
    // Admin değilse şube ŞART: claim yoksa "her şeyi göster" değil hata (fail closed).
    private int? GetBranchScope()
        => _currentUser.IsInRole(RoleNames.Admin) ? null : RequireBranchId();

    // Şube filtresinin TEK tanımı: kargo bu şubeden çıktı, bu şubeye gidiyor ya da şu an bu şubede.
    // Filtre SORGUDA (WHERE): başka şubenin kargosu "yok" görünür → 404 (IDOR), varlığı da sızmaz.
    private IQueryable<Cargo> ScopedCargos(int? branchId, bool asNoTracking = true)
    {
        var query = _cargoRepository.GetQueryable(asNoTracking);
        return branchId is int id
            ? query.Where(c => c.OriginBranchId == id || c.DestinationBranchId == id || c.CurrentBranchId == id)
            : query;
    }

    private int RequireBranchId()
        => _currentUser.BranchId
           ?? throw new BusinessException("Hesabınız bir şubeye bağlı değil. Lütfen yöneticinizle iletişime geçin.");

    // Okuma ekranlarında claim yeter. YAZMA işleminde (kargo kabul) DB'deki gerçeğe de bakılır:
    // şubesi az önce değişmiş personelin cookie'si en fazla 1 dk eski kalabilir (security stamp aralığı).
    private async Task<(int EmployeeId, int BranchId)> GetActingEmployeeAsync()
    {
        var claimBranchId = RequireBranchId();
        var userId = _currentUser.UserId
            ?? throw new BusinessException("Oturum bilgisi bulunamadı. Lütfen yeniden giriş yapın.");

        var employee = await _employeeRepository.GetQueryable()
            .Where(e => e.AppUserId == userId)
            .Select(e => new { e.Id, e.BranchId })
            .FirstOrDefaultAsync()
            ?? throw new BusinessException("Hesabınız bir personel kaydına bağlı değil.");

        if (employee.BranchId != claimBranchId)
            throw new BusinessException("Şube bilginiz değişmiş. Lütfen çıkış yapıp yeniden giriş yapın.");

        return (employee.Id, employee.BranchId);
    }

    private async Task<CargoQuoteResultDto> CalculateQuoteAsync(int originBranchId, CargoCreateDto dto, DateTime now)
    {
        var price = await _pricingService.CalculateAsync(new PriceQuoteRequestDto
        {
            OriginBranchId = originBranchId,
            DestinationBranchId = dto.DestinationBranchId,
            Weight = dto.Weight,
            Width = dto.Width,
            Length = dto.Length,
            Height = dto.Height,
            DeliveryType = dto.DeliveryType,
            ExtraServices = CombineExtraServices(dto.ExtraServices)
        });

        return new CargoQuoteResultDto
        {
            Price = price,
            EstimatedDeliveryDate = DeliverySlaCalculator.CalculateEstimatedDeliveryDate(now, price.Zone, dto.DeliveryType)
        };
    }

    private async Task<Customer> ResolveCustomerAsync(int customerId, string? firstName, string? lastName, string? phone, string role)
    {
        if (customerId > 0)
            // Formdan gelen Id'ye güvenme: gerçekten var mı?
            return await _customerRepository.GetByIdAsync(customerId)
                   ?? throw new BusinessException($"{role} müşteri bulunamadı.");

        // Yeni müşteri: sadece sepete ekleniyor, Id'yi SaveChanges verecek
        var customer = new Customer { FirstName = firstName!, LastName = lastName!, Phone = phone! };
        await _customerRepository.AddAsync(customer);
        return customer;
    }

    private async Task<Address> ResolveAddressAsync(CargoCreateDto dto, Customer receiver)
    {
        if (dto.ReceiverAddressId > 0)
        {
            // SAHİPLİK: adres bu alıcıya mı ait? Değilse başka müşterinin adresine kargo yazılabilirdi (IDOR).
            return await _addressRepository.GetQueryable(asNoTracking: false)
                       .FirstOrDefaultAsync(a => a.Id == dto.ReceiverAddressId && a.CustomerId == receiver.Id)
                   ?? throw new BusinessException("Seçilen adres bu alıcıya ait değil.");
        }

        if (!await _cityRepository.AnyAsync(c => c.Id == dto.AddressCityId))
            throw new BusinessException("Seçilen il bulunamadı.");

        // Customer = receiver (Id değil nesne): alıcı da yeniyse henüz Id'si yok, EF bağlantıyı kendisi kurar
        var address = new Address
        {
            Customer = receiver,
            Title = string.IsNullOrWhiteSpace(dto.AddressTitle) ? "Teslimat" : dto.AddressTitle,
            CityId = dto.AddressCityId!.Value,
            District = dto.AddressDistrict!,
            AddressLine = dto.AddressLine!
        };
        await _addressRepository.AddAsync(address);
        return address;
    }

    // Takip no üretilirken DB'de yoktu; ama aynı anda başka bir istek aynı numarayı kaydetmiş olabilir (race).
    // Son hat unique index → patlarsa yeni numarayla tekrar dene. Başka bir hata ise yutma, fırlat.
    private async Task SaveWithTrackingNumberRetryAsync(Cargo cargo)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await _unitOfWork.SaveChangesAsync();
                return;
            }
            catch (DbUpdateException ex) when (attempt < MaxSaveAttempts && ex.IsUniqueViolation(TrackingNumberIndex))
            {
                // Başarısız SaveChanges hiçbir şey yazmaz, nesneler hâlâ "Added" durumunda → sadece numarayı değiştir
                cargo.TrackingNumber = await _trackingNumberGenerator.GenerateAsync();
            }
        }
    }

    private static ExtraService CombineExtraServices(IEnumerable<ExtraService> services)
        => services.Aggregate(ExtraService.None, (all, s) => all | s);

    private static void Normalize(CargoCreateDto dto)
    {
        dto.SenderFirstName = dto.SenderFirstName?.Trim();
        dto.SenderLastName = dto.SenderLastName?.Trim();
        dto.SenderPhone = dto.SenderPhone?.Replace(" ", "");
        dto.ReceiverFirstName = dto.ReceiverFirstName?.Trim();
        dto.ReceiverLastName = dto.ReceiverLastName?.Trim();
        dto.ReceiverPhone = dto.ReceiverPhone?.Replace(" ", "");
        dto.AddressTitle = dto.AddressTitle?.Trim();
        dto.AddressDistrict = dto.AddressDistrict?.Trim();
        dto.AddressLine = dto.AddressLine?.Trim();
        dto.Content = string.IsNullOrWhiteSpace(dto.Content) ? null : dto.Content.Trim();
    }
}
