using CashFlow.Consolidation.Application.Configuration;
using CashFlow.Consolidation.Infrastructure.Configurations;
using CashFlow.Consolidation.Infrastructure.Messaging;
using CashFlow.ServiceDefaults.Configuration;
using CashFlow.ServiceDefaults.Hosting;
using CashFlow.ServiceDefaults.Http;
using CashFlow.ServiceDefaults.Observability;

var builder = WebApplication.CreateBuilder(args);

builder.AddSecretsFromFiles();
builder.ConfigureHardenedKestrel(maxRequestBodyBytes: 0);
builder.AddCashFlowObservability(
    "cashflow-consolidation-worker",
    activitySources: [TransactionEventsConsumer.ActivitySource.Name],
    meters: ["CashFlow.Consolidation.Consumer"]);

builder.Services
    .AddProjections()
    .AddInfrastructure(builder.Configuration)
    .AddEventConsumer(builder.Configuration);

var app = builder.Build();

// O único tráfego HTTP do worker são as probes do orquestrador.
app.MapCashFlowHealthChecks();

await app.RunAsync();
