using CargoTrack.DTO.Common;
using CargoTrack.DTO.TransferCenters;

namespace CargoTrack.Business.Services.Abstract;

public interface ITransferCenterService
{
    Task<PagedResult<TransferCenterListDto>> GetPagedAsync(string? search, int page);
    Task<TransferCenterFormDto> GetForEditAsync(int id);
    Task<int> CreateAsync(TransferCenterFormDto dto);
    Task UpdateAsync(TransferCenterFormDto dto);
    Task SetActiveAsync(int id, bool isActive);
    Task DeleteAsync(int id);
}
