extern alias worker;

using System.Globalization;
using CashFlow.Transactions.Infrastructure.Messaging;
using CashFlow.Transactions.Infrastructure.Outbox;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CashFlow.Transactions.IntegrationTests.Infrastructure;

// Host do worker. Não migra o banco: suba a API (TransactionsApiFactory) antes, como na implantação.
// Por padrão o laço em segundo plano fica desligado para o teste acionar os lotes de forma determinística.
public sealed class TransactionsWorkerFactory : WebApplicationFactory<worker::Program>
{
    public static readonly Uri UnreachableBroker = new("amqp://guest:guest@127.0.0.1:1");

    private readonly string _connectionString;
    private readonly IMessagePublisher? _publisher;
    private readonly Uri _rabbitMq;
    private readonly bool _backgroundRelay;
    private readonly string? _exchange;

    public TransactionsWorkerFactory(
        string connectionString,
        Uri rabbitMq,
        IMessagePublisher? publisher = null,
        bool backgroundRelay = false,
        string? exchange = null)
    {
        _connectionString = connectionString;
        _rabbitMq = rabbitMq;
        _publisher = publisher;
        _backgroundRelay = backgroundRelay;
        _exchange = exchange;
    }

    public OutboxProcessor Processor => Services.GetRequiredService<OutboxProcessor>();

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
        builder.UseSetting("ConnectionStrings:Transactions", _connectionString);
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
        builder.UseSetting("Logging:LogLevel:Microsoft.EntityFrameworkCore", "Critical");
        builder.UseSetting("Outbox:Enabled", _backgroundRelay ? "true" : "false");
        builder.UseSetting("Outbox:PollingInterval", "00:00:00.100");
        builder.UseSetting("RabbitMq:HostName", _rabbitMq.Host);
        builder.UseSetting("RabbitMq:Port", _rabbitMq.Port.ToString(CultureInfo.InvariantCulture));
        builder.UseSetting("RabbitMq:UserName", Uri.UnescapeDataString(user[0]));
        builder.UseSetting("RabbitMq:Password", Uri.UnescapeDataString(user[1]));
        if (_exchange is not null)
        {
            builder.UseSetting("RabbitMq:Exchange", _exchange);
        }

        builder.ConfigureTestServices(services =>
        {
            if (_publisher is not null)
            {
                services.RemoveAll<IMessagePublisher>();
                services.AddSingleton(_publisher);
            }
        });
    }
}
