extern alias worker;

using System.Globalization;
using CashFlow.BuildingBlocks.Infrastructure.Messaging;
using CashFlow.Consolidation.Application.Projections;
using CashFlow.Consolidation.Infrastructure.Messaging;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CashFlow.Consolidation.IntegrationTests.Infrastructure;

// Host do worker. Não migra o banco: suba a API (ConsolidationApiFactory) antes, como na implantação.
// Cada instância usa exchange e fila próprias para isolar os testes no mesmo broker.
public sealed class ConsolidationWorkerFactory : WebApplicationFactory<worker::Program>
{
    public const int MaxRetries = 2;

    public static readonly Uri UnreachableBroker = new("amqp://guest:guest@127.0.0.1:1");

    private readonly string _connectionString;
    private readonly Uri _rabbitMq;
    private readonly Func<IServiceProvider, IMessageDispatcher>? _dispatcherOverride;

    public ConsolidationWorkerFactory(
        string connectionString,
        Uri rabbitMq,
        Func<IServiceProvider, IMessageDispatcher>? dispatcherOverride = null)
    {
        _connectionString = connectionString;
        _rabbitMq = rabbitMq;
        _dispatcherOverride = dispatcherOverride;
    }

    public string Suffix { get; } = Guid.NewGuid().ToString("N")[..10];

    public string Exchange => $"test.cashflow.transactions.{Suffix}";

    public string Queue => $"test.consolidation.{Suffix}";

    public RabbitMqConnection Broker => Services.GetRequiredService<RabbitMqConnection>();

    public TransactionEventsConsumer Consumer => Services.GetRequiredService<TransactionEventsConsumer>();

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();

        Npgsql.NpgsqlConnection.ClearAllPools();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var user = _rabbitMq.UserInfo.Split(':');
        builder.UseEnvironment("Testing");
        builder.UseSetting("SecretsPath", Path.Combine(AppContext.BaseDirectory, "no-secrets"));
        builder.UseSetting("ConnectionStrings:Consolidation", _connectionString);
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
        builder.UseSetting("Logging:LogLevel:Microsoft.EntityFrameworkCore", "Critical");
        builder.UseSetting("RabbitMq:HostName", _rabbitMq.Host);
        builder.UseSetting("RabbitMq:Port", _rabbitMq.Port.ToString(CultureInfo.InvariantCulture));
        builder.UseSetting("RabbitMq:UserName", Uri.UnescapeDataString(user[0]));
        builder.UseSetting("RabbitMq:Password", Uri.UnescapeDataString(user[1]));
        builder.UseSetting("RabbitMq:SourceExchange", Exchange);
        builder.UseSetting("RabbitMq:Queue", Queue);
        builder.UseSetting("RabbitMq:MaxRetries", MaxRetries.ToString(CultureInfo.InvariantCulture));
        builder.UseSetting("RabbitMq:RetryDelay", "00:00:00.200");

        builder.ConfigureTestServices(services =>
        {
            if (_dispatcherOverride is not null)
            {
                services.RemoveAll<IMessageDispatcher>();
                services.AddScoped(_dispatcherOverride);
            }
        });
    }

    public async Task WaitForConsumerAsync()
    {
        _ = Server;
        // Até 60 s: com a suíte inteira em paralelo, o RabbitMQ recém-criado pode recusar a
        // declaração da quorum queue por alguns segundos e o consumidor só entra após o retry.
        for (var i = 0; i < 600 && !Consumer.IsConsuming; i++)
        {
            await Task.Delay(100);
        }

        Consumer.IsConsuming.ShouldBeTrue("consumidor não iniciou");
    }
}
