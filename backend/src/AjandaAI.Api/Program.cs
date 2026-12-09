using System.Data.Common;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using AjandaAI.Api.Assistant;
using AjandaAI.Api.Auditing;
using AjandaAI.Api.Auth;
using AjandaAI.Api.Filters;
using AjandaAI.Api.Logging;
using AjandaAI.Api.Mcp;
using AjandaAI.Api.Middleware;
using AjandaAI.Application.Common;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using AjandaAI.Infrastructure;
using AjandaAI.ServiceDefaults;
using Scalar.AspNetCore;
using Serilog;
using Serilog.Events;

var builder = WebApplication.CreateBuilder(args);

// Serilog yapılandırması tamamen appsettings*.json'daki "Serilog" bölümünden okunur;
// burada sink/seviye hardcode edilmez. Elasticsearch gibi bir sink'e geçiş yalnızca
// config değişikliği (appsettings + paket referansı) gerektirir.
// Destructuring policy, {@Nesne} loglarındaki kişisel verileri maskeleyen güvenlik ağıdır.
// writeToProviders: Serilog olayları ILoggerProvider'lara da gider; Aspire ile çalışırken OpenTelemetry
// provider'ı (ServiceDefaults) bunları dashboard'a taşır. Mongo ve konsol sink'leri aynen çalışır (ADR 0028).
// Health yoklamaları hiç loglanmaz: Aspire /health'i birkaç saniyede bir çağırır; ASP.NET Core'un her istek için
// yazdığı 3-4 satır Mongo'yu doldururdu (ilk denemede 18 logun 16'sı buydu).
builder.Host.UseSerilog((context, services, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services)
    .Destructure.With<SensitiveDataDestructuringPolicy>()
    .Filter.ByExcluding(IsHealthProbe),
    writeToProviders: true);

// Aspire servis varsayılanları: OpenTelemetry + health check'ler (ADR 0028).
builder.AddServiceDefaults();

builder.Services.AddInfrastructure(builder.Configuration);

if (builder.Environment.IsDevelopment())
{
    builder.Services.AddDevelopmentInfrastructure();
}

// Authentication: JWT Bearer (ADR 0018). Claim adları dönüştürülmez ("sub", "role" olduğu gibi kalır).
// ClockSkew sıfır: 15 dakikalık access token süresi dolduğu anda reddedilir (AUTH-31).
var jwtSection = builder.Configuration.GetSection(JwtOptions.SectionName);
builder.Services.Configure<JwtOptions>(jwtSection);
var jwtOptions = jwtSection.Get<JwtOptions>() ?? new JwtOptions();
if (Encoding.UTF8.GetByteCount(jwtOptions.SigningKey) < 32)
{
    throw new InvalidOperationException("Jwt:SigningKey tanımlı değil veya 32 byte'tan kısa.");
}

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
            NameClaimType = JwtOptions.UserIdClaim,
            RoleClaimType = JwtOptions.RoleClaim
        };
    })
    // Kişisel erişim anahtarı (ADR 0024): yalnızca /mcp politikası ister; varsayılan şema JWT kalır.
    .AddScheme<AuthenticationSchemeOptions, PersonalAccessTokenAuthenticationHandler>(
        PersonalAccessTokenAuthenticationHandler.SchemeName, null);

// Her endpoint varsayılan olarak kimlik ister; herkese açık olanlar [AllowAnonymous] alır (ADR 0019).
// /mcp yalnızca anahtar kabul eder; JWT ile /mcp'ye girilemez (MCP-17).
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
    options.AddPolicy(McpEndpoint.AuthorizationPolicy, policy => policy
        .AddAuthenticationSchemes(PersonalAccessTokenAuthenticationHandler.SchemeName)
        .RequireAuthenticatedUser());
});

// MCP sunucusu (ADR 0024): Streamable HTTP, durumsuz (her istek kendi kimliğiyle gelir).
builder.Services.AddMcpServer()
    .WithHttpTransport(options => options.Stateless = true)
    .WithTools<AjandaTools>();

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();

// Web istemcisi (ADR 0021): e-posta linkleri frontend sayfasını gösterir; tarayıcı farklı bir
// origin'den (Vite: http://localhost:5173) istek attığı için CORS gerekir. İzinli origin'ler
// config'den okunur; tanımlı değilse hiçbir origin'e izin verilmez. Token body/header ile taşınır,
// cookie yok (ADR 0018) — bu yüzden AllowCredentials kullanılmaz.
builder.Services.Configure<FrontendOptions>(builder.Configuration.GetSection(FrontendOptions.SectionName));
var corsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy => policy
        .WithOrigins(corsOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod()));

