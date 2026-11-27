using CargoTrack.Business.Services.Abstract;
using CargoTrack.Business.Tracking;
using CargoTrack.DataAccess.Repositories.Abstract;
using CargoTrack.Entity.Entities;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;

namespace CargoTrack.Business.Services.Concrete;

public class TrackingNumberGenerator : ITrackingNumberGenerator
{
    private const int MaxAttempts = 5;

    private readonly IRepository<Cargo> _cargoRepository;
    private readonly TimeProvider _timeProvider;

    public TrackingNumberGenerator(IRepository<Cargo> cargoRepository, TimeProvider timeProvider)
    {
        _cargoRepository = cargoRepository;
        _timeProvider = timeProvider;
    }

    public async Task<string> GenerateAsync()
    {
        var year = _timeProvider.GetLocalNow().Year;

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            // NEDEN RASTGELE, NEDEN KRİPTOGRAFİK?
            // Sıralı numara (…001, …002) verseydik herkese açık takip ekranında sayıyı 1 artırarak
            // başkalarının kargolarını gezebilirdik (enumeration). System.Random da tahmin edilebilir
            // (tohumundan sonraki sayılar hesaplanabilir); RandomNumberGenerator işletim sisteminin
            // güvenli rastgele kaynağını kullanır.
            var candidate = TrackingNumber.Create(
                year, RandomNumberGenerator.GetInt32(TrackingNumber.MinSequence, TrackingNumber.MaxSequence + 1));

            // IgnoreQueryFilters: unique index FİLTRESİZ → silinmiş (IsDeleted=1) kargonun numarası da dolu.
            // Global filtreyle bakarsak "boş" görür, SaveChanges'te unique index patlar.
            var exists = await _cargoRepository.GetQueryable()
                .IgnoreQueryFilters()
                .AnyAsync(c => c.TrackingNumber == candidate);

            if (!exists)
                return candidate;
        }

        // Yılda 900.000 numara var; 5 denemenin hepsi doluysa alan dolmaya yakın demektir.
        // Bu beklenmeyen bir sistem durumu → 500 + log (kullanıcının düzeltebileceği bir şey değil).
        throw new InvalidOperationException(
            $"{MaxAttempts} denemede boş takip numarası bulunamadı. Numara alanı (6 hane) büyütülmeli.");
    }
}
