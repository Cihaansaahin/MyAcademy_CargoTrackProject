using CargoTrack.Business.Exceptions;
using CargoTrack.Business.Extensions;
using CargoTrack.Business.Services.Abstract;
using CargoTrack.Business.Sla;
using CargoTrack.DataAccess.Extensions;
using CargoTrack.DataAccess.Repositories.Abstract;
using CargoTrack.DTO.Cargos;
using CargoTrack.DTO.Pricing;
using CargoTrack.Entity.Entities;
using CargoTrack.Entity.Enums;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CargoTrack.Business.Services.Concrete;

public class CargoService : ICargoService
{
    private const string TrackingNumberIndex = "IX_Cargos_TrackingNumber";
    private const int MaxSaveAttempts = 3;

    private readonly IRepository<Cargo> _cargoRepository;
    private readonly IRepository<CargoMovement> _movementRepository;
    private readonly IRepository<Customer> _customerRepository;
    private readonly IRepository<Address> _addressRepository;
    private readonly IRepository<Branch> _branchRepository;
    private readonly IRepository<City> _cityRepository;
    private readonly IRepository<Employee> _employeeRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICargoPricingService _pricingService;
    private readonly ITrackingNumberGenerator _trackingNumberGenerator;
    private readonly ICurrentUserService _currentUser;
    private readonly TimeProvider _timeProvider;
    private readonly IValidator<CargoCreateDto> _validator;

    public CargoService(
        IRepository<Cargo> cargoRepository,
        IRepository<CargoMovement> movementRepository,
        IRepository<Customer> customerRepository,
        IRepository<Address> addressRepository,
        IRepository<Branch> branchRepository,
        IRepository<City> cityRepository,
        IRepository<Employee> employeeRepository,
        IUnitOfWork unitOfWork,
        ICargoPricingService pricingService,
        ITrackingNumberGenerator trackingNumberGenerator,
        ICurrentUserService currentUser,
        TimeProvider timeProvider,
        IValidator<CargoCreateDto> validator)
    {
        _cargoRepository = cargoRepository;
        _movementRepository = movementRepository;
        _customerRepository = customerRepository;
        _addressRepository = addressRepository;
        _branchRepository = branchRepository;
        _cityRepository = cityRepository;
        _employeeRepository = employeeRepository;
        _unitOfWork = unitOfWork;
        _pricingService = pricingService;
        _trackingNumberGenerator = trackingNumberGenerator;
        _currentUser = currentUser;
        _timeProvider = timeProvider;
        _validator = validator;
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

        // 7) TEK SaveChanges: yeni müşteriler + adres + kargo + hareket ya hep birlikte yazılır ya hiç.
        // EF ekleme sırasını ilişkilerden kendisi çıkarır (önce müşteri, sonra adres, kargo, hareket).
        await SaveWithTrackingNumberRetryAsync(cargo);
        return cargo.Id;
    }

    public async Task<CargoSummaryDto> GetSummaryAsync(int id)
    {
        var branchId = RequireBranchId();

        // Filtre SORGUDA: başka şubenin kargo Id'si elle yazılırsa "bulunamadı" (varlığı da sızmaz)
        return await _cargoRepository.GetQueryable()
            .Where(c => c.Id == id
                     && (c.OriginBranchId == branchId || c.DestinationBranchId == branchId || c.CurrentBranchId == branchId))
            .Select(c => new CargoSummaryDto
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
            })
            .FirstOrDefaultAsync()
            ?? throw new NotFoundException("Kargo bulunamadı.");
    }

    // ---------------- yardımcılar ----------------

    private DateTime Now() => _timeProvider.GetLocalNow().DateTime;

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
