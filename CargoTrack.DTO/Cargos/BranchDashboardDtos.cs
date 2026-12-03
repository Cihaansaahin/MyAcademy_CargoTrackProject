namespace CargoTrack.DTO.Cargos;

// Faz 12.3: Şube (Manager) Genel Bakış. Sayılar ŞUBE FİLTRESİNDEN geçmiş kargolardan (ScopedCargos).
// Kişisel veri yok: sadece sayılar + liste satırı (CargoListDto, o da kişisel veri taşımaz).
public class BranchDashboardDto
{
    public string BranchCode { get; init; } = string.Empty;
    public string BranchName { get; init; } = string.Empty;

    // ---- Bekleyen işler (şu an BENİM şubemde duran, sıradaki adımı benden bekleyen) ----
    public int ToDispatch { get; init; }            // kabul edildi / çıkış şubesinde → TM'ye ya da varış şubesine sevk bekliyor
    public int ReadyForDistribution { get; init; }  // varış şubesine ulaştı → dağıtıma çıkarılacak
    public int OutForDelivery { get; init; }        // kuryede (dağıtım listesi)
    public int Problem { get; init; }               // teslim edilemedi + iade sürecinde (Sorunlu Kargolar ekranıyla aynı kural)

    // ---- Genel durum ----
    public int Incoming { get; init; }              // bana gelecek, henüz yolda (başka şubede ya da TM'de)
    public int Delayed { get; init; }               // tahmini teslim günü geçmiş, teslim/iade edilmemiş
    public int AcceptedToday { get; init; }         // bugün bu şubede kabul edilen

    // En çok geciken 10 kargo (tahmini teslimi en eski olan önce)
    public IReadOnlyList<CargoListDto> DelayedCargos { get; init; } = [];
}
