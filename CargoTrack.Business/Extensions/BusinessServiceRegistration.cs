using CargoTrack.Business.Deliveries;
using CargoTrack.Business.Identity;
using CargoTrack.Business.Seed;
using CargoTrack.Business.Services.Abstract;
using CargoTrack.Business.Services.Concrete;
using CargoTrack.DataAccess.Extensions;
using CargoTrack.Entity.Entities;
using FluentValidation;
using Mapster;
using MapsterMapper;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace CargoTrack.Business.Extensions;

public static class BusinessServiceRegistration
{
    public static IServiceCollection AddBusinessLayer(
        this IServiceCollection services, string connectionString, string deliveryCodeHmacKey)
    {
        services.AddDataAccessLayer(connectionString);

        // Identity'nin varsayılan fabrikasını eziyoruz: cookie'ye BranchId/CustomerId de yazılsın.
        // AddIdentity (DataAccess'te) önce çağrıldığı için son kayıt bizimki olur ve o kullanılır.
        services.AddScoped<IUserClaimsPrincipalFactory<AppUser>, AppUserClaimsPrincipalFactory>();

        // Mapster: assembly'deki tüm IRegister sınıflarını (eşleme istisnaları) bul.
        // Config bir kez kurulur (Singleton), IMapper servislere enjekte edilir.
        var mapsterConfig = TypeAdapterConfig.GlobalSettings;
        mapsterConfig.Scan(typeof(BusinessServiceRegistration).Assembly);
        services.AddSingleton(mapsterConfig);
        services.AddScoped<IMapper, ServiceMapper>();

        // FluentValidation: assembly'deki tüm AbstractValidator<T> sınıflarını IValidator<T> olarak kaydet
        services.AddValidatorsFromAssembly(typeof(BusinessServiceRegistration).Assembly);

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ILookupService, LookupService>();
        services.AddScoped<IBranchService, BranchService>();
        services.AddScoped<ITransferCenterService, TransferCenterService>();
        services.AddScoped<ICustomerService, CustomerService>();
        services.AddScoped<IEmployeeService, EmployeeService>();
        services.AddScoped<ICargoPricingService, CargoPricingService>();
        services.AddScoped<ITrackingNumberGenerator, TrackingNumberGenerator>();
        services.AddScoped<IAuditLogService, AuditLogService>();
        services.AddScoped<ICargoService, CargoService>();
        // Faz 11: herkese açık (girişsiz) takip. Kullanıcı bağlamı OLMAYAN ayrı servis.
        services.AddScoped<ICargoTrackingService, CargoTrackingService>();

        // Faz 12: müşteri paneli. Filtre ŞUBE değil MÜŞTERİ (CustomerId claim'i).
        services.AddScoped<ICustomerCargoService, CustomerCargoService>();

        // Faz 13.2: Admin performans raporları (sadece okuma, sadece Admin)
        services.AddScoped<IReportService, ReportService>();

        // Faz 13.3: İşlem Kayıtları OKUMA servisi (yazan IAuditLogService'ten ayrı; sadece Admin)
        services.AddScoped<IAuditLogQueryService, AuditLogQueryService>();

        // Faz 14.5a: Admin fiyat kuralları (tarife + ek hizmet ücretleri; sadece Admin)
        services.AddScoped<IPriceRuleService, PriceRuleService>();

        // Faz 14.5b: Admin kullanıcı (giriş hesabı) yönetimi. EmployeeService de hesap aktif/pasif için bunu kullanır.
        services.AddScoped<IUserAdminService, UserAdminService>();

        // Faz 9 — teslim kodu. Hasher burada (açılışta) yaratılır: anahtar bozuksa uygulama hemen patlar,
        // ilk teslimatta değil. Sadece anahtarı tutar, durumsuz → Singleton güvenli.
        services.AddSingleton(new DeliveryCodeHasher(deliveryCodeHmacKey));
        // SMS sözleşmesi Business'ta; şimdilik uygulaması log'a yazar (gerçek SMS firması gelince sadece bu satır değişir).
        services.AddSingleton<ISmsSender, LogSmsSender>();

        // "Şimdi" bilgisi DI'dan gelir (DateTime.Now yerine): testte sabit bir saat verilebilir.
        services.AddSingleton(TimeProvider.System);

        return services;
    }

    public static async Task InitializeBusinessLayerAsync(
    this IServiceProvider serviceProvider, bool includeDemoData)
    {
        // Önce DataAccess'in seed'i: tarifeler, (demo ise) TM + şubeler, roller, admin
        await serviceProvider.SeedDataAccessAsync(includeDemoData);

        if (!includeDemoData)
            return;

        // Faz 14.1: demo müşteri/personel/kargo. Gerçek iş kurallarıyla üretildiği için Business'ta.
        // DI'a kaydedilmez (sadece açılışta bir kez, sadece Development): ActivatorUtilities bağımlılıkları scope'tan çözer.
        using var scope = serviceProvider.CreateScope();
        var demoSeeder = ActivatorUtilities.CreateInstance<DemoDataSeeder>(scope.ServiceProvider);
        await demoSeeder.SeedAsync();
    }
}