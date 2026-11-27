namespace CargoTrack.Business.Exceptions;

// FluentValidation birden fazla hata döndürebilir; hepsini tek tek forma taşıyabilmek için liste tutar.
// BusinessException'dan türer: middleware'e kadar giderse yine 400 + Türkçe mesaj.
public class ValidationFailedException : BusinessException
{
    public IReadOnlyList<string> Errors { get; }

    public ValidationFailedException(IReadOnlyList<string> errors)
        : base(string.Join(" ", errors))
    {
        Errors = errors;
    }
}
