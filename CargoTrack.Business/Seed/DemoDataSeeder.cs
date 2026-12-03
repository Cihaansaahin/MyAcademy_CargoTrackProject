using CargoTrack.Business.Deliveries;
using CargoTrack.Business.Services.Abstract;
using CargoTrack.DataAccess.Repositories.Abstract;
using CargoTrack.DTO.Pricing;
using CargoTrack.Entity.Common;
using CargoTrack.Entity.Entities;
using CargoTrack.Entity.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace CargoTrack.Business.Seed;

// FAZ 14.1 — DEVELOPMENT DEMO VERİSİ. Sadece includeDemoData = true (Development) iken çağrılır.
//
// Neden Business'ta (DataAccess/Seed değil)? Demo kargolar GERÇEK kurallarla üretilsin:
// fiyat CargoPricingService'ten, tahmini teslim DeliverySlaCalculator'dan, takip no TrackingNumberGenerator'dan,
// her geçiş CargoStateMachine'den, iade eşiği DeliveryAttempts'ten, teslim kodu DeliveryCodeHasher'dan.
// DataAccess bu kuralları göremez (katman yönü: Business → DataAccess).
//
// Bilinçli olarak YAPILMAYANLAR:
// - AuditLog yazılmaz: seed bir kullanıcı işlemi değil; "kim yaptı" sorusunun cevabı olmayan log, log'u kirletir.
// - Mevcut veriye (test hesapları, elle girilmiş kargolar) dokunulmaz; sadece ekler.
public class DemoDataSeeder
{
    // Giriş hesaplarının ortak şifresi: koda / appsettings'e YAZILMAZ, User Secrets'tan gelir.
    public const string PasswordConfigKey = "DemoUsers:Password";

    private readonly IRepository<Branch> _branchRepository;
    private readonly IRepository<Customer> _customerRepository;
    private readonly IRepository<Address> _addressRepository;
    private readonly IRepository<Employee> _employeeRepository;
    private readonly IRepository<Cargo> _cargoRepository;
    private readonly IRepository<CargoMovement> _movementRepository;
    private readonly IRepository<Delivery> _deliveryRepository;
    private readonly IRepository<DeliveryException> _deliveryExceptionRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICargoPricingService _pricingService;
    private readonly ITrackingNumberGenerator _trackingNumberGenerator;
    private readonly DeliveryCodeHasher _deliveryCodeHasher;
    private readonly UserManager<AppUser> _userManager;
    private readonly IConfiguration _configuration;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<DemoDataSeeder> _logger;

