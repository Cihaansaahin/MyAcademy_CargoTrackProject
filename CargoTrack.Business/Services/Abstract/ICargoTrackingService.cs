using CargoTrack.DTO.Tracking;

namespace CargoTrack.Business.Services.Abstract;

// HERKESE AÇIK (girişsiz) kargo takibi. Bilerek ICargoService'ten AYRI:
// ICargoService "kim soruyor?" (rol, şube) bilir ve ona göre filtreler; bu servis kimin sorduğunu BİLMEZ.
// Tek "yetki" takip numarasını bilmek → bu yüzden dönen veri baştan herkese gösterilebilecek kadar az.
public interface ICargoTrackingService
{
    // Biçimi bozuk ya da kayıtlı olmayan numara → null (ikisi dışarıya aynı görünür).
    Task<PublicTrackingDto?> TrackAsync(string? trackingNumber);
}
