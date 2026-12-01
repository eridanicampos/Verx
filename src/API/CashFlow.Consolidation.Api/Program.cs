using CashFlow.Consolidation.Api.Configuration;
using CashFlow.Consolidation.Api.Endpoints;
using CashFlow.Consolidation.Application.Configuration;
using CashFlow.Consolidation.Infrastructure.Configurations;
using CashFlow.Consolidation.Infrastructure.Context;
using CashFlow.ServiceDefaults.Configuration;
using CashFlow.ServiceDefaults.Hosting;
using CashFlow.ServiceDefaults.Http;
using CashFlow.ServiceDefaults.Observability;
using CashFlow.ServiceDefaults.Security;

var builder = WebApplication.CreateBuilder(args);

builder.AddSecretsFromFiles();
builder.ConfigureHardenedKestrel(maxRequestBodyBytes: 16 * 1024);
builder.AddCashFlowObservability("cashflow-consolidation");

builder.Services
    .AddApiDefaults(builder.Configuration)
    .AddApplication()
    .AddInfrastructure(builder.Configuration)
    .AddCashFlowAuthentication(builder.Configuration, AuthorizationPolicies.Read)
    .AddConsolidationRateLimiting(builder.Configuration);

var app = builder.Build();

app.UseApiDefaults();

app.MapGroup("/api/v1").MapBalancesEndpoints();

await app.MigrateIfEnabledAsync<ConsolidationDbContext>();
await app.RunAsync();

public partial class Program;