    public DemoDataSeeder(
        IRepository<Branch> branchRepository,
        IRepository<Customer> customerRepository,
        IRepository<Address> addressRepository,
        IRepository<Employee> employeeRepository,
        IRepository<Cargo> cargoRepository,
        IRepository<CargoMovement> movementRepository,
        IRepository<Delivery> deliveryRepository,
        IRepository<DeliveryException> deliveryExceptionRepository,
        IUnitOfWork unitOfWork,
        ICargoPricingService pricingService,
        ITrackingNumberGenerator trackingNumberGenerator,
        DeliveryCodeHasher deliveryCodeHasher,
        UserManager<AppUser> userManager,
        IConfiguration configuration,
        TimeProvider timeProvider,
        ILogger<DemoDataSeeder> logger)
    {
        _branchRepository = branchRepository;
        _customerRepository = customerRepository;
        _addressRepository = addressRepository;
        _employeeRepository = employeeRepository;
        _cargoRepository = cargoRepository;
        _movementRepository = movementRepository;
        _deliveryRepository = deliveryRepository;
        _deliveryExceptionRepository = deliveryExceptionRepository;
        _unitOfWork = unitOfWork;
        _pricingService = pricingService;
        _trackingNumberGenerator = trackingNumberGenerator;
        _deliveryCodeHasher = deliveryCodeHasher;
        _userManager = userManager;
        _configuration = configuration;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task SeedAsync()
    {
        var now = _timeProvider.GetLocalNow().DateTime;

        // İDEMPOTENT: demo alan adıyla tek bir müşteri bile varsa veri kısmı hiç çalışmaz.
        // IgnoreQueryFilters: silinmiş (IsDeleted) demo müşterisi de "var" sayılır, ikinci kopya oluşmaz.
        var alreadySeeded = await _customerRepository.GetQueryable()
            .IgnoreQueryFilters()
            .AnyAsync(c => c.Email != null && c.Email.EndsWith(DemoDataCatalog.DemoEmailDomain));

        if (alreadySeeded)
            _logger.LogInformation("Demo verisi zaten var, veri seed'i atlandı.");
        else
            await SeedDataAsync(now);

        // Hesaplar ayrı adım ve her açılışta kontrol edilir: şifre sonradan User Secrets'a eklenirse
        // bir sonraki açılışta eksik hesaplar oluşur (veri seed'i tekrar çalışmadan).
        await EnsureAccountsAsync();
    }

    // ================= VERİ: müşteri, adres, personel, kargo =================

    private async Task SeedDataAsync(DateTime now)
    {
        var branches = await _branchRepository.GetQueryable()
            .Where(b => DemoDataCatalog.RequiredBranchCodes.Contains(b.Code))
            .ToDictionaryAsync(b => b.Code);

        var missing = DemoDataCatalog.RequiredBranchCodes.Where(code => !branches.ContainsKey(code)).ToList();
        if (missing.Count > 0)
        {
            _logger.LogWarning("Demo verisi oluşturulmadı: demo şubeleri eksik ({Codes}).", string.Join(", ", missing));
            return;
        }

        // Kayıtların "sistemde oluşma" tarihi: en eski demo kargodan önce
        var baseDate = now.Date.AddDays(-15).AddHours(9);

        await _unitOfWork.BeginTransactionAsync();
        try
        {
            var (customers, addresses) = await AddCustomersAsync();
            var employees = await AddEmployeesAsync(branches);
            var cargoPlans = await AddCargosAsync(now, branches, customers, addresses, employees);

            await _unitOfWork.SaveChangesAsync();

            await BackdateAsync(baseDate, customers.Values, employees.Values, cargoPlans);

            await _unitOfWork.CommitTransactionAsync();

            _logger.LogInformation(
                "Demo verisi oluşturuldu: {Customers} müşteri, {Employees} personel, {Cargos} kargo.",
                customers.Count, employees.Count, cargoPlans.Count);
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync();
            throw;   // yutma: yarım demo verisi yerine uygulama açılışta hata versin
        }
    }

    private async Task<(Dictionary<int, Customer> Customers, Dictionary<(int, int), Address> Addresses)> AddCustomersAsync()
    {
        var customers = new Dictionary<int, Customer>();
        var addresses = new Dictionary<(int CustomerKey, int Index), Address>();

        foreach (var spec in DemoDataCatalog.Customers)
        {
            var customer = new Customer
            {
                FirstName = spec.FirstName,
                LastName = spec.LastName,
                Phone = spec.Phone,
                Email = spec.Email
            };
            await _customerRepository.AddAsync(customer);
            customers[spec.Key] = customer;

            for (var i = 0; i < spec.Addresses.Length; i++)
            {
                var a = spec.Addresses[i];
                var address = new Address
                {
                    Customer = customer,
                    Title = a.Title,
                    CityId = a.CityId,
                    District = a.District,
                    AddressLine = a.AddressLine
                };
                await _addressRepository.AddAsync(address);
                addresses[(spec.Key, i)] = address;
            }
        }

        return (customers, addresses);
    }

    private async Task<Dictionary<(string BranchCode, EmployeePosition Position), Employee>> AddEmployeesAsync(
        IReadOnlyDictionary<string, Branch> branches)
    {
        var employees = new Dictionary<(string, EmployeePosition), Employee>();

        foreach (var spec in DemoDataCatalog.Employees)
        {
            var employee = new Employee
            {
                FirstName = spec.FirstName,
                LastName = spec.LastName,
                Phone = spec.Phone,
                Position = spec.Position,
                BranchId = branches[spec.BranchCode].Id
            };
            await _employeeRepository.AddAsync(employee);
            employees[(spec.BranchCode, spec.Position)] = employee;
        }

        return employees;
    }

    private async Task<List<(Cargo Cargo, DemoCargoPlan Plan)>> AddCargosAsync(
        DateTime now,
        IReadOnlyDictionary<string, Branch> branches,
        IReadOnlyDictionary<int, Customer> customers,
        IReadOnlyDictionary<(int, int), Address> addresses,
        IReadOnlyDictionary<(string, EmployeePosition), Employee> employees)
    {
        var result = new List<(Cargo, DemoCargoPlan)>();
        var usedTrackingNumbers = new HashSet<string>();

        foreach (var spec in DemoDataCatalog.Cargos)
        {
            var sender = DemoDataCatalog.Customer(spec.SenderKey);
            var receiver = DemoDataCatalog.Customer(spec.ReceiverKey);
            var addressSpec = receiver.Addresses[spec.ReceiverAddressIndex];

            var origin = branches[sender.HomeBranchCode];
            var destination = branches[addressSpec.BranchCode];   // varış şubesi = alıcı adresinin ilçesindeki şube (aynı il kuralı)

            // FİYAT: kargo kabulündeki AYNI servis (bölge, bant, ek hizmet tarifesi DB'den)
            var quote = await _pricingService.CalculateAsync(new PriceQuoteRequestDto
            {
                OriginBranchId = origin.Id,
                DestinationBranchId = destination.Id,
                Weight = spec.Weight,
                Width = spec.Width,
                Length = spec.Length,
                Height = spec.Height,
                DeliveryType = spec.DeliveryType,
                ExtraServices = spec.ExtraServices
            });

            var route = origin.CityId == destination.CityId ? DemoRoute.SameCityDirect
                : origin.TransferCenterId == destination.TransferCenterId ? DemoRoute.ViaOneTransferCenter
                : DemoRoute.ViaTwoTransferCenters;

            var acceptedAt = DemoCargoTimeline.ResolveAcceptedAt(now, spec.DaysAgo, spec.Time);
            var plan = DemoCargoTimeline.Build(spec.Scenario, route, quote.Zone, spec.DeliveryType, acceptedAt, now);

            var cargo = new Cargo
            {
                TrackingNumber = await NextTrackingNumberAsync(usedTrackingNumbers),
                Status = plan.FinalStatus,
                Content = spec.Content,
                Weight = spec.Weight,
                Width = spec.Width,
                Length = spec.Length,
                Height = spec.Height,
                Desi = quote.Desi,
                ChargeableWeight = quote.ChargeableWeight,
                DeliveryType = spec.DeliveryType,
                ExtraServices = spec.ExtraServices,
                Price = quote.TotalPrice,
                EstimatedDeliveryDate = plan.EstimatedDeliveryDate,
                SenderCustomer = customers[spec.SenderKey],
                ReceiverCustomer = customers[spec.ReceiverKey],
                ReceiverAddress = addresses[(spec.ReceiverKey, spec.ReceiverAddressIndex)],
                OriginBranchId = origin.Id,
                DestinationBranchId = destination.Id
            };

            ApplyFinalLocation(cargo, plan.Steps[^1], origin, destination);

            // Dağıtımdaki kargoya GEÇERLİ bir teslim kodu (HMAC'i) yazılır; düz kod hiçbir yere kaydedilmez.
            // Demoda teslim için şube "Yeni kod gönder" der → kod LogSmsSender ile log'a düşer (Faz 9 akışı).
            if (cargo.Status == CargoStatus.OutForDelivery)
                cargo.DeliveryCodeHash = _deliveryCodeHasher.Hash(DeliveryCode.Generate());

            await _cargoRepository.AddAsync(cargo);

            Employee Staff(string branchCode, EmployeePosition position) => employees[(branchCode, position)];
            var originOfficer = Staff(sender.HomeBranchCode, EmployeePosition.Officer);
            var destinationOfficer = Staff(addressSpec.BranchCode, EmployeePosition.Officer);
            var courier = Staff(addressSpec.BranchCode, EmployeePosition.Courier);

            var dispatchCount = 0;
            CargoStatus? previous = null;
            foreach (var step in plan.Steps)
            {
                // Hareketi kim yaptı: CargoService'teki kapılarla aynı roller.
                // TM → TM aktarmasını merkez operasyon (Admin) yapar → personel yok (null).
                var employee = step switch
                {
                    { Location: DemoLocation.DestinationTransferCenter } => null,
                    { Location: DemoLocation.OriginBranch or DemoLocation.OriginTransferCenter } => originOfficer,
                    { Status: CargoStatus.AtDestinationBranch } => destinationOfficer,
                    _ => courier
                };

                if (step.Status == CargoStatus.OutForDelivery)
                    dispatchCount++;

                await _movementRepository.AddAsync(new CargoMovement
                {
                    Cargo = cargo,
                    FromStatus = previous,
                    ToStatus = step.Status,
                    MovementDate = step.At,
                    BranchId = step.Location switch
                    {
                        DemoLocation.OriginBranch => origin.Id,
                        DemoLocation.DestinationBranch => destination.Id,
                        _ => null
                    },
                    TransferCenterId = step.Location switch
                    {
                        DemoLocation.OriginTransferCenter => origin.TransferCenterId,
                        DemoLocation.DestinationTransferCenter => destination.TransferCenterId,
                        _ => null
                    },
                    Employee = employee,
                    Description = MovementDescription(step, previous, dispatchCount)
                });

                if (step.Status == CargoStatus.DeliveryFailed)
                {
                    await _deliveryExceptionRepository.AddAsync(new DeliveryException
                    {
                        Cargo = cargo,
                        Reason = step.FailureReason!.Value,
                        Description = step.FailureReason == DeliveryFailureReason.RecipientNotFound
                            ? "Zil çalındı, cevap alınamadı."
                            : null,
                        AttemptDate = step.At,
                        Employee = courier
                    });
                }

                if (step.Status == CargoStatus.Delivered)
                {
                    var receiverCustomer = customers[spec.ReceiverKey];
                    await _deliveryRepository.AddAsync(new Delivery
                    {
                        Cargo = cargo,
                        DeliveredDate = step.At,
                        ReceivedByName = spec.ReceivedByName ?? $"{receiverCustomer.FirstName} {receiverCustomer.LastName}",
                        ReceiverRelation = spec.ReceiverRelation,
                        Employee = courier
                    });
                }

                previous = step.Status;
            }

            result.Add((cargo, plan));
        }

        return result;
    }

    // Kargonun bugünkü yeri — CargoService'teki konum kurallarıyla aynı:
    // TM'de iken şube yok; teslim/iade sonrası hiçbir yerde değil; diğer durumlarda adımın şubesi.
    private static void ApplyFinalLocation(Cargo cargo, DemoStep last, Branch origin, Branch destination)
    {
        if (last.Status is CargoStatus.Delivered or CargoStatus.ReturnedToSender)
            return;   // CurrentBranchId = CurrentTransferCenterId = null

        switch (last.Location)
        {
            case DemoLocation.OriginBranch: cargo.CurrentBranchId = origin.Id; break;
            case DemoLocation.DestinationBranch: cargo.CurrentBranchId = destination.Id; break;
            case DemoLocation.OriginTransferCenter: cargo.CurrentTransferCenterId = origin.TransferCenterId; break;
            case DemoLocation.DestinationTransferCenter: cargo.CurrentTransferCenterId = destination.TransferCenterId; break;
        }
    }

    // Açıklamalar CargoService'teki varsayılan metinlerle aynı (zaman çizelgesi gerçek kargolarınkiyle aynı görünsün).
    // Teslim alanın adı burada YOK: hareketler herkese açık takipte görünür (Faz 11), ad sadece Delivery'de.
    private static string MovementDescription(DemoStep step, CargoStatus? previous, int dispatchCount) => step.Status switch
    {
        CargoStatus.Created => "Kargo şubede kabul edildi.",
        CargoStatus.AtOriginBranch => "Kargo çıkış şubesinde sevke hazırlandı.",
        CargoStatus.AtTransferCenter when previous == CargoStatus.AtTransferCenter => "Kargo başka bir transfer merkezine aktarıldı.",
        CargoStatus.AtTransferCenter => "Kargo transfer merkezine sevk edildi.",
        CargoStatus.AtDestinationBranch => "Kargo varış şubesine ulaştı.",
        CargoStatus.OutForDelivery => dispatchCount > 1 ? "Kargo yeniden dağıtıma çıktı." : "Kargo dağıtıma çıktı.",
        CargoStatus.DeliveryFailed => $"Teslim edilemedi: {ReasonName(step.FailureReason!.Value)} ({step.AttemptNumber}. deneme).",
        CargoStatus.ReturnInProcess => $"{DeliveryAttempts.MaxFailedAttempts} başarısız teslim denemesi: iade süreci otomatik başladı.",
        CargoStatus.ReturnedToSender => "Kargo göndericiye iade edildi.",
        CargoStatus.Delivered => "Kargo alıcıya teslim edildi (teslim kodu doğrulandı).",
        _ => throw new InvalidOperationException($"Demo hareket açıklaması tanımsız: {step.Status}")
    };

    private static string ReasonName(DeliveryFailureReason reason)
        => typeof(DeliveryFailureReason).GetField(reason.ToString())?.GetCustomAttribute<DisplayAttribute>()?.Name
           ?? reason.ToString();

    // Gerçek üreteç (kriptografik rastgele + DB'de var mı kontrolü). Bu partideki numaralar henüz DB'de olmadığı için
    // parti içi çakışmayı HashSet yakalar.
    private async Task<string> NextTrackingNumberAsync(HashSet<string> used)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var candidate = await _trackingNumberGenerator.GenerateAsync();
            if (used.Add(candidate))
                return candidate;
        }

