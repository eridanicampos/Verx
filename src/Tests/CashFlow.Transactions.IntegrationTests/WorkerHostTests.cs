using System.Net;
using CashFlow.BuildingBlocks.Infrastructure.Messaging;
using CashFlow.Transactions.Infrastructure.Context;
using CashFlow.Transactions.Infrastructure.Messaging;
using CashFlow.Transactions.Infrastructure.Outbox;
using CashFlow.Transactions.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;

namespace CashFlow.Transactions.IntegrationTests;

// Host do worker: hospeda o OutboxProcessor e expõe apenas os endpoints de saúde.
public sealed class WorkerHostTests : IAsyncLifetime
{
    private readonly TestInfrastructure _infra;
    private string _database = string.Empty;
    private TransactionsApiFactory _api = null!;
    private HttpClient _client = null!;

    public WorkerHostTests(TestInfrastructure infra)
    {
        _infra = infra;
    }

    public async ValueTask InitializeAsync()
    {
        _database = await _infra.CreateDatabaseAsync();
        _api = new TransactionsApiFactory(_database);
        _client = _api.CreateClientWithToken(TestTokens.Operator());
    }

    public ValueTask DisposeAsync() => _api.DisposeAsync();

    private static async Task<string> ReadyAsync(TransactionsWorkerFactory worker)
    {
        var response = await worker.CreateClient().GetAsync("/health/ready");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.Content.ReadAsStringAsync();
    }

    [Fact]
    public async Task Worker_hosts_the_outbox_relay_and_exposes_only_health_endpoints()
    {
        await using var worker = new TransactionsWorkerFactory(_database, _infra.RabbitMqUri);
        var http = worker.CreateClient();

        worker.Services.GetServices<IHostedService>().ShouldContain(h => h is OutboxProcessor);
        worker.Services.GetRequiredService<IMessagePublisher>().ShouldBeOfType<RabbitMqPublisher>();
        (await http.GetAsync("/health/live")).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await http.GetAsync($"/api/v1/accounts/{Guid.NewGuid()}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Readiness_is_healthy_with_database_broker_and_no_backlog()
    {
        await using var worker = new TransactionsWorkerFactory(_database, _infra.RabbitMqUri);

        (await ReadyAsync(worker)).ShouldBe("Healthy");
    }

    [Fact]
    public async Task Readiness_is_degraded_when_broker_is_unreachable()
    {
        await using var worker = new TransactionsWorkerFactory(_database, TransactionsWorkerFactory.UnreachableBroker);

        (await ReadyAsync(worker)).ShouldBe("Degraded");
    }

    [Fact]
    public async Task Readiness_is_degraded_when_outbox_has_old_pending_messages()
    {
        await _client.OpenAccountAsync();
        await using (var scope = _api.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TransactionsDbContext>();
            await db.OutboxMessages.ExecuteUpdateAsync(s => s.SetProperty(m => m.CreatedAt, DateTimeOffset.UtcNow.AddMinutes(-5)));
        }

        await using var worker = new TransactionsWorkerFactory(_database, _infra.RabbitMqUri);

        (await ReadyAsync(worker)).ShouldBe("Degraded");
    }

    [Fact]
    public async Task Background_relay_publishes_api_writes_to_the_real_broker()
    {
        var exchange = "test.relay." + Guid.NewGuid().ToString("N");
        var user = _infra.RabbitMqUri.UserInfo.Split(':');
        var options = Microsoft.Extensions.Options.Options.Create(new RabbitMqConnectionOptions
        {
            HostName = _infra.RabbitMqUri.Host,
            Port = _infra.RabbitMqUri.Port,
            UserName = Uri.UnescapeDataString(user[0]),
            Password = Uri.UnescapeDataString(user[1]),
        });
        await using var connection = new RabbitMqConnection(options);
        var conn = await connection.GetAsync(CancellationToken.None);
        await using var channel = await conn.CreateChannelAsync();
        await channel.ExchangeDeclareAsync(exchange, ExchangeType.Topic, durable: true);
        var queue = (await channel.QueueDeclareAsync(exclusive: true)).QueueName;
        await channel.QueueBindAsync(queue, exchange, "#");

        var account = await _client.OpenAccountAsync();
        (await _client.PostTransactionAsync(account.Id, "credit", 15m, "k-relay")).StatusCode.ShouldBe(HttpStatusCode.Created);

        await using var worker = new TransactionsWorkerFactory(_database, _infra.RabbitMqUri, backgroundRelay: true, exchange: exchange);
        _ = worker.Server;

        var types = new List<string?>();
        for (var i = 0; i < 100 && types.Count < 2; i++)
        {
            var received = await channel.BasicGetAsync(queue, autoAck: true);
            if (received is null)
            {
                await Task.Delay(100);
                continue;
            }

            types.Add(received.BasicProperties.Type);
        }

        types.ShouldBe(["account.opened.v1", "transaction.registered.v1"]);
        // A marcação de processado é confirmada no banco logo depois da publicação do lote.
        await using var verify = _api.Services.CreateAsyncScope();
        var db = verify.ServiceProvider.GetRequiredService<TransactionsDbContext>();
        var pending = -1;
        for (var i = 0; i < 50 && pending != 0; i++)
        {
            pending = await db.OutboxMessages.CountAsync(m => m.ProcessedAt == null);
            if (pending != 0)
            {
                await Task.Delay(100);
            }
        }

        pending.ShouldBe(0);
    }
}
