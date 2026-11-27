using CargoTrack.DTO.Branches;
using CargoTrack.DTO.Common;

namespace CargoTrack.Business.Services.Abstract;

public interface IBranchService
{
    Task<PagedResult<BranchListDto>> GetPagedAsync(string? search, int page);
    Task<BranchFormDto> GetForEditAsync(int id);
    Task<int> CreateAsync(BranchFormDto dto);
    Task UpdateAsync(BranchFormDto dto);
    Task SetActiveAsync(int id, bool isActive);
    Task DeleteAsync(int id);
}
