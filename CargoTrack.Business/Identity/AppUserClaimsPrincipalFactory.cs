using CargoTrack.DataAccess.Repositories.Abstract;
using CargoTrack.Entity.Common;
using CargoTrack.Entity.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Security.Claims;

namespace CargoTrack.Business.Identity;


public class AppUserClaimsPrincipalFactory : UserClaimsPrincipalFactory<AppUser, AppRole>
{
    private readonly IRepository<Employee> _employeeRepository;
    private readonly IRepository<Customer> _customerRepository;

    public AppUserClaimsPrincipalFactory(
        UserManager<AppUser> userManager,
        RoleManager<AppRole> roleManager,
        IOptions<IdentityOptions> options,
        IRepository<Employee> employeeRepository,
        IRepository<Customer> customerRepository)
        : base(userManager, roleManager, options)
    {
        _employeeRepository = employeeRepository;
        _customerRepository = customerRepository;
    }

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(AppUser user)
    {
        // Önce Identity'nin standart claim'leri (Id, ad, roller)
        var identity = await base.GenerateClaimsAsync(user);

        // Personelse şubesi (Manager / Officer / Courier). Silinmiş personel global filtreyle gelmez.
        var branchId = await _employeeRepository.GetQueryable()
            .Where(e => e.AppUserId == user.Id)
            .Select(e => (int?)e.BranchId)
            .FirstOrDefaultAsync();

        if (branchId.HasValue)
            identity.AddClaim(new Claim(AppClaimTypes.BranchId, branchId.Value.ToString()));

        // Müşteriyse müşteri numarası (User paneli "benim kargolarım" için)
        var customerId = await _customerRepository.GetQueryable()
            .Where(c => c.AppUserId == user.Id)
            .Select(c => (int?)c.Id)
            .FirstOrDefaultAsync();

        if (customerId.HasValue)
            identity.AddClaim(new Claim(AppClaimTypes.CustomerId, customerId.Value.ToString()));

        return identity;
    }
}
