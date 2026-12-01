using CashFlow.AppHost;

var builder = DistributedApplication.CreateBuilder(args);

// Segredos de desenvolvimento: gerados na primeira execução e guardados nos user secrets do AppHost.
// Nenhum valor sensível é versionado.
var operatorPassword = builder.AddParameter("operador-password", new GenerateParameterDefault { MinLength = 24, Special = false }, secret: true, persist: true);
var analystPassword = builder.AddParameter("analista-password", new GenerateParameterDefault { MinLength = 24, Special = false }, secret: true, persist: true);
var piiEncryptionKey = builder.AddParameter("pii-encryption-key", new Base64KeyParameterDefault(32), secret: true, persist: true);
var piiBlindIndexKey = builder.AddParameter("pii-blind-index-key", new Base64KeyParameterDefault(32), secret: true, persist: true);

// Um servidor PostgreSQL com um banco por serviço (database-per-service) e o broker com o plugin de management.
var postgres = builder.AddPostgres("postgres");
var identityDb = postgres.AddDatabase("identity-db", "cashflow_identity");
var transactionsDb = postgres.AddDatabase("transactions-db", "cashflow_transactions");
var consolidationDb = postgres.AddDatabase("consolidation-db", "cashflow_consolidation");
var rabbitmq = builder.AddRabbitMQ("rabbitmq").WithManagementPlugin();

var identity = builder.AddCashFlowService("identity", "API/CashFlow.Identity.Api")
    .WithReference(identityDb, "Identity")
    .WithEnvironment("Identity__SeedUsers__0__Password", operatorPassword)
    .WithEnvironment("Identity__SeedUsers__1__Password", analystPassword)
    .WaitFor(identityDb);
identity.WithEnvironment("Jwt__PublicBaseUrl", identity.GetEndpoint("http"));

// As APIs aplicam as migrations na subida (Database:ApplyMigrationsOnStartup em Development).
var transactions = builder.AddCashFlowService("transactions", "API/CashFlow.Transactions.Api")
    .WithReference(transactionsDb, "Transactions")
    .WithEnvironment("Pii__EncryptionKeys__k1", piiEncryptionKey)
    .WithEnvironment("Pii__BlindIndexKey", piiBlindIndexKey)
    .WithEnvironment("Auth__Authority", identity.GetEndpoint("http"))
    .WaitFor(transactionsDb)
    .WaitFor(identity);

var consolidation = builder.AddCashFlowService("consolidation", "API/CashFlow.Consolidation.Api")
    .WithReference(consolidationDb, "Consolidation")
    .WithEnvironment("Auth__Authority", identity.GetEndpoint("http"))
    .WaitFor(consolidationDb)
    .WaitFor(identity);

// Os workers sobem depois da API do mesmo serviço, que é quem cria o esquema do banco.
builder.AddCashFlowService("transactions-worker", "Workers/CashFlow.Transactions.Worker")
    .WithReference(transactionsDb, "Transactions")
    .WithRabbitMq(rabbitmq)
    .WaitFor(transactions)
    .WaitFor(rabbitmq);

builder.AddCashFlowService("consolidation-worker", "Workers/CashFlow.Consolidation.Worker")
    .WithReference(consolidationDb, "Consolidation")
    .WithRabbitMq(rabbitmq)
    .WaitFor(consolidation)
    .WaitFor(rabbitmq);

// Porta fixa (a mesma do launchSettings): é o endereço que o nginx.dev.conf do front usa para chegar ao Gateway.
var gateway = builder.AddCashFlowService("gateway", "API/CashFlow.Gateway", port: 5000)
    .WithEnvironment("ReverseProxy__Clusters__identity__Destinations__d1__Address", identity.GetEndpoint("http"))
    .WithEnvironment("ReverseProxy__Clusters__transactions__Destinations__d1__Address", transactions.GetEndpoint("http"))
    .WithEnvironment("ReverseProxy__Clusters__consolidation__Destinations__d1__Address", consolidation.GetEndpoint("http"))
    .WithExternalHttpEndpoints()
    .WaitFor(identity)
    .WaitFor(transactions)
    .WaitFor(consolidation);

const string WebDirectory = "../../Web/cashflow-web";
builder.AddDockerfile("web", WebDirectory)
    .WithBindMount($"{WebDirectory}/nginx.dev.conf", "/etc/nginx/conf.d/default.conf", isReadOnly: true)
    .WithContainerRuntimeArgs("--add-host=host.docker.internal:host-gateway")
    .WithHttpEndpoint(targetPort: 8080)
    .WithExternalHttpEndpoints()
    .WaitFor(gateway);

await builder.Build().RunAsync();
