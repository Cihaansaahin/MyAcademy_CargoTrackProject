namespace CargoTrack.DTO.TransferCenters;

public class TransferCenterListDto
{
    public int Id { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string CityName { get; init; } = string.Empty;
    public string AddressLine { get; init; } = string.Empty;
    public int ActiveBranchCount { get; init; } // SQL'de COUNT alt sorgusu, şubeler belleğe çekilmez
    public bool IsActive { get; init; }
}