var authRateLimit = builder.Configuration.GetSection("RateLimiting:Auth");
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(AuthRateLimit.PolicyName, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = authRateLimit.GetValue("PermitLimit", AuthRateLimit.DefaultPermitLimit),
                Window = TimeSpan.FromSeconds(
                    authRateLimit.GetValue("WindowSeconds", AuthRateLimit.DefaultWindowSeconds)),
                QueueLimit = 0
            }));

    // /mcp: anahtar başına sınır (ADR 0024 §2). Toplu ekleme seri_ekle ile yapılır; bu sınır emniyet kemeridir.
    var mcpRateLimit = builder.Configuration.GetSection("RateLimiting:Mcp");
    options.AddPolicy(McpEndpoint.RateLimitPolicy, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.User.FindFirst(PersonalAccessTokenAuthenticationHandler.TokenIdClaim)?.Value
                ?? httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = mcpRateLimit.GetValue("PermitLimit", McpEndpoint.DefaultPermitLimit),
                Window = TimeSpan.FromSeconds(
                    mcpRateLimit.GetValue("WindowSeconds", McpEndpoint.DefaultWindowSeconds)),
                QueueLimit = 0
            }));

    // /api/assistant (ADR 0025 §4): kullanıcı başına dakikada 10 (uç politikası) + günde 200 (global limiter,
    // yalnızca asistan yolunda; diğer uçlar sınırsız geçer). Reddedilen asistan isteği Türkçe mesaj alır.
    var assistantRateLimit = builder.Configuration.GetSection("RateLimiting:Assistant");
    static string AssistantPartition(HttpContext httpContext) =>
        httpContext.User.FindFirst(JwtOptions.UserIdClaim)?.Value
            ?? httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    options.AddPolicy(AssistantRateLimit.PolicyName, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(AssistantPartition(httpContext), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = assistantRateLimit.GetValue("PermitLimit", AssistantRateLimit.DefaultPermitLimit),
            Window = TimeSpan.FromSeconds(
                assistantRateLimit.GetValue("WindowSeconds", AssistantRateLimit.DefaultWindowSeconds)),
            QueueLimit = 0
        }));
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
        httpContext.Request.Path.StartsWithSegments(AssistantRateLimit.PathPrefix)
            ? RateLimitPartition.GetFixedWindowLimiter("assistant-day:" + AssistantPartition(httpContext),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = assistantRateLimit.GetValue("DailyLimit", AssistantRateLimit.DefaultDailyLimit),
                    Window = TimeSpan.FromDays(1),
                    QueueLimit = 0
                })
            : RateLimitPartition.GetNoLimiter(string.Empty));
    options.OnRejected = async (context, cancellationToken) =>
    {
        if (context.HttpContext.Request.Path.StartsWithSegments(AssistantRateLimit.PathPrefix))
        {
            await context.HttpContext.Response.WriteAsJsonAsync(
                ApiResponse<object>.Fail(AssistantRateLimit.RejectedMessage), cancellationToken);
        }
    };
});

// AuditActionFilter global'dir ama yalnızca [AuditAction] etiketli action'larda log yazar. Add<T>() filter'ı her istekte
// DI ile oluşturur (constructor'a ILogger gelir); attribute'un kendisi servis alamadığı için davranış filter'dadır.
builder.Services.AddControllers(options =>
    {
        options.Filters.Add<ApiResponseFilter>();
        options.Filters.Add<AuditActionFilter>();
    })
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
    .ConfigureApiBehaviorOptions(options =>
        // Model-binding hataları da ProblemDetails yerine ApiResponse formatında döner.
        // Development dışında ham mesajlar iç tip adı sızdırdığı için alan bazlı genel mesaj üretilir.
        options.InvalidModelStateResponseFactory = context =>
        {
            var errors = builder.Environment.IsDevelopment()
                ? context.ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => string.IsNullOrEmpty(e.ErrorMessage) ? "Geçersiz istek gövdesi." : e.ErrorMessage)
                    .ToList()
                : context.ModelState
                    .Where(kv => kv.Value!.Errors.Count > 0)
                    .Select(kv => ToFieldMessage(kv.Key, context.ActionDescriptor.Parameters.Select(p => p.Name)))
                    .Distinct()
                    .ToList();
            return new BadRequestObjectResult(ApiResponse<object>.ValidationFailed(errors));
        });
// OpenAPI dokümanını .NET'in yerleşik üreticisi oluşturur, Scalar gösterir (ADR 0027).
// Bearer şeması: Scalar'da login'den alınan access token girilip korumalı uçlar denenir.
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer((document, _, _) =>
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "POST /api/auth/login yanıtındaki accessToken (başına 'Bearer' yazmadan)."
        };
        document.Security ??= [];
        document.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] = []
        });
        return Task.CompletedTask;
    });
});

