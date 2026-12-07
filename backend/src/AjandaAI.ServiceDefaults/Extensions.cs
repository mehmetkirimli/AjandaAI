// Aspire servis varsayılanları (ADR 0028): OpenTelemetry (log, metrik, trace) ve health endpoint'leri.
// Aspire şablonundan (aspire-servicedefaults 17.0.1) alındı; iki fark var:
// - Resilience ve service discovery YOK: servisler arası HTTP çağrımız yok; tüm HttpClient'lara gizli
//   retry/zaman aşımı eklemek istemiyoruz (asistanın yeniden deneme davranışı ADR 0025'te bilinçli ayarlı).
// - Health endpoint'leri AllowAnonymous: Api'deki FallbackPolicy her endpoint'e giriş şartı koyar;
//   işaret olmasa Aspire API'yi hiç "sağlıklı" görmez.
// Telemetri yalnızca OTEL_EXPORTER_OTLP_ENDPOINT doluyken (Aspire ile çalışırken) dışarı gönderilir.

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace AjandaAI.ServiceDefaults;

public static class Extensions
{
    public const string HealthEndpointPath = "/health";
    public const string AlivenessEndpointPath = "/alive";

    public static TBuilder AddServiceDefaults<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        builder.ConfigureOpenTelemetry();
        builder.AddDefaultHealthChecks();
        return builder;
    }

    public static TBuilder ConfigureOpenTelemetry<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        builder.Logging.AddOpenTelemetry(logging =>
        {
            logging.IncludeFormattedMessage = true;
            logging.IncludeScopes = true;
        });

        builder.Services.AddOpenTelemetry()
            .WithMetrics(metrics =>
            {
                metrics.AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddRuntimeInstrumentation();
            })
            .WithTracing(tracing =>
            {
                tracing.AddSource(builder.Environment.ApplicationName)
                    .AddAspNetCoreInstrumentation(options =>
                        // Health istekleri trace'e girmez (Aspire birkaç saniyede bir yoklar).
                        options.Filter = context =>
                            !context.Request.Path.StartsWithSegments(HealthEndpointPath)
                            && !context.Request.Path.StartsWithSegments(AlivenessEndpointPath))
                    .AddHttpClientInstrumentation();
            });

        if (!string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]))
        {
            builder.Services.AddOpenTelemetry().UseOtlpExporter();
        }

        return builder;
    }

    public static TBuilder AddDefaultHealthChecks<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        builder.Services.AddHealthChecks()
            // "live": süreç ayakta ve cevap veriyor mu (bağımlılıklara bakmaz).
            .AddCheck("self", () => HealthCheckResult.Healthy(), ["live"]);

        return builder;
    }

    public static WebApplication MapDefaultEndpoints(this WebApplication app)
    {
        // Health endpoint'leri yalnızca Development'ta: dışarı açık health ucu bilgi sızdırabilir
        // (bkz. https://aka.ms/aspire/healthchecks).
        if (app.Environment.IsDevelopment())
        {
            app.MapHealthChecks(HealthEndpointPath).AllowAnonymous();
            app.MapHealthChecks(AlivenessEndpointPath, new HealthCheckOptions
            {
                Predicate = r => r.Tags.Contains("live")
            }).AllowAnonymous();
        }

        return app;
    }
}
