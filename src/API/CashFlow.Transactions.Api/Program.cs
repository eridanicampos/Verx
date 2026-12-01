using CashFlow.ServiceDefaults.Configuration;
using CashFlow.ServiceDefaults.Hosting;
using CashFlow.ServiceDefaults.Http;
using CashFlow.ServiceDefaults.Observability;
using CashFlow.ServiceDefaults.Security;
using CashFlow.Transactions.Api.Configuration;
using CashFlow.Transactions.Api.Endpoints;
using CashFlow.Transactions.Application.Configuration;
using CashFlow.Transactions.Infrastructure.Configurations;
using CashFlow.Transactions.Infrastructure.Context;

var builder = WebApplication.CreateBuilder(args);

builder.AddSecretsFromFiles();
builder.ConfigureHardenedKestrel(maxRequestBodyBytes: 64 * 1024);
builder.AddCashFlowObservability("cashflow-transactions");

builder.Services
    .AddApiDefaults(builder.Configuration)
    .AddApplication()
    .AddInfrastructure(builder.Configuration)
    .AddCashFlowAuthentication(builder.Configuration, AuthorizationPolicies.Write, AuthorizationPolicies.Read)
    .AddTransactionsRateLimiting(builder.Configuration);

var app = builder.Build();

app.UseApiDefaults();

var v1 = app.MapGroup("/api/v1");
v1.MapAccountsEndpoints();
v1.MapTransactionsEndpoints();

await app.MigrateIfEnabledAsync<TransactionsDbContext>();
await app.RunAsync();

public partial class Program;
