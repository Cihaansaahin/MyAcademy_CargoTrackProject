using CargoTrack.Business.Identity;
using CargoTrack.Business.Services.Abstract;
using CargoTrack.Business.Services.Concrete;
using CargoTrack.DataAccess.Extensions;
using CargoTrack.Entity.Entities;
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

        services.AddScoped<IAuthService, AuthService>();

        return services;
    }

    public static Task InitializeBusinessLayerAsync(
    this IServiceProvider serviceProvider, bool includeDemoData)
    {
        return serviceProvider.SeedDataAccessAsync(includeDemoData);
    }
}