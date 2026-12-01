using CashFlow.Gateway;
using CashFlow.ServiceDefaults.Configuration;
using CashFlow.ServiceDefaults.Hosting;
using CashFlow.ServiceDefaults.Http;
using CashFlow.ServiceDefaults.Observability;
using CashFlow.ServiceDefaults.Security;

var builder = WebApplication.CreateBuilder(args);
const long MaxBodyBytes = 64 * 1024;

builder.AddSecretsFromFiles();
builder.ConfigureHardenedKestrel(MaxBodyBytes);
builder.AddCashFlowObservability("cashflow-gateway");

builder.Services.AddReverseProxy().LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));
builder.Services.AddGatewayRateLimiting(builder.Configuration);
builder.Services.AddHealthChecks();
builder.Services.AddCashFlowForwardedHeaders(builder.Configuration);

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(allowedOrigins)
    .WithMethods("GET", "POST")
    .WithHeaders("Authorization", "Content-Type", "Idempotency-Key")
    .WithExposedHeaders("Idempotency-Replayed", "Retry-After")
    .AllowCredentials()));

var app = builder.Build();

app.UseForwardedHeaders();
app.Use(async (ctx, next) =>
{
    if (ctx.Request.ContentLength > MaxBodyBytes)
    {
        ctx.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
        return;
    }

    await next();
});
app.UseSecurityHeaders(o =>
{
    o.PermissionsPolicy = "geolocation=(), camera=(), microphone=()";
    o.StrictTransportSecurity = true;
});
var frontDoorId = app.Configuration["Edge:RequiredFrontDoorId"];
if (!string.IsNullOrWhiteSpace(frontDoorId))
{
    app.Use(async (ctx, next) =>
    {
        if (!ctx.Request.Path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(ctx.Request.Headers["X-Azure-FDID"], frontDoorId, StringComparison.OrdinalIgnoreCase))
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        await next();
    });
}

app.UseCors();
app.UseRateLimiter();

app.MapCashFlowHealthChecks();
app.MapReverseProxy();

await app.RunAsync();

public partial class Program;
