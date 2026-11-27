namespace CargoTrack.DTO.Branches;

// Liste ekranında sadece gösterilecek kolonlar. CityName / TransferCenterName,
// Mapster'ın "flattening" kuralıyla City.Name / TransferCenter.Name'den dolar (SQL'de JOIN).
public class BranchListDto
{
    public int Id { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string CityName { get; init; } = string.Empty;
    public string District { get; init; } = string.Empty;
    public string TransferCenterName { get; init; } = string.Empty;
    public string Phone { get; init; } = string.Empty;
    public bool IsActive { get; init; }
}
