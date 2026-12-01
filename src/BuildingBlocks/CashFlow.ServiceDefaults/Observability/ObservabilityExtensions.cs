using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace CashFlow.ServiceDefaults.Observability;

public static class ObservabilityExtensions
{
    public static WebApplicationBuilder AddJsonLogging(this WebApplicationBuilder builder)
    {
        builder.Logging.ClearProviders();
        builder.Logging.AddJsonConsole(o =>
        {
            o.IncludeScopes = true;
            o.UseUtcTimestamp = true;
            o.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ ";
        });
        return builder;
    }

    // Log JSON + OpenTelemetry (traces e métricas). Cada serviço acrescenta suas próprias fontes de
    // atividade e medidores. O exportador OTLP só é ligado quando há endpoint: o de OpenTelemetry:OtlpEndpoint
    // ou, na falta dele, o da variável padrão OTEL_EXPORTER_OTLP_ENDPOINT (injetada pelo .NET Aspire), caso em
    // que o SDK lê endpoint, protocolo e cabeçalhos das variáveis OTEL_* e os logs também vão para o coletor.
    public static WebApplicationBuilder AddCashFlowObservability(
        this WebApplicationBuilder builder,
        string serviceName,
        string[]? activitySources = null,
        string[]? meters = null)
    {
        builder.AddJsonLogging();

        var otlpEndpoint = builder.Configuration["OpenTelemetry:OtlpEndpoint"];
        var useStandardOtlpVariables = string.IsNullOrWhiteSpace(otlpEndpoint)
            && !string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]);

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(r => r.AddService(serviceName))
            .WithTracing(t =>
            {
                t.AddAspNetCoreInstrumentation(o => o.Filter = ctx => !ctx.Request.Path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase))
                    .AddHttpClientInstrumentation()
                    .AddNpgsql()
                    .AddSource(activitySources ?? []);
                if (useStandardOtlpVariables)
                {
                    t.AddOtlpExporter();
                }
                else if (!string.IsNullOrWhiteSpace(otlpEndpoint))
                {
                    t.AddOtlpExporter(o => o.Endpoint = new Uri(otlpEndpoint));
                }
            })
            .WithMetrics(m =>
            {
                m.AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddMeter("System.Runtime")
                    .AddMeter(meters ?? []);
                if (useStandardOtlpVariables)
                {
                    m.AddOtlpExporter();
                }
                else if (!string.IsNullOrWhiteSpace(otlpEndpoint))
                {
                    m.AddOtlpExporter(o => o.Endpoint = new Uri(otlpEndpoint));
                }
            });

        if (useStandardOtlpVariables)
        {
            builder.Logging.AddOpenTelemetry(o =>
            {
                o.IncludeFormattedMessage = true;
                o.IncludeScopes = true;
                o.AddOtlpExporter();
            });
        }

        return builder;
    }
}
