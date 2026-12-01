using CashFlow.Identity.Api.Configuration;
using CashFlow.Identity.Api.Endpoints;
using CashFlow.Identity.Api.Infrastructure;
using CashFlow.ServiceDefaults.Configuration;
using CashFlow.ServiceDefaults.Hosting;
using CashFlow.ServiceDefaults.Http;
using CashFlow.ServiceDefaults.Observability;
using CashFlow.ServiceDefaults.Security;

var builder = WebApplication.CreateBuilder(args);

builder.AddSecretsFromFiles();
builder.ConfigureHardenedKestrel(maxRequestBodyBytes: 8 * 1024);
builder.AddCashFlowObservability("cashflow-identity");

builder.Services
    .AddApiDefaults(builder.Configuration)
    .AddIdentityServices(builder.Configuration)
    .AddLoginRateLimiting(builder.Configuration)
    .AddAuthorization();

var app = builder.Build();

// O emissor de tokens não valida JWT nas próprias rotas: pipeline sem autenticação.
app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSecurityHeaders();
app.UseRateLimiter();

app.MapOpenApiInDevelopment();
app.MapCashFlowHealthChecks();
app.MapAuthEndpoints();
app.MapDiscoveryEndpoints();

_ = app.Services.GetRequiredService<SigningKeyProvider>();

await app.MigrateIfEnabledAsync<IdentityDbContext>();
await UserSeeder.SeedAsync(app.Services, app.Configuration, CancellationToken.None);
await app.RunAsync();

public partial class Program;
