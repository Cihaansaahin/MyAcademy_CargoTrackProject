namespace CargoTrack.Business.Services.Abstract;

public interface ITrackingNumberGenerator
{
    // Veritabanında henüz kullanılmamış (silinmişler dahil) bir takip numarası üretir.
    Task<string> GenerateAsync();
}