var app = builder.Build();

// Başlangıçta ortam ve veritabanı adı loglanır; connection string (şifre) loglanmaz.
var dbName = new DbConnectionStringBuilder
{
    ConnectionString = app.Configuration.GetConnectionString("DefaultConnection") ?? string.Empty
}.TryGetValue("Database", out var database) ? database : "(tanımsız)";
app.Logger.LogInformation("Ortam: {EnvironmentName}, Veritabanı: {DatabaseName}",
    app.Environment.EnvironmentName, dbName);

// HTTP request logging: method, path, status code, süre (ms) Serilog tarafından otomatik
// eklenir; ClientIp ve RequestId EnrichDiagnosticContext ile eklenir. /health, /alive, /openapi ve /scalar
// istekleri GetLevel ile Verbose'a düşürülüp gürültü azaltılır (MinimumLevel altında kalır).
app.UseSerilogRequestLogging(options =>
{
    options.GetLevel = (httpContext, elapsed, ex) =>
    {
        if (ex is not null)
        {
            return LogEventLevel.Error;
        }

        var path = httpContext.Request.Path;
        return path.StartsWithSegments(Extensions.HealthEndpointPath)
               || path.StartsWithSegments(Extensions.AlivenessEndpointPath)
               || path.StartsWithSegments("/openapi") || path.StartsWithSegments("/scalar")
            ? LogEventLevel.Verbose
            : LogEventLevel.Information;
    };

    options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
    {
        diagnosticContext.Set("ClientIp", httpContext.Connection.RemoteIpAddress?.ToString());
        diagnosticContext.Set("RequestId", httpContext.TraceIdentifier);
    };
});

app.UseMiddleware<ExceptionHandlingMiddleware>();

// Doküman ve arayüz yalnızca Development'ta. FallbackPolicy her endpoint'e giriş şartı koyduğu için
// AllowAnonymous gerekir; korumalı uçlar yine token ister.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    // Dışarıya veri gönderen/reklam gösteren varsayılanlar kapalı: localhost'taki "Deploy on Scalar"
    // penceresi (Developer Tools), istek telemetrisi ve dokümanı dış servise yollayan AI sohbeti.
    app.MapScalarApiReference(options => options
            .HideDeveloperTools()
            .DisableTelemetry()
            .DisableAgent())
        .AllowAnonymous();
}

// Development'ta https'e yönlendirme YAPILMAZ: web istemcisi (http://localhost:5173) API'yi http'den çağırır;
// tarayıcı CORS preflight'ında yönlendirmeyi (307) reddeder ve istek "CORS error" ile düşer.
// Bu, backend https profiliyle (Visual Studio / F5) başlatıldığında da geçerlidir (ADR 0021).
if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

// KARŞILAŞTIRMA (C): AuditActionFilter'ın middleware karşılığı. ExceptionHandlingMiddleware'in İÇİNDE durur
// (ondan sonra eklendi), kimlik doğrulamadan sonra çalışır. Hangisinin kalacağına karşılaştırma sonunda karar verilir.
app.UseMiddleware<AuditMiddleware>();

app.MapControllers();
// /health ve /alive (yalnızca Development; Aspire API'nin hazır olduğunu buradan anlar).
app.MapDefaultEndpoints();
app.MapMcp(McpEndpoint.Path)
    .RequireAuthorization(McpEndpoint.AuthorizationPolicy)
    .RequireRateLimiting(McpEndpoint.RateLimitPolicy);

app.Run();

// ModelState anahtarından alan adını çıkarır: "$.email" / "email" -> "email alanı geçersiz."
// Anahtar boşsa, kök ("$") ise veya action parametre adıysa (örn. "dto") genel mesaj döner.
static string ToFieldMessage(string key, IEnumerable<string> parameterNames)
{
    var field = key.StartsWith("$") ? key.TrimStart('$', '.') : key;
    return string.IsNullOrWhiteSpace(field) || parameterNames.Contains(field, StringComparer.OrdinalIgnoreCase)
        ? "Geçersiz istek gövdesi."
        : $"{field} alanı geçersiz.";
}

// /health ve /alive isteklerine ait log olayı mı? (RequestPath, ASP.NET Core'un istek scope'undan gelir.)
static bool IsHealthProbe(LogEvent logEvent) =>
    logEvent.Properties.TryGetValue("RequestPath", out var value)
    && value is ScalarValue { Value: string path }
    && (path.StartsWith(Extensions.HealthEndpointPath, StringComparison.OrdinalIgnoreCase)
        || path.StartsWith(Extensions.AlivenessEndpointPath, StringComparison.OrdinalIgnoreCase));

// WebApplicationFactory<Program> için top-level Program sınıfını test projelerine açar.
public partial class Program { }
