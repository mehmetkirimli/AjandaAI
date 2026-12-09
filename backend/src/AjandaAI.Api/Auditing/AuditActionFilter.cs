// [AuditAction] ile işaretli action'lar için "kim, ne, hangi kayıt, sonuç" audit logunu yazan global action filter'dır.
// Global kayıtlıdır (Program.cs); etiket yoksa hiçbir şey yapmaz. Servisleri DI'dan alır (attribute alamaz).
// Action'ı sarar: await next() öncesi action'dan önce, sonrası action'dan sonra çalışır; action exception fırlatsa da
// "sonra" kısmı çalışır (exception executed.Exception'dadır) ve Outcome=Exception yazılır; exception yine middleware'e gider.
// Kimlik claim'den okunur (ICurrentUser kimliksizde fırlatır; audit asıl işlemi asla bozmamalı). İstek gövdesi
// loglanmaz (şifre vb. hassas veri, ADR 0016); yalnızca route'taki id.

using AjandaAI.Application.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace AjandaAI.Api.Auditing;

public sealed class AuditActionFilter : IAsyncActionFilter
{
    public const string Template = "Audit {AuditAction} {UserId} {ResourceId} {Outcome}";

    private readonly ILogger<AuditActionFilter> _logger;

    public AuditActionFilter(ILogger<AuditActionFilter> logger)
    {
        _logger = logger;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        // ÖNCE: etiketi oku. Etiket yoksa filter şeffaftır.
        var audit = context.ActionDescriptor.EndpointMetadata.OfType<AuditActionAttribute>().FirstOrDefault();
        if (audit is null)
        {
            await next();
            return;
        }

        // ACTION burada çalışır. Action'ın exception'ı buraya fırlamaz, executed.Exception'a konur.
        var executed = await next();

        // SONRA: sonuç belli. HTTP status kodu henüz yok (ApiResponseFilter bir result filter'dır, bizden sonra çalışır);
        // bu yüzden sonucu ApiResponse'un ResultType'ından okuruz.
        var outcome = executed switch
        {
            { Exception: not null, ExceptionHandled: false } => "Exception",
            { Result: ObjectResult { Value: IApiResponse response } } => response.ResultType.ToString(),
            _ => "Unknown"
        };
        var userId = context.HttpContext.User.FindFirst(JwtOptions.UserIdClaim)?.Value;
        var resourceId = context.RouteData.Values.TryGetValue("id", out var id) ? id?.ToString() : null;

        _logger.LogInformation(Template, audit.Action, userId, resourceId, outcome);
    }
}