        throw new InvalidOperationException("Demo kargolar için boş takip numarası bulunamadı.");
    }

    // GERİYE TARİHLEME. Neden gerekli?
    // CargoTrackDbContext.ApplyAuditFields, Added durumundaki her BaseEntity'nin CreatedDate'ini DateTime.Now ile EZER
    // (üretim kuralı: kayıt tarihi istemciden gelmez, doğru olan budur ve DEĞİŞTİRİLMEDİ).
    // Ama kargo kabul tarihi = Cargo.CreatedDate (dashboard, raporlar, "bugün kabul edilen", 7 günlük trafik buna bakar).
    // Seed sonrası hepsi "bugün" olsaydı demo grafikleri anlamsız olurdu.
    // Çözüm: kayıt bittikten SONRA, aynı transaction içinde, ExecuteUpdate ile doğrudan SQL UPDATE.
    // ExecuteUpdate change tracker'dan ve SaveChanges override'ından geçmez → override'ı atlatmanın açık ve tek noktalı yolu.
    private async Task BackdateAsync(
        DateTime baseDate,
        IEnumerable<Customer> customers,
        IEnumerable<Employee> employees,
        IReadOnlyList<(Cargo Cargo, DemoCargoPlan Plan)> cargoPlans)
    {
        var customerIds = customers.Select(c => c.Id).ToList();
        var employeeIds = employees.Select(e => e.Id).ToList();
        var cargoIds = cargoPlans.Select(x => x.Cargo.Id).ToList();

        await _customerRepository.GetQueryable()
            .Where(c => customerIds.Contains(c.Id))
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.CreatedDate, baseDate));

        await _addressRepository.GetQueryable()
            .Where(a => customerIds.Contains(a.CustomerId))
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.CreatedDate, baseDate));

        await _employeeRepository.GetQueryable()
            .Where(e => employeeIds.Contains(e.Id))
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.CreatedDate, baseDate));

        // Kargo: oluşturma = kabul anı; son hareketi varsa güncelleme = son hareket anı
        foreach (var (cargo, plan) in cargoPlans)
        {
            DateTime? updatedDate = plan.Steps.Count > 1 ? plan.LastStepAt : null;
            await _cargoRepository.GetQueryable()
                .Where(c => c.Id == cargo.Id)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(c => c.CreatedDate, plan.AcceptedAt)
                    .SetProperty(c => c.UpdatedDate, updatedDate));
        }

        // Olay kayıtları: oluşturma tarihi = olayın kendi tarihi (her tablo için tek SQL cümlesi, satır satır değil)
        await _movementRepository.GetQueryable()
            .Where(m => cargoIds.Contains(m.CargoId))
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.CreatedDate, m => m.MovementDate));

        await _deliveryRepository.GetQueryable()
            .Where(d => cargoIds.Contains(d.CargoId))
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.CreatedDate, d => d.DeliveredDate));

        await _deliveryExceptionRepository.GetQueryable()
            .Where(x => cargoIds.Contains(x.CargoId))
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.CreatedDate, x => x.AttemptDate));
    }

    // ================= GİRİŞ HESAPLARI =================

    private async Task EnsureAccountsAsync()
    {
        var accounts = DemoDataCatalog.Employees
                .Where(e => e.AccountEmail is not null)
                .Select(e => (Email: e.AccountEmail!, Role: RoleNames.Manager, EmployeePhone: (string?)e.Phone, CustomerEmail: (string?)null))
            .Concat(DemoDataCatalog.Customers
                .Where(c => c.HasAccount)
                .Select(c => (Email: c.Email, Role: RoleNames.User, EmployeePhone: (string?)null, CustomerEmail: (string?)c.Email)))
            .ToList();

        var missing = new List<(string Email, string Role, string? EmployeePhone, string? CustomerEmail)>();
        foreach (var account in accounts)
            if (await _userManager.FindByEmailAsync(account.Email) is null)
                missing.Add(account);

        if (missing.Count == 0)
            return;

        var password = _configuration[PasswordConfigKey];
        if (string.IsNullOrWhiteSpace(password))
        {
            _logger.LogWarning(
                "{Key} ayarı yok: {Count} demo giriş hesabı oluşturulmadı (demo kargo verisi etkilenmez). " +
                "WebUI → Manage User Secrets'a ekleyip uygulamayı yeniden başlatın.",
                PasswordConfigKey, missing.Count);
            return;
        }

        foreach (var account in missing)
        {
            if (account.EmployeePhone is not null)
                await CreateEmployeeAccountAsync(account.Email, account.EmployeePhone, password);
            else
                await CreateCustomerAccountAsync(account.CustomerEmail!, password);
        }

        _logger.LogInformation("Demo giriş hesapları oluşturuldu: {Emails}", string.Join(", ", missing.Select(m => m.Email)));
    }

    private async Task CreateEmployeeAccountAsync(string email, string phone, string password)
    {
        var employee = await _employeeRepository.GetQueryable(asNoTracking: false)
            .FirstOrDefaultAsync(e => e.Phone == phone && e.AppUserId == null);
        if (employee is null)
        {
            _logger.LogWarning("Demo personel bulunamadı veya zaten hesabı var, {Email} atlandı.", email);
            return;
        }

        await CreateLinkedUserAsync(email, password, RoleNames.Manager,
            employee.FirstName, employee.LastName, employee.Phone,
            await _employeeRepository.GetQueryable().Where(e => e.Id == employee.Id).Select(e => e.CreatedDate).FirstAsync(),
            userId => employee.AppUserId = userId);
    }

    private async Task CreateCustomerAccountAsync(string email, string password)
    {
        var customer = await _customerRepository.GetQueryable(asNoTracking: false)
            .FirstOrDefaultAsync(c => c.Email == email && c.AppUserId == null);
        if (customer is null)
        {
            _logger.LogWarning("Demo müşteri bulunamadı veya zaten hesabı var, {Email} atlandı.", email);
            return;
        }

        await CreateLinkedUserAsync(email, password, RoleNames.User,
            customer.FirstName, customer.LastName, customer.Phone,
            await _customerRepository.GetQueryable().Where(c => c.Id == customer.Id).Select(c => c.CreatedDate).FirstAsync(),
            userId => customer.AppUserId = userId);
    }

    // EmployeeService.CreateAccountAsync / AuthService.RegisterAsync ile aynı kalıp:
    // kullanıcı + rol + bağlantı = 3 adım, TEK transaction. IdentityResult kontrol edilir (Identity hata fırlatmaz).
    private async Task CreateLinkedUserAsync(
        string email, string password, string role,
        string firstName, string lastName, string phone, DateTime createdDate, Action<int> link)
    {
        var user = new AppUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FirstName = firstName,
            LastName = lastName,
            PhoneNumber = phone,
            IsActive = true,
            // AppUser BaseEntity değil, override ezmez: bağlı demo kaydıyla aynı gün.
            // (Tarih DB'den projeksiyonla okunur: aynı açılışta seed edildiyse takipteki nesnede geriye tarihleme öncesi değer durur.)
            CreatedDate = createdDate
        };

        await _unitOfWork.BeginTransactionAsync();
        try
        {
            EnsureSucceeded(await _userManager.CreateAsync(user, password), $"Demo hesabı oluşturulamadı ({email})");
            EnsureSucceeded(await _userManager.AddToRoleAsync(user, role), $"Demo hesabına '{role}' rolü atanamadı ({email})");

            link(user.Id);   // takipli Employee/Customer → bağlantı
            await _unitOfWork.SaveChangesAsync();

            await _unitOfWork.CommitTransactionAsync();
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync();
            throw;
        }
    }

    private static void EnsureSucceeded(IdentityResult result, string message)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(
                $"{message}: {string.Join(", ", result.Errors.Select(e => e.Description))}");
    }
}
