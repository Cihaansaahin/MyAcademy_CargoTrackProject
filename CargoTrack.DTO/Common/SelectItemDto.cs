namespace CargoTrack.DTO.Common;

// Açılır listeler (il, transfer merkezi, şube...) için en küçük ortak şekil: değer + görünen metin
public class SelectItemDto
{
    public int Id { get; init; }
    public string Text { get; init; } = string.Empty;
}
