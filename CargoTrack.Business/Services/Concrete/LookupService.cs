using CargoTrack.Business.Services.Abstract;
using CargoTrack.DataAccess.Repositories.Abstract;
using CargoTrack.DTO.Common;
using CargoTrack.Entity.Entities;
using Microsoft.EntityFrameworkCore;

namespace CargoTrack.Business.Services.Concrete;

public class LookupService : ILookupService
{
    private readonly IRepository<City> _cityRepository;
    private readonly IRepository<TransferCenter> _transferCenterRepository;
    private readonly IRepository<Branch> _branchRepository;

    public LookupService(
        IRepository<City> cityRepository,
        IRepository<TransferCenter> transferCenterRepository,
        IRepository<Branch> branchRepository)
    {
        _cityRepository = cityRepository;
        _transferCenterRepository = transferCenterRepository;
        _branchRepository = branchRepository;
    }

    public async Task<IReadOnlyList<SelectItemDto>> GetCitiesAsync()
        => await _cityRepository.GetQueryable()
            .OrderBy(c => c.Name)
            .Select(c => new SelectItemDto { Id = c.Id, Text = c.Name })
            .ToListAsync();

    public async Task<IReadOnlyList<SelectItemDto>> GetTransferCentersAsync(int? includeId = null)
        => await _transferCenterRepository.GetQueryable()
            .Where(t => t.IsActive || t.Id == includeId)
            .OrderBy(t => t.Code)
            .Select(t => new SelectItemDto { Id = t.Id, Text = t.Code + " - " + t.Name })
            .ToListAsync();

    public async Task<IReadOnlyList<SelectItemDto>> GetBranchesAsync(int? includeId = null)
        => await _branchRepository.GetQueryable()
            .Where(b => b.IsActive || b.Id == includeId)
            .OrderBy(b => b.Code)
            .Select(b => new SelectItemDto { Id = b.Id, Text = b.Code + " - " + b.Name })
            .ToListAsync();
}
