using CargoTrack.Business.Exceptions;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;

namespace CargoTrack.WebUI.Middlewares;

// Pipeline'ın en dışındaki güvenlik ağı: alttaki hiçbir katmanın yakalamadığı
// exception'lar buraya düşer. Kural:
//   BusinessException  → beklenen hata: mesaj kullanıcıya, Warning log
//   diğer her şey      → beklenmeyen hata: genel mesaj kullanıcıya, detay + TraceId log'a
public class GlobalExceptionMiddleware
{
    public const string ErrorItemKey = "CargoTrack.Error";
    private const string ErrorPath = "/Home/Error";
    private const string GenericMessage = "Beklenmeyen bir hata oluştu. Lütfen daha sonra tekrar deneyin.";

    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;
    private readonly IWebHostEnvironment _environment;

    public GlobalExceptionMiddleware(
        RequestDelegate next,
        ILogger<GlobalExceptionMiddleware> logger,
        IWebHostEnvironment environment)
    {
        _next = next;
        _logger = logger;
        _environment = environment;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            var traceId = Activity.Current?.Id ?? context.TraceIdentifier;
            var (statusCode, message) = Classify(ex, context, traceId);

            // Cevabın bir kısmı tarayıcıya gitmişse artık sayfayı değiştiremeyiz
            if (context.Response.HasStarted)
                throw;

            // Geliştirmede beklenmeyen hatayı gizleme: Developer Exception Page stack trace'i göstersin
            if (statusCode == StatusCodes.Status500InternalServerError && _environment.IsDevelopment())
                throw;

            await WriteErrorAsync(context, new ErrorDetails(statusCode, message, traceId));
        }
    }

    private (int StatusCode, string Message) Classify(Exception ex, HttpContext context, string traceId)
    {
        switch (ex)
        {
            case NotFoundException:
                _logger.LogWarning("Kayıt bulunamadı: {Message} ({Path})", ex.Message, context.Request.Path);
                return (StatusCodes.Status404NotFound, ex.Message);

            case BusinessException:
                _logger.LogWarning("İş kuralı ihlali: {Message} ({Path})", ex.Message, context.Request.Path);
                return (StatusCodes.Status400BadRequest, ex.Message);

            default:
                // Detay sadece log'da; kullanıcı TraceId'yi destek ekibine söyler, biz log'da buluruz
                _logger.LogError(ex, "Beklenmeyen hata. TraceId: {TraceId} ({Method} {Path})",
                    traceId, context.Request.Method, context.Request.Path);
                return (StatusCodes.Status500InternalServerError, GenericMessage);
        }
    }

    private async Task WriteErrorAsync(HttpContext context, ErrorDetails error)
    {
        context.Response.Clear();
        context.Response.StatusCode = error.StatusCode;

        // AJAX / fetch isteği: HTML sayfa değil JSON bekler (standart format: ProblemDetails)
        if (WantsJson(context.Request))
        {
            var problem = new ProblemDetails { Status = error.StatusCode, Title = error.Message };
            problem.Extensions["traceId"] = error.TraceId;
            await context.Response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json");
            return;
        }

        // Normal sayfa isteği: aynı isteği /Home/Error'a yeniden çalıştır (redirect değil →
        // adres çubuğu değişmez, status code korunur, mesaj URL'ye yazılmaz)
        context.Items[ErrorItemKey] = error;
        var originalPath = context.Request.Path;
        context.Request.Path = ErrorPath;
        context.SetEndpoint(null);           // eski eşleşmeyi unut, routing yeniden eşlesin
        context.Request.RouteValues.Clear();
        try
        {
            await _next(context);
        }
        finally
        {
            context.Request.Path = originalPath;
        }
    }

    private static bool WantsJson(HttpRequest request) =>
        request.Headers.XRequestedWith == "XMLHttpRequest"
        || request.Headers.Accept.ToString().Contains("application/json");
}
