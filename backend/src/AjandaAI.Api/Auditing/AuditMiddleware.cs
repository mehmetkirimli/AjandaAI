// KARŞILAŞTIRMA (C): AuditActionFilter'ın yaptığı işi middleware ile yapar; aynı [AuditAction] etiketini okur.
// Fark: middleware MVC'nin DIŞINDA çalışır. Etiketi endpoint metadata'sından okur ama action parametrelerini ve
// dönen ApiResponse'u göremez; yalnızca HTTP durum kodunu görür. Action exception fırlatırsa exception
// await _next() satırından olduğu gibi fırlar (filter'daki gibi paketlenmez); try/catch olmasa sonraki satıra gelinmez.
// Yakalasak bile o an durum kodu henüz 200'dür: 500'ü dıştaki ExceptionHandlingMiddleware daha sonra yazar.

namespace AjandaAI.Api.Auditing;

public sealed class AuditMiddleware
{
    public const string Template = "AuditMw {AuditAction} {UserId} {ResourceId} {StatusCode} {Outcome}";

    private readonly RequestDelegate _next;
    private readonly ILogger<AuditMiddleware> _logger;

    public AuditMiddleware(RequestDelegate next, ILogger<AuditMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // Routing pipeline'ın başında çalıştığı için hangi endpoint'e gidileceği burada zaten bellidir.
        var audit = context.GetEndpoint()?.Metadata.GetMetadata<AuditActionAttribute>();
        if (audit is null)
        {
            await _next(context);
            return;
        }

        try
        {
            await _next(context);
        }
        catch (Exception)
        {
            // Exception buraya ÇIPLAK gelir. Response.StatusCode'a bakarsak henüz 200'dür (kimse 500 yazmadı).
            Log(context, audit, "Exception");
            throw; // yutma: dıştaki ExceptionHandlingMiddleware 500'e çevirsin
        }

        Log(context, audit, context.Response.StatusCode < 400 ? "Success" : "Failure");
    }

    private void Log(HttpContext context, AuditActionAttribute audit, string outcome) =>
        _logger.LogInformation(Template, audit.Action,
            context.User.FindFirst(Application.Common.JwtOptions.UserIdClaim)?.Value,
            context.GetRouteValue("id")?.ToString(),
            context.Response.StatusCode,
            outcome);
}
