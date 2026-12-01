using CashFlow.ServiceDefaults.Configuration;
using CashFlow.ServiceDefaults.Hosting;
using CashFlow.ServiceDefaults.Http;
using CashFlow.ServiceDefaults.Observability;
using CashFlow.Transactions.Infrastructure.Configurations;
using CashFlow.Transactions.Infrastructure.Outbox;

var builder = WebApplication.CreateBuilder(args);

builder.AddSecretsFromFiles();
builder.ConfigureHardenedKestrel(maxRequestBodyBytes: 0);
builder.AddCashFlowObservability(
    "cashflow-transactions-worker",
    activitySources: [OutboxProcessor.ActivitySource.Name],
    meters: ["CashFlow.Transactions.Outbox"]);

builder.Services
    .AddPersistence(builder.Configuration)
    .AddOutboxPublishing(builder.Configuration);

var app = builder.Build();

// O único tráfego HTTP do worker são as probes do orquestrador.
app.MapCashFlowHealthChecks();

await app.RunAsync();
