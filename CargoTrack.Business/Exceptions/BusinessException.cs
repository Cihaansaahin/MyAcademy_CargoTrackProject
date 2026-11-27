namespace CargoTrack.Business.Exceptions;

// BEKLENEN hata: bir iş kuralı ihlal edildi ("Teslim edilmiş kargo iptal edilemez.").
// Teknik detay (SQL, stack trace) ASLA buraya konmaz.

public class BusinessException : Exception
{
    public BusinessException(string message) : base(message)
    {
    }
}
