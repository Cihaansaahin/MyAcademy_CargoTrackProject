using CargoTrack.Business.Identity;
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
        this IServiceCollection services, string connectionString)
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

        // "Şimdi" bilgisi DI'dan gelir (DateTime.Now yerine): testte sabit bir saat verilebilir.
        services.AddSingleton(TimeProvider.System);

        return services;
    }

    public static Task InitializeBusinessLayerAsync(
    this IServiceProvider serviceProvider, bool includeDemoData)
    {
        return serviceProvider.SeedDataAccessAsync(includeDemoData);
    }
}