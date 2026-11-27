using CargoTrack.DTO.Common;

namespace CargoTrack.Business.Services.Abstract;

// Formlardaki açılır listelerin tek kaynağı (il, transfer merkezi, şube)
public interface ILookupService
{
    Task<IReadOnlyList<SelectItemDto>> GetCitiesAsync();

    // Sadece aktifler listelenir; includeId = kaydın ŞU ANKİ değeri (pasif olsa bile görünsün, form bozulmasın)
    Task<IReadOnlyList<SelectItemDto>> GetTransferCentersAsync(int? includeId = null);
    Task<IReadOnlyList<SelectItemDto>> GetBranchesAsync(int? includeId = null);
}
