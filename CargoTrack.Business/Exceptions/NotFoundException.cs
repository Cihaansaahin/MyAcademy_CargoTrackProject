namespace CargoTrack.Business.Exceptions;

// Aranan kayıt yok VEYA çağıranın görme yetkisi yok.
// İkisi bilerek aynı cevap: başka şubenin kargosu için "yetkin yok" demek,
// "böyle bir kargo var" bilgisini sızdırır (IDOR + bilgi sızıntısı).
public class NotFoundException : BusinessException
{
    public NotFoundException(string message = "Aradığınız kayıt bulunamadı.") : base(message)
    {
    }
}
